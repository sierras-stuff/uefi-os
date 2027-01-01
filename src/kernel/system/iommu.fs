\ The IOMMU, which sits between the devices and the memory. Without it, a device that writes to memory on its own
\ can reach all of it, whatever its driver is allowed to do. This is for the kind of Intel computers, called VT-d.
\
\ It is off until a driver in user mode gets a device. Then that device only reaches the memory that the kernel gives to
\ it (devices.fs), and all others go on as before. This is the same address for the device and the driver.
\
\ A computer can have several units, each for some of its devices. The table DMAR of the firmware lists them.

\ ---- Registers of a unit. Some have 64 bits.
 8 offset: iommu-abilities
16 offset: iommu-more-abilities
24 offset: iommu-command
28 offset: iommu-state
32 offset: iommu-root                    \ where the table of buses is
40 offset: iommu-forget-devices
52 offset: iommu-fault-state

structure
  cell: unit-registers
  cell: unit-entry                       \ its entry in the table of the firmware
  cell: unit-buses                       \ the table of buses, or 0 while the unit is off
  cell: unit-free                        \ a table for the devices of a bus, all of which are free to use all memory
end-structure unit-size
8 constant max-units
max-units unit-size table: nth-unit
0 value unit-count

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
find-units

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
: unit-for { device | rest -- unit | 0 } \ One unit can be for all that no other one names.
  unit-count 0 ?do
    device i nth-unit names-device? if i nth-unit exit then
    i nth-unit unit-entry @ 4 + c@ 1 and if i nth-unit to rest then
  loop rest ;

\ ---- Tables in memory. Some units do not see what is still in the cache of the processor.

code flush-lines ( address length -- )
  dpop rcx
  dpop rax
  add rcx, rax
  and rax, -64
.next:
  db $0f, $ae, $38                       ; clflush [rax]
  add rax, 64
  cmp rax, rcx
  jb .next
  mfence
  ret
end-code
: set-entry ( n address -- ) tuck ! 8 flush-lines ;
: new-table ( -- table )
  1 pages dup 0= abort" there is no memory for the tables of the IOMMU"  dup 4096 flush-lines ;

\ ---- Talking to a unit

: wait-for-unit { bits wanted address | start -- }
  uptime to start
  begin address @ bits and wanted <> while  start too-late? abort" the IOMMU does not answer"  repeat ;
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
: forget-pages { unit | address -- }
  unit unit-registers @ dup iommu-more-abilities @ 8 rshift 1023 and 16 * + 8 + 8 map-device to address
  unit-busy $1003 48 lshift or address !  unit-busy 0 address wait-for-unit ;
: forget-all ( unit -- ) dup forget-devices forget-pages ;

\ ---- Turning a unit on. At first, all devices can use all memory.

\ The tables of pages have four levels, or three in small units.
: unit-levels ( unit -- n ) unit-registers @ iommu-abilities @ 10 rshift 1 and 3 + ;
: unit-works? { unit | abilities -- flag }
  unit unit-registers @ iommu-abilities @ to abilities
  abilities 9 rshift 3 and 0<>                           \ tables with three or four levels
  abilities 4 rshift 1 and 0= and                        \ no help with its own memory
  unit unit-registers @ iommu-more-abilities @ 6 rshift 1 and and 0<> ;    \ devices without tables
: device-rights ( number unit -- n ) unit-levels 2 - swap 8 lshift or ;
: start-unit { unit | buses all -- }
  unit unit-buses @ if exit then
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
  all unit unit-free !  buses unit unit-buses ! ;

\ ---- Restricting a device. DEVICE-ENTRY has two cells in a table for its bus.

: device-entry { device unit | bus table -- entry }
  device 8 rshift 16 * unit unit-buses @ + to bus
  bus @ -4096 and to table
  table unit unit-free @ = if            \ It is the one that all buses have at first.
    new-table to table
    unit unit-free @ table 4096 move  table 4096 flush-lines  table 1 or bus set-entry
  then  table device 255 and 16 * + ;
: block-device { device unit -- } \ It reaches nothing.
  0 device unit device-entry set-entry  unit forget-all ;
: restrict-device { table number device unit | entry -- } \ It reaches what is in TABLE.
  device unit block-device
  device unit device-entry to entry
  number unit device-rights entry cell+ set-entry  table 1 or entry set-entry  unit forget-all ;

: free-device { device unit | entry -- } \ It reaches everything again.
  device unit device-entry to entry
  0 entry set-entry  1 unit device-rights entry cell+ set-entry  9 entry set-entry  unit forget-all ;

\ The tables have an entry for each page, as those of the processor.
: entry-for { address table level -- entry } \ makes the tables on the way to it
  begin
    table  address level 1- 9 * 12 + rshift 511 and cells +
    -1 +to level
  level while
    dup @ 0= if new-table 3 or over set-entry then
    @ -4096 and to table
  repeat ;
: allow-page { address table unit -- } address 3 or  address table unit unit-levels entry-for  set-entry ;
: forbid-page { address table unit -- } 0  address table unit unit-levels entry-for  set-entry ;
: free-tables { table level -- }
  level 1 > if
    512 0 do table i cells + @ ?dup if -4096 and level 1- recurse then loop
  then  table 1 free-pages ;

\ ---- What devices have tried to reach. A unit has room for some of these, which the list makes free again.

: .hex ( n digits -- ) 1- 0 swap do dup i 4 * rshift 15 and digit emit -1 +loop drop ;
: .device ( device -- ) dup 8 rshift 2 .hex ." :" dup 3 rshift 31 and 2 .hex ." ." 7 and 1 .hex ;
: each-fault { unit xt | registers first -- } \ xt: fault --
  unit unit-registers @ to registers
  registers registers iommu-abilities @ 24 rshift 1023 and 16 * + to first
  registers iommu-abilities @ 40 rshift 255 and 1+ 0 do
    first i 16 * + 16 map-device
    dup 8 + @ 0< if dup xt execute  unit-busy swap 8 + ! else drop then
  loop
  1 registers iommu-fault-state l! ;
