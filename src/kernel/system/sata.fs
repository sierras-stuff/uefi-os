\ SATA disks, through an AHCI controller. The driver sends one command at a time and waits for
\ it. drives.fs has what the disks have in common.
\
\ The kernel only uses this until it has loaded the files of Forth. Then a server in user mode has the controller
\ and runs the same words (user/drivers/sata.fs).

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

$ec constant ata-identify                \ the others are in drives.fs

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

: run-sata { command sector count n | disk -- ok? } \ to or from the buffer
  n drive to disk
  disk drive-port @ to port  disk drive-memory @ to memory
  task-busy port port-task-file wait-until-clear 0= if false exit then
  command sector count write-command  all-bits port port-events l!  1 port port-issue l!
  await-command dup 0= if                \ restarting makes the port accept commands again
    port stop-port if disk start-port then
  then ;

\ ---- Finding the disks

\ Whether it works
: try-drive { n | disk -- works? }
  n drive to disk  disk start-port
  ata-identify 0 1 n run-sata 0= if false exit then
  \ Bit 12 says that sectors are not 512 bytes, if bits 15 and 14 are 01.
  drive-buffer 212 + w@ $d000 and $5000 = if false exit then
  drive-buffer 200 + @ dup disk drive-sectors !  0<> ;
: add-sata { port | new -- }
  drives drive to new  1 pages to memory
  memory 0= if exit then  memory 4096 erase
  ['] run-sata new drive-runner !  port new drive-port !  memory new drive-memory !
  drives try-drive if add-drive if exit then then
  port stop-port drop  new drive-memory @ 1 free-pages ;
: disk-connected? ( port -- flag )
  dup port-link l@ 15 and 3 =  swap port-kind l@ $101 = and ;

-1 value sata-device   0 value sata-controller
\ The firmware may have left ports running. Each bit of the result is a port that has stopped.
: stop-ports ( -- usable )
  0  32 0 do
    sata-controller ahci-ports l@ i rshift 1 and if
      i sata-controller ahci-port stop-port if 1 i lshift or then
    then
  loop ;
: find-drives ( -- )
  $010601 find-device { device | controller usable }
  device 0< if exit then
  device 5 device-area ?dup 0= if exit then
  device enable-device  $1100 map-device to controller
  need-buffer
  drive-buffer beyond-32-bits?  controller ahci-abilities l@ $80000000 and 0= and if exit then
  $80000000 controller ahci-control bits-on
  device to sata-device  controller to sata-controller
  stop-ports to usable                   \ all of them, before using one
  32 0 do
    usable i rshift 1 and  drives max-drives < and if
      i controller ahci-port dup disk-connected? if add-sata else drop then
    then
  loop ;

' find-drives catch drop
