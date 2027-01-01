\ The IOMMU of computers with AMD processors, called AMD-Vi. The table IVRS of the firmware lists its units.
\
\ Each unit has one table with an entry for each device. An entry of zeros lets the device use all memory, so the table is
\ empty at first. The unit gets commands from a ring in memory, and notes in another one what it has blocked.

\ ---- Registers of a unit, all with 64 bits
    0 offset: amd-devices                \ the table of devices. The low bits say how many pages it has, less one.
    8 offset: amd-commands               \ both rings. Bits 56 to 59 say how many entries they have: 8 is for 2^8.
   16 offset: amd-events
   24 offset: amd-control
   48 offset: amd-abilities
$2000 offset: amd-command-head           \ where the unit reads, in bytes from the start of the ring
$2008 offset: amd-command-tail           \ where the kernel writes
$2010 offset: amd-event-head             \ the reverse
$2018 offset: amd-event-tail
$2020 offset: amd-state
$4000 constant amd-registers-size
8 56 lshift constant ring-length         \ a page, as an entry has 16 bytes

\ In AMD-CONTROL
   1 constant amd-on          4 constant amd-notes-events    $1000 constant amd-takes-commands
$400 constant amd-coherent               \ It looks into the caches of the processor.

\ ---- Finding the units. The table can describe each one several times: a newer type has the same and more.

48 constant ivrs-header
: block-length ( block -- n ) 2 + w@ 4 max ;
: amd-block? ( block -- flag ) \ of a type that is known, and not for very large computers
  dup c@ dup $10 = over $11 = or swap $40 = or  swap 16 + w@ 0= and ;
: known-unit { registers -- unit | 0 }
  unit-count 0 ?do i nth-unit unit-registers @ registers = if i nth-unit exit then loop 0 ;
: add-amd { block | registers unit -- }
  block 8 + @ amd-registers-size map-device to registers
  registers known-unit to unit
  unit if
    block c@ unit unit-entry @ c@ > if block unit unit-entry ! then exit
  then
  unit-count max-units =  registers amd-control @ -1 = or if exit then       \ All bits: there is nothing.
  unit-count nth-unit to unit
  registers unit unit-registers !  block unit unit-entry !  1 +to unit-count ;
: find-amd { | table end -- }
  s" IVRS" drop 0 acpi-table to table  table 0= if exit then
  table 4 + l@ table + to end  ivrs-header +to table
  begin table end u< while
    table amd-block? if table add-amd then  table block-length +to table
  repeat ;

\ A block ends with the devices of the unit: all, single ones, or the first and the last of a range. Some are seen under the
\ number of another one, for example behind an old bridge. These cannot be restricted alone, so this says no for them.
  1 constant names-all       2 constant names-one      3 constant names-first   4 constant names-last
$42 constant names-other   $43 constant names-first-other      \ with the other number
$46 constant names-one-more  $47 constant names-first-more     \ as 2 and 3, with more about the device
$f0 constant names-text                  \ a device that is not on PCI
: name-length ( entry -- n )
  dup c@ $80 < if c@ 6 rshift 4 swap lshift exit then
  dup c@ names-text = if 21 + c@ 22 + else drop $10000 then ;  \ What is not known ends the list.
: amd-names? { device unit | entry end first others named other -- flag }
  unit unit-entry @ dup to entry dup block-length + to end
  entry c@ $10 = if 24 else 40 then +to entry
  begin entry end u< while
    entry 1+ w@ entry c@ case
      names-all of drop true to named endof
      names-one of device = if true to named then endof
      names-one-more of device = if true to named then endof
      names-first of to first false to others endof
      names-first-more of to first false to others endof
      names-first-other of to first true to others  entry 5 + w@ device = if true to other then endof
      names-other of device =  entry 5 + w@ device = or if true to other then endof
      names-last of device first rot 1+ within if others if true to other else true to named then then endof
      nip
    endcase
    entry name-length +to entry
  repeat  named other 0= and ;
: amd-unit-for { device -- unit | 0 }
  unit-count 0 ?do device i nth-unit amd-names? if i nth-unit exit then loop 0 ;

\ ---- Commands. The highest four bits say which one it is.

: amd-command { first second unit | registers tail next -- }
  unit unit-registers @ to registers
  registers amd-command-tail @ to tail  tail 16 + 4095 and to next
  uptime begin registers amd-command-head @ next = while
    dup too-late? abort" the IOMMU does not answer" repeat drop
  first unit unit-commands @ tail + set-entry  second unit unit-commands @ tail + cell+ set-entry
  next registers amd-command-tail ! ;
\ The unit writes this number to memory when it has done all commands before that.
0 value commands-done
: finish-commands { unit | place -- }
  unit unit-commands @ 4096 + to place  1 +to commands-done
  1 60 lshift place or 1 or  commands-done unit amd-command
  -1 commands-done place wait-for-unit ;
: forget-device { device unit -- } 2 60 lshift device or  0 unit amd-command ;
: forget-number { number unit -- } \ all pages in the tables with this number
  3 60 lshift number 32 lshift or  $7ffffffffffff003 unit amd-command ;
: amd-forget-pages ( number unit -- ) tuck forget-number finish-commands ;

\ ---- Turning a unit on

: amd-levels ( unit -- n ) drop 4 ;
: amd-works? ( unit -- flag ) unit-registers @ amd-abilities @ 10 rshift 3 and 3 <> ;    \ 3: it has no tables of pages
\ How the unit treats the order of accesses is a matter of the hardware, which the firmware knows.
: firmware-wishes ( unit -- n )
  unit-entry @ 1+ c@ { flags }
  flags 1 and 1 lshift  flags 2 and 7 lshift or  flags 4 and 7 lshift or  flags 8 and 8 lshift or ;
: forget-everything { unit -- }
  unit unit-registers @ amd-abilities @ 6 rshift 1 and if 8 60 lshift 0 unit amd-command
  else $10000 0 do i unit forget-device loop then
  unit finish-commands ;
: start-amd { unit | registers wanted -- }
  unit unit-table @ if exit then
  unit unit-registers @ to registers
  512 new-tables unit unit-table !       \ for all 65536 possible devices
  2 new-tables unit unit-commands !  1 new-tables unit unit-events !
  0 registers amd-control !              \ The firmware may have used it.
  unit unit-table @ 511 or registers amd-devices !
  unit unit-commands @ ring-length or registers amd-commands !
  unit unit-events @ ring-length or registers amd-events !
  0 registers amd-command-head !  0 registers amd-command-tail !
  0 registers amd-event-head !    0 registers amd-event-tail !
  unit firmware-wishes amd-coherent or amd-takes-commands or amd-notes-events or to wanted
  wanted registers amd-control !  wanted amd-on or registers amd-control !
  unit forget-everything ;

: stop-amd ( unit -- ) 0 swap unit-registers @ amd-control ! ;

\ ---- The entry of a device has four cells. The first one has the table of pages, the second the number of that, and the
\ others are about interrupts, which are not changed.

3 constant amd-blocks                    \ The entry is valid, and allows nothing.
3 61 lshift constant amd-allows          \ reading and writing
: amd-entry ( device unit -- entry ) unit-table @ swap 32 * + ;
: change-device { first number device unit | entry before -- }
  device unit amd-entry to entry  entry cell+ @ to before
  amd-blocks entry set-entry  device unit forget-device  unit finish-commands
  number entry cell+ set-entry  first entry set-entry
  device unit forget-device  before unit forget-number  number unit forget-number  unit finish-commands ;
: amd-block { device unit -- } amd-blocks 0 device unit change-device ;
: amd-release { device unit -- } 0 0 device unit change-device ;
: amd-restrict { table number device unit -- }
  table amd-blocks or  unit amd-levels 9 lshift or  amd-allows or  number device unit change-device ;

\ An entry for a table has the level of that table, and one for a page has 0 there. Bit 60 is for the caches.
: amd-page ( address -- entry ) 1 or  1 60 lshift or  amd-allows or ;
: amd-table ( table level -- entry ) 9 lshift or 1 or  amd-allows or ;

\ ---- What devices have tried to reach

\ Only some kinds of events are about a device: 1 for a wrong entry, 2 for an address, and 8 for another wrong request.
: amd-event { event xt | kind access -- }
  event @ 60 rshift 15 and to kind
  kind 1 = kind 2 = or kind 8 = or 0= if exit then
  \ It only says what the access was if the page exists, and only one of both is not allowed.
  fault-unknown to access
  kind 2 =  event @ 52 rshift 1 and and if event @ 53 rshift 1 and if fault-write else fault-read then to access then
  event cell+ @  event @ $ffff and  access xt execute ;
\ If the ring was full, the unit has stopped noting events until it is told to go on.
: restart-events { registers | wanted -- }
  registers amd-state @ 1 and 0= if exit then
  registers amd-control @ to wanted
  wanted amd-notes-events invert and registers amd-control !  1 registers amd-state !  wanted registers amd-control ! ;
: amd-faults { unit xt | registers head -- }
  unit unit-table @ 0= if exit then
  unit unit-registers @ to registers  registers amd-event-head @ to head
  begin head registers amd-event-tail @ <> while
    unit unit-events @ head + xt amd-event
    head 16 + 4095 and to head
  repeat  head registers amd-event-head !  registers restart-events ;

create amd-words
  ' amd-unit-for ,  ' amd-works? ,  ' amd-levels ,  ' start-amd ,  ' stop-amd ,  ' amd-block ,  ' amd-restrict ,  ' amd-release ,
  ' amd-forget-pages ,  ' amd-page ,  ' amd-table ,  ' amd-faults ,
: use-amd ( -- ) unit-count if exit then  find-amd  unit-count if amd-words to unit-kind then ;
use-amd
