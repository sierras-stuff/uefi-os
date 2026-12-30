\ Turning the computer off.
\
\ A code has to be written to a port. Which port is in an ACPI table, but the code is in a
\ program in AML, the bytecode of ACPI, which defines _S5, the state in which the computer is
\ off. That is a package (a list) whose first two numbers are the codes. Other definitions can
\ be programs, which would take an AML interpreter, but this one is a constant, so searching
\ for its name is enough.

\ Every ACPI table begins with its name and its length. This is the one about the hardware.
4 offset: table-length
36 constant table-header
: fixed-table ( -- table | 0 ) s" FACP" drop 0 acpi-table ;
 40 offset: main-program                 \ address of the AML, in 32 bits
 48 offset: enable-port                  \ writing the value here lets us control the power
 52 offset: enable-value
 64 offset: control-port-a
 68 offset: control-port-b               \ 0 if there is only one
140 offset: main-program-64              \ in newer versions

: aml-number ( address -- address n ) \ and moves past it. n is -1 if it is something else
  dup c@ dup 2 < if swap 1+ swap exit then
  $0a = if 1+ dup 1+ swap c@ else -1 then ;
: off-codes-at ( address -- a b true | false )
  dup 4 s" _S5_" text=  over 4 + c@ $12 = and 0= if drop false exit then
  \ The top two bits of the size say how many more bytes it has. The number of items follows.
  5 + dup c@ 6 rshift + 2 +
  aml-number swap aml-number nip
  2dup or 0< if 2drop false else true then ;
: map-table ( address -- table ) \ with some room, so that the search can look past the end
  dup table-header map-device table-length l@ 16 + map-device ;
: off-codes-in ( table -- a b true | false )
  dup table-header + swap dup table-length l@ + over max swap ?do
    i off-codes-at if true unloop exit then
  loop false ;
\ They are nearly always in the main program, but may be in an additional one.
: off-codes ( table -- a b true | false )
  dup table-length l@ 148 < if 0 else dup main-program-64 @ then
  ?dup 0= if main-program l@ else nip then
  ?dup if map-table off-codes-in if true exit then then
  0 begin s" SSDT" drop over acpi-table ?dup while
    map-table off-codes-in if rot drop true exit then 1+
  repeat drop false ;

: controlled? ( port -- flag ) port-w@ 1 and 0<> ;
: take-control ( table -- ) \ the firmware may have it until we ask
  dup control-port-a l@ controlled? if drop exit then
  dup enable-port l@ 0= if drop exit then
  dup enable-value c@ over enable-port l@ port-c!
  control-port-a l@ 300 0 do dup controlled? if leave then 10 ms loop drop ;
: sleep ( code port -- )
  dup 0= if 2drop exit then
  tuck port-w@ $3c00 invert and  swap 7 and 10 lshift or  $2000 or  swap port-w! ;

: (shutdown) ( -- )
  fixed-table ?dup if
    dup control-port-a l@ if
      dup off-codes if                   \ table a b
        2 pick take-control
        2 pick control-port-b l@ rot 3 pick control-port-a l@ sleep  sleep
        1000 ms                          \ it may take a moment
      then
    then drop
  then true abort" this computer cannot be turned off by software" ;

public (shutdown)
