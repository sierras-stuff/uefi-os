\ The driver for SATA disks, through an AHCI controller. It sends one command at a time and waits for it. The library disk-driver has
\ what the drivers have in common. A disk is known by the number of its port, + 1.

default-words system-words internals driver-words internals disk-driver-words internals
part sata-words

\ ---- Registers

0 value sata-registers
\ Of the controller
 0 offset: ahci-abilities                \ bit 31: can address 64 bits
 4 offset: ahci-control                  \ bit 31: is not in its old mode
12 offset: ahci-ports                    \ a bit for each that is there
: ahci-port ( place -- port ) 1- 128 * sata-registers + 256 + ;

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

32 constant max-ports
max-ports 1+ cells buffer: port-pages    \ memory for the commands of each disk
: port-page ( place -- address ) cells port-pages + ;

: stop-port ( port -- stopped? )
  port-command
  port-start over bits-off  port-running over wait-until-clear 0= if drop false exit then
  port-receive over bits-off  port-receiving swap wait-until-clear ;
: start-port { place | port page -- }
  place ahci-port to port  place port-page @ to page
  page port port-list address!  page 1024 + port port-received address!
  all-bits port port-errors l!  all-bits port port-events l!
  port-receive port port-command bits-on  port-start port port-command bits-on ;

\ ---- Commands. The memory of a disk has first a list of them, of which only one is used.
\ That says where the rest is: the request to the disk, and the place of the data.

$ec constant ata-identify                \ The others are in kernel/system/drives.fs.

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
  5  command disk-write = if $40 or then  count if $10000 or then  memory l!
  0 memory 4 + l!  request memory 8 + address!
  command sector count write-request ;
: await-command ( -- ok? )
  uptime begin port port-issue l@ 1 and while
    port port-events l@ event-trouble and over too-late? or if drop false exit then
  repeat drop
  port port-events l@ event-trouble and  port port-task-file l@ task-error and  or 0= ;

: run-sata { command sector count place -- ok? } \ to or from the buffer
  place ahci-port to port  place port-page @ to memory
  task-busy port port-task-file wait-until-clear 0= if false exit then
  command sector count write-command  all-bits port port-events l!  1 port port-issue l!
  await-command dup 0= if                \ restarting makes the port accept commands again
    port stop-port if place start-port then
  then ;

\ ---- Finding the disks

: add-sata { place -- }
  1 device-pages place port-page !  place start-port
  ata-identify 0 1 place run-sata 0= if place ahci-port stop-port drop exit then
  \ Bit 12 says that sectors are not 512 bytes, if bits 15 and 14 are 01.
  place  drive-buffer 212 + w@ $d000 and $5000 = if 0 else drive-buffer 200 + @ then  add-own-disk ;
: disk-connected? ( port -- flag )
  dup port-link l@ 15 and 3 =  swap port-kind l@ $101 = and ;
\ The firmware or the last driver may have left ports running. Each bit of the result is a port that has stopped.
: stop-ports ( -- usable )
  0  max-ports 0 do
    sata-registers ahci-ports l@ i rshift 1 and if  i 1+ ahci-port stop-port if 1 i lshift or then  then
  loop ;
: begin-sata { | usable -- }
  own-device 5 device-area dup 0= abort" the SATA controller has no registers" to sata-registers
  30000 takes-time
  $80000000 sata-registers ahci-control bits-on
  stop-ports to usable                   \ all of them, before using one
  start-access                           \ It has forgotten the memory from before.
  sata-registers ahci-abilities l@ $80000000 and 0<> to far-memory?
  ['] run-sata begin-own-disks
  max-ports 0 do
    usable i rshift 1 and if i 1+ dup ahci-port disk-connected? if add-sata else drop then then
  loop ;
: run-sata-driver ( -- ) begin-sata ['] disk-reply serve-messages ;

export run-sata-driver
