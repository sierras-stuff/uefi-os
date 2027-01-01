\ NVMe disks, which are PCI devices of their own. Commands go to a queue in memory, and answers come back in another
\ one. A write to a register, the doorbell, tells the controller about a new command. The driver sends one command at a
\ time and waits for it, without interrupts. drives.fs has what the disks have in common.
\
\ The kernel only uses this until it has loaded the files of Forth. Then a server in user mode has the controller
\ and runs the same words (user/drivers/nvme.fs).

\ ---- Registers of the controller
 0 offset: nvme-limits                   \ 64 bits, which some controllers only give in halves
12 offset: nvme-masked                   \ a one stops an interrupt
20 offset: nvme-control
28 offset: nvme-state
36 offset: nvme-admin-sizes
40 offset: nvme-admin-commands           \ addresses of the first two queues
48 offset: nvme-admin-answers
$1000 offset: nvme-doorbells

$460001 constant nvme-on                 \ with commands of 2^6 bytes, answers of 2^4, and pages of 4 KiB
 $4000 constant nvme-rest                \ The power will go off.
 1 constant nvme-ready   3 constant nvme-works    \ of these two bits, the second says that it has failed
12 constant nvme-resting   8 constant nvme-at-rest

\ ---- A controller has two pairs of queues: one for commands about itself, and one for data.
structure
  cell: queue-commands
  cell: queue-answers
  cell: queue-place                      \ the next one in both, as there is an answer to each command
  cell: queue-phase                      \ This bit in an answer says that it is new. It changes with each round.
  cell: queue-doorbell                   \ for commands
  cell: queue-seen                       \ the doorbell for answers
end-structure queue-size
structure
  cell: nvme-device                      \ as in pci.fs
  cell: nvme-registers
  cell: nvme-memory                      \ a page for each queue, one for a list of pages, and one for data
  cell: nvme-most                        \ how many sectors a command can move
  queue-size bytes: nvme-admin
  queue-size bytes: nvme-data
end-structure nvme-size
4 constant max-nvme
max-nvme nvme-size table: nvme-controller
0 value nvme-controllers

6 constant nvme-pages
: nvme-page ( n controller -- address ) nvme-memory @ swap 4096 * + ;
: page-list ( controller -- address ) 4 swap nvme-page ;
: nvme-info ( controller -- address ) 5 swap nvme-page ;

8 constant queue-length                  \ Every controller allows at least two.
: clear-queue { n controller queue | base step -- } \ N is 0 or 1
  n 2* controller nvme-page queue queue-commands !
  n 2* 1+ controller nvme-page queue queue-answers !
  queue queue-commands @ 4096 erase  queue queue-answers @ 4096 erase
  0 queue queue-place !  1 queue queue-phase !
  controller nvme-registers @ to base
  4 base nvme-limits 4 + l@ 15 and lshift to step        \ bytes from one doorbell to the next
  base nvme-doorbells n 2* step * +  dup queue queue-doorbell !  step + queue queue-seen ! ;

\ ---- Commands
10000 constant nvme-patience

\ Begins one, with zeros in the parts that few commands need.
: nvme-command { opcode disk queue | command -- command }
  queue queue-commands @ queue queue-place @ 64 * + to command
  command 64 erase
  opcode queue queue-place @ 16 lshift or command l!  disk command 4 + l!  command ;
: nvme-data! ( address command -- ) 24 + ! ;             \ where the data is
: nvme-more! ( address command -- ) 32 + ! ;             \ and its second page, or a list of the others
: nvme-value! ( n command which -- ) 4 * + 40 + l! ;     \ up to six numbers, whose meaning depends on the command

: nvme-state? ( controller -- n ) nvme-registers @ nvme-state l@ ;
: nvme-works? ( controller -- flag ) nvme-state? nvme-works and nvme-ready = ;
\ The status is 0 if all went well, and -1 if there was no answer.
: send-command { queue controller | answer start -- status }
  queue queue-answers @ queue queue-place @ 16 * + to answer
  queue queue-place @ 1+ queue-length mod queue queue-place !
  queue queue-place @ queue queue-doorbell @ l!
  uptime to start
  begin answer 12 + l@ 16 rshift 1 and queue queue-phase @ <> while
    uptime start - nvme-patience >  controller nvme-works? 0= or if -1 exit then
  repeat
  answer 12 + l@ 17 rshift
  queue queue-place @ 0= if queue queue-phase @ 1 xor queue queue-phase ! then
  queue queue-place @ queue queue-seen @ l! ;

\ ---- Starting a controller

: nvme-wait { bits wanted controller | start limit -- flag }
  uptime to start  controller nvme-registers @ nvme-limits l@ 24 rshift 255 and 1+ 500 * to limit    \ It says how long.
  begin controller nvme-state? bits and wanted <> while
    uptime start - limit >  controller nvme-state? all-bits = or if false exit then      \ all bits: it is gone
  repeat true ;

: admin ( controller -- status ) dup nvme-admin swap send-command ;
: new-admin ( opcode disk controller -- command ) nvme-admin nvme-command ;
: identify { kind disk controller | command -- ok? } \ fills NVME-INFO
  6 disk controller new-admin to command
  controller nvme-info command nvme-data!  kind command 0 nvme-value!
  controller admin 0= ;
: add-queue { opcode page flags controller | command -- } \ the pair for data
  opcode 0 controller new-admin to command
  page controller nvme-page command nvme-data!
  queue-length 1- 16 lshift 1 or command 0 nvme-value!  flags command 1 nvme-value!
  controller admin abort" an NVMe controller refuses a queue" ;

: stop-nvme { controller -- } \ It uses no memory after this.
  $c001 controller nvme-registers @ nvme-control bits-off
  nvme-ready 0 controller nvme-wait 0= abort" an NVMe controller does not stop" ;
\ The firmware may have used it, so this turns it off first. It also ends a command that has taken too long.
: start-nvme { controller | base -- }
  controller stop-nvme  controller nvme-registers @ to base
  0 controller dup nvme-admin clear-queue  1 controller dup nvme-data clear-queue
  all-bits base nvme-masked l!
  queue-length 1- dup 16 lshift or base nvme-admin-sizes l!
  0 controller nvme-page base nvme-admin-commands address!
  1 controller nvme-page base nvme-admin-answers address!
  nvme-on base nvme-control l!
  nvme-ready nvme-ready controller nvme-wait 0= abort" an NVMe controller does not start"
  9 0 controller new-admin 7 swap 0 nvme-value!  controller admin drop    \ asks for one pair for data
  5 3 1 controller add-queue                             \ the answers come first
  1 2 $10001 controller add-queue ;

\ ---- Moving data. The buffer has several pages in a row, but a command needs the address of each.

: page-of-buffer ( n -- address ) 4096 * drive-buffer + ;
: describe-data { first pages controller command | list -- }
  first page-of-buffer command nvme-data!
  pages 2 = if first 1+ page-of-buffer command nvme-more! then
  pages 3 < if exit then
  controller page-list to list
  pages 1 ?do first i + page-of-buffer  list i 1- cells + !  loop
  list command nvme-more! ;
: move-part { opcode sector count first disk controller | command -- status } \ FIRST is a page of the buffer
  opcode disk controller nvme-data nvme-command to command
  count if
    first  count 7 + 8 /  controller command describe-data
    sector command 40 + !  count 1- command 2 nvme-value!
  then
  controller nvme-data controller send-command ;

\ Before the power goes off, a disk stores what it has in its memory. If the power stays on, it has to start again.
: nvme-rests? ( controller -- flag ) nvme-registers @ nvme-control l@ $c000 and 0<> ;
: run-nvme { command sector count n | controller disk opcode at amount -- ok? } \ to or from the buffer
  n drive drive-port @ to controller  n drive drive-memory @ to disk
  command case
    disk-read of 2 endof  disk-write of 1 endof  0 swap     \ 0 stores what the disk has kept in its memory
  endcase to opcode
  controller nvme-rests? if controller ['] start-nvme catch if drop false exit then then
  0 to at
  begin
    count at - controller nvme-most @ min to amount
    opcode sector at + amount at 8 / disk controller move-part
    dup -1 = if controller ['] start-nvme catch if drop then then
    if false exit then
    amount +to at
  at count < 0= until true ;

\ ---- Finding the disks. A controller can have several, called namespaces.

: known-sectors? { info | format -- flag } \ whether they have 512 bytes, with nothing else in between
  info 26 + c@ 15 and 4 * info + 128 + l@ to format
  format 16 rshift 255 and 9 =  format $ffff and 0= and ;
: add-nvme-disk { disk controller | info new -- }
  drives max-drives = if exit then
  0 disk controller identify 0= if exit then
  controller nvme-info to info
  info @ 0= if exit then                                 \ There is none of this number.
  info known-sectors? 0= if ." An NVMe disk does not have sectors of 512 bytes, so it is not used." cr exit then
  drives drive to new
  ['] run-nvme new drive-runner !  controller new drive-port !  disk new drive-memory !  info @ new drive-sectors !
  add-drive drop ;
: measure-nvme { controller | info -- disks } \ how much it can move at once, and how many disks it can have
  1 0 controller identify 0= abort" an NVMe controller does not describe itself"
  controller nvme-info to info
  info 77 + c@ dup if 5 min 8 swap lshift else drop 128 then  buffer-bytes sector-bytes / min  controller nvme-most !
  info 516 + l@ 16 min ;
: use-nvme { device | controller -- }
  nvme-controllers max-nvme = if exit then
  device 0 device-area 0= if exit then
  nvme-controllers nvme-controller to controller
  device enable-device  device controller nvme-device !
  device 0 device-area $2000 map-device controller nvme-registers !
  controller nvme-registers @ nvme-limits 4 + l@ 16 rshift 15 and abort" an NVMe controller needs larger pages"
  nvme-pages pages dup 0= abort" there is no memory for an NVMe controller" controller nvme-memory !
  need-buffer
  controller start-nvme  1 +to nvme-controllers
  controller measure-nvme 1+ 1 ?do i controller add-nvme-disk loop ;
: find-nvme ( -- )
  -1 begin next-device dup 0< 0= while
    dup device-class $010802 = if dup ['] use-nvme catch if drop then then
  repeat drop ;

\ This comes before the power goes off. The kernel does it even if a server has the controller. If that server has ended,
\ the controller does not answer, and has to do so first. It still accesses no memory then.
: rest-nvme ( -- )
  undisturbed
  nvme-controllers 0 ?do
    i nvme-controller nvme-device @  dup 4 pci@ $ffff and 2 or  swap 4 pci!
    i nvme-controller nvme-registers @ nvme-control nvme-rest swap bits-on
    nvme-resting nvme-at-rest i nvme-controller nvme-wait drop
  loop ;

' find-nvme catch drop
show-drives
