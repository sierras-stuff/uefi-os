\ Turning the computer off, and restarting it.
\
\ For the first, a code has to be written to a port. Which port is in an ACPI table, but the code
\ is in a program in AML, the bytecode of ACPI, which defines _S5, the state in which the computer
\ is off. That is a package (a list) whose first two numbers are the codes. Other definitions can
\ be programs, which would take an AML interpreter, but this one is a constant, so searching
\ for its name is enough.

\ Every ACPI table begins with its name and its length. This is the one about the hardware.
4 offset: table-length
36 constant table-header
: fixed-table ( -- table | 0 ) s" FACP" drop 0 acpi-table ;
 40 offset: main-program                 \ address of the AML, in 32 bits
 48 offset: enable-port                  \ writing the value here gives the OS control of the power
 52 offset: enable-value
 64 offset: control-port-a
 68 offset: control-port-b               \ 0 if there is only one
140 offset: main-program-64              \ in newer versions

: aml-number ( address -- address n ) \ and moves past it. n is -1 if it is something else
  dup c@ dup 2 < if swap 1+ swap exit then
  $0a = if 1+ dup 1+ swap c@ else -1 then ;
: off-codes-at { address | a b -- a b true | false }
  address 4 s" _S5_" text=  address 4 + c@ $12 = and 0= if false exit then
  \ The top two bits of the size say how many more bytes it has. The number of items follows.
  5 +to address  address c@ 6 rshift 2 + +to address
  address aml-number to a  aml-number to b  drop
  a b or 0< if false else a b true then ;
: map-table ( address -- table ) \ with some room, so that the search can look past the end
  dup table-header map-device table-length l@ 16 + map-device ;
: off-codes-in { table -- a b true | false }
  table table-length l@ table-header max table +  table table-header + ?do
    i off-codes-at if true exit then
  loop false ;
\ They are nearly always in the main program, but may be in an additional one.
: off-codes { table | program n -- a b true | false }
  table table-length l@ 148 >= if table main-program-64 @ to program then
  program 0= if table main-program l@ to program then
  program if program map-table off-codes-in if true exit then then
  begin s" SSDT" drop n acpi-table ?dup while
    map-table off-codes-in if true exit then  1 +to n
  repeat false ;

: controlled? ( port -- flag ) port-w@ 1 and 0<> ;
: take-control { table | port -- } \ the firmware may control it until the system asks for it
  table control-port-a l@ to port
  port controlled?  table enable-port l@ 0= or if exit then
  table enable-value c@ table enable-port l@ port-c!
  300 0 do port controlled? if leave then 10 ms loop ;
: sleep ( code port -- )
  dup 0= if 2drop exit then
  tuck port-w@ $3c00 invert and  swap 7 and 10 lshift or  $2000 or  swap port-w! ;

: (shutdown) { | table a b -- }
  fixed-table to table
  table if table control-port-a l@ if table off-codes if
    to b to a  table take-control
    rest-nvme
    a table control-port-a l@ sleep  b table control-port-b l@ sleep
    1000 ms                              \ it may take a moment
  then then then
  wake-nvme  true abort" this computer cannot be turned off by software" ;

\ There are three ways to restart. Newer computers have a register for it, which the ACPI table describes.
112 offset: hardware-flags               \ bit 10: there is such a register
116 offset: restart-kind                 \ 0 if it is in memory, and 1 if it is a port
120 offset: restart-register
128 offset: restart-value
200 constant restart-patience            \ milliseconds
: restart-by-acpi { | table -- }
  fixed-table to table
  table 0= if exit then
  table table-length l@ 129 <  table hardware-flags l@ $400 and 0= or if exit then
  table restart-kind c@ case
    0 of table restart-value c@  table restart-register @ 1 map-device c! endof
    1 of table restart-value c@  table restart-register @ port-c! endof
  endcase
  restart-patience pause-ms ;
\ In older ones, the keyboard controller does it.
: restart-by-keyboard ( -- ) $fe $64 port-c!  restart-patience pause-ms ;
\ Without a table of interrupts, an exception makes the processor restart.
create no-table 0 , 0 ,
code restart-by-exception ( -- )
  cli
  mov rax, no-table
  db $0f, $01, $18                       ; lidt [rax]
  int3
  ret
end-code compile-only
: (reboot) ( -- ) undisturbed rest-nvme restart-by-acpi restart-by-keyboard restart-by-exception ;

export (shutdown) (reboot)
