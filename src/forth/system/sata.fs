\ SATA disks, through an AHCI controller. The driver sends one command at a time and waits for
\ it. All that touches the controller is UNDISTURBED, because it would go on with a command
\ that nothing waits for any more.
\
\ The data disk is the one that starts with the signature written by tools/make-disk.sh. It can be
\ written, and so can the one that tools/run-shared.py makes for the shared folder. All others can
\ only be read until ALLOW-DRIVE is used, so they cannot be changed by mistake.

512 constant sector-bytes
: sectors ( bytes -- n ) sector-bytes 1- + sector-bytes / ;

\ ---- What is known about each disk

9 constant max-drives                    \ a name of a file has one digit for it
structure
  cell: drive-port                       \ address of its registers
  cell: drive-memory                     \ a page for its commands
  cell: drive-sectors
  cell: drive-allowed                    \ whether it can be written
end-structure drive-bytes
max-drives drive-bytes table: drive
0 value drives                           \ how many there are
-1 value our-drive                       \ the number of the data disk
: drive? ( n -- flag ) drives u< ;

16 4096 * constant buffer-bytes
0 value drive-buffer                     \ all data passes through here

\ ---- Registers, which have 32 bits

: bits-on  ( bits address -- ) dup l@ rot or swap l! ;
: bits-off ( bits address -- ) dup l@ rot invert and swap l! ;
: address! ( n address -- ) over 32 rshift over 4 + l!  l! ;     \ takes two of them
$ffffffff constant all-bits              \ writing ones clears what happened before

\ Of the controller
 0 offset: ahci-abilities                \ bit 31: can address 64 bits
 4 offset: ahci-control                  \ bit 31: is not in its old mode
12 offset: ahci-ports                    \ a bit for each that is there
: ahci-port ( n controller -- port ) swap 128 * + 256 + ;

\ Of a port, to which a disk is connected
 0 offset: port-list                     \ where the commands are
 8 offset: port-received                 \ where answers go
16 offset: port-events
24 offset: port-command
32 offset: port-task-file                \ the state of the disk
36 offset: port-kind
40 offset: port-link
48 offset: port-errors
56 offset: port-issue                    \ starts commands
   1 constant port-start      $10 constant port-receive          \ in PORT-COMMAND
$4000 constant port-receiving  $8000 constant port-running
\ The disk reports an error, or one of three kinds of problems with memory or the cable. The
\ command will not finish after any.
$78000000 constant event-trouble
   1 constant task-error       $88 constant task-busy

5000 constant patience-ms
: too-late? ( start -- flag ) uptime swap - patience-ms > ;
: wait-until-clear { bits address | start -- flag }
  uptime to start
  begin address l@ bits and while  start too-late? if false exit then  repeat true ;

: stop-port ( port -- stopped? )
  port-command
  port-start over bits-off  port-running over wait-until-clear 0= if drop false exit then
  port-receive over bits-off  port-receiving swap wait-until-clear ;
: start-port { drive | port -- }
  drive drive-port @ to port
  drive drive-memory @ port port-list address!
  drive drive-memory @ 1024 + port port-received address!
  all-bits port port-errors l!  all-bits port port-events l!
  port-receive port port-command bits-on  port-start port port-command bits-on ;

\ ---- Commands. The memory of a disk has first a list of them, of which only one is used.
\ That says where the rest is: the request to the disk, and the place of the data.

$25 constant ata-read   $35 constant ata-write
$ea constant ata-flush  $ec constant ata-identify

0 value port  0 value memory             \ of the disk that has the command
: request     ( -- address ) memory 1280 + ;
: data-place  ( -- address ) request 128 + ;

: write-request ( command sector count -- ) \ in the order of the bytes of the request
  request 12 + w!
  dup $ffffff and $40000000 or request 4 + l!  24 rshift request 8 + l!
  16 lshift $8027 or request l! ;
: write-command { command sector count -- }
  request 144 erase
  drive-buffer data-place address!  count sector-bytes * 1- data-place 12 + l!
  \ The size of the request, whether data goes to the disk, and whether there is any
  5  command ata-write = if $40 or then  count if $10000 or then  memory l!
  0 memory 4 + l!  request memory 8 + address!
  command sector count write-request ;
: await-command ( -- ok? )
  uptime begin port port-issue l@ 1 and while
    port port-events l@ event-trouble and over too-late? or if drop false exit then
  repeat drop
  port port-events l@ event-trouble and  port port-task-file l@ task-error and  or 0= ;

: run-command { command sector count drive -- ok? } \ to or from the buffer
  drive drive-port @ to port  drive drive-memory @ to memory
  task-busy port port-task-file wait-until-clear 0= if false exit then
  command sector count write-command  all-bits port port-events l!  1 port port-issue l!
  await-command dup 0= if                \ restarting makes the port accept commands again
    port stop-port if drive start-port then
  then ;

\ ---- Finding the disks

: exactly? ( address text length -- flag ) drop @ swap @ = ;     \ for eight characters
\ Whether it works. If so, it is ready for use, and the buffer has its first sector.
: try-drive { drive -- works? }
  drive start-port
  ata-identify 0 1 drive run-command 0= if false exit then
  \ Bit 12 says that sectors are not 512 bytes, if bits 15 and 14 are 01.
  drive-buffer 212 + w@ $d000 and $5000 = if false exit then
  drive-buffer 200 + @ drive drive-sectors !
  drive drive-sectors @ 0= if false exit then
  ata-read 0 1 drive run-command ;
: add-drive ( port -- )
  drives drive { port new }
  port new drive-port !
  drives 4096 * drive-buffer buffer-bytes + + new drive-memory !
  new try-drive 0= if port stop-port drop exit then
  drive-buffer s" UEFIOSFS" exactly? our-drive 0< and if drives to our-drive then
  \ The format has room for a name in front of what describes the disk.
  our-drive drives =  drive-buffer 3 + s" UEFIOSRW" exactly? or  new drive-allowed !
  1 +to drives ;
: disk-connected? ( port -- flag )
  dup port-link l@ 15 and 3 =  swap port-kind l@ $101 = and ;

: find-drives ( -- )
  $010601 find-device { device | controller size usable }
  device 0< if exit then
  device 5 device-area ?dup 0= if exit then
  device enable-device  $1100 map-device to controller
  buffer-bytes max-drives 4096 * + to size
  size 4096 / pages to drive-buffer
  drive-buffer 0= abort" there is no memory for the disks"
  \ Some controllers can only reach the first 4 GiB of memory.
  drive-buffer size + $100000000 >  controller ahci-abilities l@ $80000000 and 0= and
  if exit then
  drive-buffer buffer-bytes + max-drives 4096 * erase
  $80000000 controller ahci-control bits-on
  \ The firmware may have left ports running. Stop all of them before using one.
  32 0 do
    controller ahci-ports l@ i rshift 1 and if
      i controller ahci-port stop-port if 1 i lshift +to usable then
    then
  loop
  32 0 do
    usable i rshift 1 and  drives max-drives < and if
      i controller ahci-port dup disk-connected? if add-drive else drop then
    then
  loop ;

\ ---- Reading and writing

0 value data  0 value data-bytes  0 value data-sector    \ what is left to do
0 value part                             \ as many bytes as fit in the buffer
: on-drive? { bytes sector drive -- flag }
  sector drive drive-sectors @ u> if false exit then
  bytes  drive drive-sectors @ sector - sector-bytes *  u> 0= ;
: fill-buffer ( -- ) \ with zeros to the end of the last sector
  data drive-buffer part move
  drive-buffer part +  part sectors sector-bytes * part -  erase ;
0 value data-command  0 value data-drive
: move-data ( -- ok? )
  data-bytes data-sector data-drive on-drive? 0= if false exit then
  begin data-bytes while
    data-bytes buffer-bytes min to part
    data-command ata-write = if fill-buffer then
    data-command data-sector part sectors data-drive run-command 0= if false exit then
    data-command ata-read = if drive-buffer data part move then
    part +to data  part negate +to data-bytes  part sectors +to data-sector
  repeat true ;
: transfer ( address bytes sector n command -- ok? )
  undisturbed to data-command
  dup drive? 0= if 2drop 2drop false exit then
  drive to data-drive to data-sector to data-bytes to data
  move-data  0 to data ;                 \ for FORGET, an address that stays would be a use

\ These have the number of a disk. Sizes are in bytes, but the place is that of a sector.
\ Disks keep what is written in memory of their own at first, and may store it in any order.
\ It is safe after DRIVE-FLUSH.

: drive-size ( n -- sectors ) dup drive? if drive drive-sectors @ else drop 0 then ;
: drive-writable? ( n -- flag ) dup drive? if drive drive-allowed @ else drop false then ;
: allow-drive ( n -- ) dup drive? if true swap drive drive-allowed ! else drop then ;
: try-write ( address bytes sector n -- ok? )
  dup drive-writable? if ata-write transfer else 2drop 2drop false then ;
: try-flush ( n -- ok? )
  undisturbed dup drive? if >r ata-flush 0 0 r> drive run-command else drop false then ;
: drive-read  ( address bytes sector n -- )
  ata-read transfer 0= abort" cannot read from that disk" ;
: drive-write ( address bytes sector n -- ) try-write 0= abort" cannot write to that disk" ;
: drive-flush ( n -- ) try-flush 0= abort" cannot write to that disk" ;

\ The same for the data disk
: disk-size ( -- sectors ) our-drive drive-size ;
: disk-read ( address bytes sector -- )
  our-drive ata-read transfer 0= abort" cannot read from the disk" ;
: disk-write ( address bytes sector -- )
  our-drive try-write dup if drop our-drive try-flush then
  0= abort" cannot write to the disk" ;

' find-drives catch drop
: show-disk ( -- )
  ." disk: " disk-size if disk-size 2/ . ." KiB" else ." none" then cr ;
show-disk

public sector-bytes sectors drives drive-size drive-writable? allow-drive
public drive-read drive-write drive-flush disk-size disk-read disk-write
