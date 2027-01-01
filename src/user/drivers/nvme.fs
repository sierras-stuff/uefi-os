\ The driver for NVMe disks, which are PCI devices of their own. Commands go to a queue in memory, and answers come back in another
\ one. A write to a register, the doorbell, tells the controller about a new command. The driver sends one command at a
\ time and waits for it, without interrupts. disks.fs has what the drivers have in common. Each controller has a server.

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
0 value nvme-registers
0 value nvme-memory                      \ a page for each queue, one for a list of pages, and one for data
0 value nvme-most                        \ how many sectors a command can move
queue-size buffer: nvme-admin
queue-size buffer: nvme-data

6 constant nvme-pages
: nvme-page ( n -- address ) 4096 * nvme-memory + ;
: page-list ( -- address ) 4 nvme-page ;
: nvme-info ( -- address ) 5 nvme-page ;

8 constant queue-length                  \ Every controller allows at least two.
: clear-queue { n queue | step -- } \ N is 0 or 1
  n 2* nvme-page queue queue-commands !
  n 2* 1+ nvme-page queue queue-answers !
  queue queue-commands @ 4096 erase  queue queue-answers @ 4096 erase
  0 queue queue-place !  1 queue queue-phase !
  4 nvme-registers nvme-limits 4 + l@ 15 and lshift to step        \ bytes from one doorbell to the next
  nvme-registers nvme-doorbells n 2* step * +  dup queue queue-doorbell !  step + queue queue-seen ! ;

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

: nvme-state? ( -- n ) nvme-registers nvme-state l@ ;
: nvme-works? ( -- flag ) nvme-state? nvme-works and nvme-ready = ;
\ The status is 0 if all went well, and -1 if there was no answer.
: send-command { queue | answer start -- status }
  queue queue-answers @ queue queue-place @ 16 * + to answer
  queue queue-place @ 1+ queue-length mod queue queue-place !
  queue queue-place @ queue queue-doorbell @ l!
  uptime to start
  begin answer 12 + l@ 16 rshift 1 and queue queue-phase @ <> while
    uptime start - nvme-patience >  nvme-works? 0= or if -1 exit then
  repeat
  answer 12 + l@ 17 rshift
  queue queue-place @ 0= if queue queue-phase @ 1 xor queue queue-phase ! then
  queue queue-place @ queue queue-seen @ l! ;

\ ---- Starting a controller

: nvme-wait { bits wanted | start limit -- flag }
  uptime to start  nvme-registers nvme-limits l@ 24 rshift 255 and 1+ 500 * to limit    \ It says how long.
  begin nvme-state? bits and wanted <> while
    uptime start - limit >  nvme-state? all-bits = or if false exit then      \ all bits: it is gone
  repeat true ;

: admin ( -- status ) nvme-admin send-command ;
: new-admin ( opcode disk -- command ) nvme-admin nvme-command ;
: identify { kind disk | command -- ok? } \ fills NVME-INFO
  6 disk new-admin to command
  nvme-info command nvme-data!  kind command 0 nvme-value!
  admin 0= ;
: add-queue { opcode page flags | command -- } \ the pair for data
  opcode 0 new-admin to command
  page nvme-page command nvme-data!
  queue-length 1- 16 lshift 1 or command 0 nvme-value!  flags command 1 nvme-value!
  admin abort" an NVMe controller refuses a queue" ;

: stop-nvme ( -- ) \ It uses no memory after this.
  $c001 nvme-registers nvme-control bits-off
  nvme-ready 0 nvme-wait 0= abort" an NVMe controller does not stop" ;
\ The firmware may have used it, so this turns it off first. It also ends a command that has taken too long.
: start-nvme { | base -- }
  stop-nvme  nvme-registers to base
  0 nvme-admin clear-queue  1 nvme-data clear-queue
  all-bits base nvme-masked l!
  queue-length 1- dup 16 lshift or base nvme-admin-sizes l!
  0 nvme-page base nvme-admin-commands address!
  1 nvme-page base nvme-admin-answers address!
  nvme-on base nvme-control l!
  nvme-ready nvme-ready nvme-wait 0= abort" an NVMe controller does not start"
  9 0 new-admin 7 swap 0 nvme-value!  admin drop    \ asks for one pair for data
  5 3 1 add-queue                             \ the answers come first
  1 2 $10001 add-queue ;

\ ---- Moving data. The buffer has several pages in a row, but a command needs the address of each.

: page-of-buffer ( n -- address ) 4096 * drive-buffer + ;
: describe-data { first pages command | list -- }
  first page-of-buffer command nvme-data!
  pages 2 = if first 1+ page-of-buffer command nvme-more! then
  pages 3 < if exit then
  page-list to list
  pages 1 ?do first i + page-of-buffer  list i 1- cells + !  loop
  list command nvme-more! ;
: move-part { opcode sector count first disk | command -- status } \ FIRST is a page of the buffer
  opcode disk nvme-data nvme-command to command
  count if
    first  count 7 + 8 /  command describe-data
    sector command 40 + !  count 1- command 2 nvme-value!
  then
  nvme-data send-command ;

\ Before the power goes off, a disk stores what it has in its memory. If the power stays on, it has to start again.
: rest-nvme ( -- )
  30000 takes-time  nvme-rest nvme-registers nvme-control bits-on  nvme-resting nvme-at-rest nvme-wait drop ;
: nvme-rests? ( -- flag ) nvme-registers nvme-control l@ $c000 and 0<> ;
: run-nvme { command sector count disk | opcode at amount -- ok? } \ to or from the buffer
  command case
    disk-read of 2 endof  disk-write of 1 endof  0 swap     \ 0 stores what the disk has kept in its memory
  endcase to opcode
  nvme-rests? if ['] start-nvme catch if false exit then then
  0 to at
  begin
    count at - nvme-most min to amount
    opcode sector at + amount at 8 / disk move-part
    dup -1 = if ['] start-nvme catch drop then
    if false exit then
    amount +to at
  at count < 0= until true ;

\ ---- Finding the disks. A controller can have several, called namespaces. Each is known by its number.

: known-sectors? { info | format -- flag } \ whether they have 512 bytes, with nothing else in between
  info 26 + c@ 15 and 4 * info + 128 + l@ to format
  format 16 rshift 255 and 9 =  format $ffff and 0= and ;
: add-nvme-disk { disk -- }
  0 disk identify 0= if exit then
  nvme-info @ 0= if exit then                            \ There is none of this number.
  disk  nvme-info known-sectors? if nvme-info @ else 0 then  add-own-disk ;
: measure-nvme ( -- disks ) \ how much it can move at once, and how many disks it can have
  1 0 identify 0= abort" an NVMe controller does not describe itself"
  nvme-info 77 + c@ dup if 5 min 8 swap lshift else drop 128 then  buffer-bytes sector-bytes / min  to nvme-most
  nvme-info 516 + l@ 16 min ;
: begin-nvme ( -- )
  own-device 0 device-area dup 0= abort" an NVMe controller has no registers" to nvme-registers
  nvme-registers nvme-limits 4 + l@ 16 rshift 15 and abort" an NVMe controller needs larger pages"
  30000 takes-time
  stop-nvme  start-access                \ It has forgotten the memory from before.
  nvme-pages device-pages to nvme-memory
  ['] run-nvme begin-own-disks  ['] rest-nvme to disk-rester
  start-nvme  measure-nvme 1+ 1 ?do i add-nvme-disk loop ;
: run-nvme-driver ( -- ) begin-nvme ['] disk-reply serve-messages ;
server: nvme-driver run-nvme-driver
server: nvme-driver-2 run-nvme-driver
server: nvme-driver-3 run-nvme-driver
server: nvme-driver-4 run-nvme-driver
create nvme-drivers  nvme-driver , nvme-driver-2 , nvme-driver-3 , nvme-driver-4 ,
4 constant max-nvme
