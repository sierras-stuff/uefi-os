\ The IOMMU of computers with Intel processors, called VT-d. The table DMAR of the firmware lists its units.

\ ---- Registers of a unit. Some have 64 bits.
 8 offset: iommu-abilities
16 offset: iommu-more-abilities
24 offset: iommu-command
28 offset: iommu-state
32 offset: iommu-root                    \ where the table of buses is
40 offset: iommu-forget-devices
52 offset: iommu-fault-state

\ ---- Finding the units

48 constant dmar-header
: entry-words ( entry -- type length ) dup w@ swap 2 + w@ ;
: add-unit { entry | unit -- }
  unit-count max-units =  entry 6 + w@ or if exit then   \ The second number is for very large computers.
  unit-count nth-unit to unit
  entry 8 + @ 4096 map-device unit unit-registers !  entry unit unit-entry !  1 +to unit-count ;
: find-units { | table end -- }
  s" DMAR" drop 0 acpi-table to table  table 0= if exit then
  table 4 + l@ table + to end  dmar-header +to table
  begin table end u< while
    table entry-words 4 max swap 0= if table add-unit then +to table
  repeat ;

\ An entry ends with the devices that the unit is for. A device can be behind bridges, so it is given as a path, and what is
\ behind a bridge can be given as a whole.
: behind-bridge ( bridge -- first last ) 24 pci@ dup 8 rshift 255 and swap 16 rshift 255 and ;
: path-step ( bus address -- device ) dup c@ 3 lshift swap 1+ c@ or  swap 8 lshift or ;
: path-device { scope | device -- device }
  scope 5 + c@ scope 6 + path-step to device
  scope 1+ c@ 8 ?do device behind-bridge drop  scope i + path-step to device 2 +loop
  device ;
: in-scope? { device scope | found -- flag }
  scope path-device to found
  scope c@ 1 = if found device = exit then
  scope c@ 2 = if device 8 rshift  found behind-bridge 1+ within exit then
  false ;
: names-device? { device unit | entry -- flag }
  unit unit-entry @ to entry
  entry 16 + begin dup entry 2 + w@ entry + u< while
    device over in-scope? if drop true exit then
    dup 1+ c@ 6 max +
  repeat drop false ;
: intel-unit-for { device | rest -- unit | 0 } \ One unit can be for all that no other one names.
  unit-count 0 ?do
    device i nth-unit names-device? if i nth-unit exit then
    i nth-unit unit-entry @ 4 + c@ 1 and if i nth-unit to rest then
  loop rest ;

\ ---- Talking to a unit

\ The commands are bits that stay as they are, except for some that are only for once.
: kept-state ( unit -- n ) unit-registers @ iommu-state l@ $96ffffff and ;
: command-unit { bits unit -- }
  unit kept-state bits or unit unit-registers @ iommu-command l!
  uptime begin unit unit-registers @ iommu-state l@ bits and 0= while
    dup too-late? abort" the IOMMU does not answer" repeat drop ;
$80000000 constant unit-on   $40000000 constant unit-new-root
 $4000000 constant unit-queued           \ The firmware may have used it with a queue of commands.
1 63 lshift constant unit-busy
\ It remembers what it has read from the tables, so it has to forget that after each change.
: forget-devices ( unit -- )
  unit-registers @ iommu-forget-devices  unit-busy 1 61 lshift or over !  unit-busy 0 rot wait-for-unit ;
: forget-all-pages { unit | address -- }
  unit unit-registers @ dup iommu-more-abilities @ 8 rshift 1023 and 16 * + 8 + 8 map-device to address
  unit-busy $1003 48 lshift or address !  unit-busy 0 address wait-for-unit ;
: forget-all ( unit -- ) dup forget-devices forget-all-pages ;

: intel-forget-pages ( number unit -- ) nip forget-all-pages ;
: intel-page ( address -- entry ) 3 or ;
: intel-table ( table level -- entry ) drop 3 or ;

\ ---- Turning a unit on. At first, all devices can use all memory.

\ The tables of pages have four levels, or three in small units.
: intel-levels ( unit -- n ) unit-registers @ iommu-abilities @ 10 rshift 1 and 3 + ;
: intel-works? { unit | abilities -- flag }
  unit unit-registers @ iommu-abilities @ to abilities
  abilities 9 rshift 3 and 0<>                           \ tables with three or four levels
  abilities 4 rshift 1 and 0= and                        \ no help with its own memory
  unit unit-registers @ iommu-more-abilities @ 6 rshift 1 and and 0<> ;    \ devices without tables
: device-rights ( number unit -- n ) intel-levels 2 - swap 8 lshift or ;
: start-intel { unit | buses all -- }
  unit unit-table @ if exit then
  new-table to buses  new-table to all
  256 0 do
    9 all i 16 * + !  1 unit device-rights all i 16 * + 8 + !      \ 9: this is valid, and needs no tables
    all 1 or buses i 16 * + !
  loop
  all 4096 flush-lines  buses 4096 flush-lines
  unit unit-registers @ iommu-state l@ unit-queued and if
    unit kept-state unit-queued invert and unit unit-registers @ iommu-command l! then
  buses unit unit-registers @ iommu-root !
  unit-new-root unit command-unit  unit forget-all  unit-on unit command-unit
  all unit unit-free !  buses unit unit-table ! ;

: stop-intel ( unit -- ) dup kept-state unit-on invert and swap unit-registers @ iommu-command l! ;

\ ---- Restricting a device. DEVICE-ENTRY has two cells in a table for its bus.

: device-entry { device unit | bus table -- entry }
  device 8 rshift 16 * unit unit-table @ + to bus
  bus @ -4096 and to table
  table unit unit-free @ = if            \ It is the one that all buses have at first.
    new-table to table
    unit unit-free @ table 4096 move  table 4096 flush-lines  table 1 or bus set-entry
  then  table device 255 and 16 * + ;
: intel-block { device unit -- } \ It reaches nothing.
  0 device unit device-entry set-entry  unit forget-all ;
: intel-restrict { table number device unit | entry -- } \ It reaches what is in TABLE.
  device unit intel-block
  device unit device-entry to entry
  number unit device-rights entry cell+ set-entry  table 1 or entry set-entry  unit forget-all ;

: intel-release { device unit | entry -- } \ It reaches everything again.
  device unit device-entry to entry
  0 entry set-entry  1 unit device-rights entry cell+ set-entry  9 entry set-entry  unit forget-all ;

\ ---- What devices have tried to reach. A unit has room for some of these, which the list makes free again.

: intel-faults { unit xt | registers first place -- }
  unit unit-registers @ to registers
  registers registers iommu-abilities @ 24 rshift 1023 and 16 * + to first
  registers iommu-abilities @ 40 rshift 255 and 1+ 0 do
    first i 16 * + 16 map-device to place
    place 8 + @ 0< if
      place @ -4096 and  place 8 + @ dup $ffff and  swap 62 rshift 1 and if fault-read else fault-write then  xt execute
      unit-busy place 8 + !
    then
  loop
  1 registers iommu-fault-state l! ;

create intel-words
  ' intel-unit-for ,  ' intel-works? ,  ' intel-levels ,  ' start-intel ,  ' stop-intel ,  ' intel-block ,  ' intel-restrict ,  ' intel-release ,
  ' intel-forget-pages ,  ' intel-page ,  ' intel-table ,  ' intel-faults ,
: use-intel ( -- ) find-units  unit-count if intel-words to unit-kind then ;
use-intel
