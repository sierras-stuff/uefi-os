\ The IOMMU, which sits between the devices and the memory. Without it, a device that writes to memory on its own
\ can reach all of it, whatever its driver is allowed to do. Computers with Intel and with AMD processors have different
\ kinds (intel-iommu.fs, amd-iommu.fs). This file has what both have in common.
\
\ It is off until a driver in user mode gets a device. Then that device only reaches the memory that the kernel gives to
\ it (devices.fs), and all others go on as before. This is the same address for the device and the driver.

\ A computer can have several units, each for some of its devices. A table of the firmware lists them.
structure
  cell: unit-registers
  cell: unit-entry                       \ its entry in the table of the firmware
  cell: unit-table                       \ the table of devices, or of buses, or 0 while the unit is off
  cell: unit-free                        \ Intel: a table for the devices of a bus, all of which are free to use all memory
  cell: unit-commands                    \ AMD: memory for commands
  cell: unit-events                      \ AMD: memory where it notes what it has blocked
  cell: unit-failed                      \ It did not start, so it is not used.
end-structure unit-size
8 unit-size table: nth-unit
0 value unit-count

\ The words that differ. All units of a computer are of the same kind.
0 value unit-kind                        \ a list of such words, in this order
: kind-word: ( offset "name" -- offset ) create dup , cell+ does> @ unit-kind + @ execute ;
structure
  kind-word: unit-for                    \ device -- unit | 0
  kind-word: unit-works?                 \ unit -- flag
  kind-word: unit-levels                 \ unit -- n: how many levels the tables of pages have
  kind-word: start-unit                  \ unit --: At first, all devices can use all memory.
  kind-word: stop-unit                   \ unit --: It checks nothing.
  kind-word: block-device                \ device unit --: It reaches nothing.
  kind-word: restrict-device             \ table number device unit --: It reaches what is in this table of pages.
  kind-word: forget-pages                \ number unit --: after a change in the table of pages with this number
  kind-word: page-entry                  \ address -- entry: the entry for a page that the device can read and write
  kind-word: table-entry                 \ table level -- entry: the one for a table, and the level of that
  kind-word: each-fault                  \ unit xt --: for what it has blocked. xt: address device access --
drop
0 enum: fault-read fault-write fault-unknown             \ ACCESS
: find-unit ( device -- unit | 0 ) unit-count if unit-for else drop 0 then ;
: usable-unit? ( unit -- flag ) dup unit-failed @ if drop false else unit-works? then ;
\ Most computers can work without the IOMMU, so an error here is only shown.
: unit-starts? { unit -- flag }
  unit unit-table @ if true exit then
  unit ['] start-unit catch 0= if true exit then  drop
  ." The IOMMU does not start, so it is not used." cr
  true unit unit-failed !  unit stop-unit  0 unit unit-table !  false ;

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
: new-tables ( n -- table ) \ pages with zeros
  dup pages dup 0= abort" there is no memory for the tables of the IOMMU"
  dup rot 4096 * 2dup erase flush-lines ;
: new-table ( -- table ) 1 new-tables ;

: wait-for-unit { bits wanted address | start -- }
  uptime to start
  begin address @ bits and wanted <> while  start too-late? abort" the IOMMU does not answer"  repeat ;

\ The tables of pages have an entry for each page, as those of the processor.
$ffffffffff000 constant entry-address
: entry-for { address table level -- entry } \ makes the tables on the way to it
  begin
    table  address level 1- 9 * 12 + rshift 511 and cells +
    -1 +to level
  level while
    dup @ 0= if new-table level table-entry over set-entry then
    @ entry-address and to table
  repeat ;
: page-allowed? { address table level -- flag } \ changes nothing, so any processor can do it
  begin
    table  address level 1- 9 * 12 + rshift 511 and cells + @  -1 +to level
  dup 0<> level 0<> and while
    entry-address and to table
  repeat 0<> ;
: allow-page { address table unit -- } address page-entry  address table unit unit-levels entry-for  set-entry ;
: forbid-page { address table unit -- } 0  address table unit unit-levels entry-for  set-entry ;
: free-tables { table level -- }
  level 1 > if
    512 0 do table i cells + @ ?dup if entry-address and level 1- recurse then loop
  then  table 1 free-pages ;

: .hex ( n digits -- ) 1- 0 swap do dup i 4 * rshift 15 and digit emit -1 +loop drop ;
: .device ( device -- ) dup 8 rshift 2 .hex ." :" dup 3 rshift 31 and 2 .hex ." ." 7 and 1 .hex ;
