\ The programs in the tables of the firmware. They are in AML, the bytecode of ACPI, and describe the devices of the computer
\ that are on no bus where the system could look for them. Running them would take an interpreter. But names of devices
\ and lists of what they use are constants in nearly all of them, so searching for these is enough.

\ Every ACPI table begins with its name and its length. This is the one about the hardware.
4 offset: table-length
36 constant table-header
: fixed-table ( -- table | 0 ) s" FACP" drop 0 acpi-table ;
 40 offset: main-program                 \ address of the AML, in 32 bits
140 offset: main-program-64              \ in newer versions
: map-table ( address -- table ) \ with some room, so that a search can look past the end
  dup table-header map-device table-length l@ 16 + map-device ;
: main-table { | table program -- table | 0 }
  fixed-table to table  table 0= if 0 exit then
  table table-length l@ 148 >= if table main-program-64 @ to program then
  program 0= if table main-program l@ to program then
  program if program map-table else 0 then ;
\ Number 0 is the main program, and the others are additions. The length is 0 after the last one.
: acpi-program ( n -- text length )
  ?dup if 1- >r s" SSDT" drop r> acpi-table dup if map-table then else main-table then
  dup if dup table-header +  swap table-length l@ table-header - 0 max else 0 then ;
: lend-program ( n -- text length ) acpi-program dup if lend then ;
1 2 ' lend-program service-by acpi-program

\ A name such as AMDI0010 is a text with a 0 at its end. One of seven characters, such as PNP0C50, can also be packed into
\ four bytes: five bits for each letter, and the digits.
4 buffer: packed-name
: pack-name { name length -- } \ the letters, and then the digits
  0 3 0 do 32 * name i + c@ 31 and or loop
  dup 8 rshift packed-name c!  packed-name 1+ c!
  base @ hex  name 3 + 4 text>n 0= if 0 then  swap base !
  dup 8 rshift packed-name 2 + c!  packed-name 3 + c! ;
: bytes-at? { address bytes length -- flag } \ TEXT= would ignore capitals
  length 0 ?do address i + c@ bytes i + c@ <> if false unloop exit then loop true ;
: find-device-name { text length name size | first packed? -- address | 0 } \ the first place
  size 7 = to packed?  packed? if name size pack-name then  name c@ to first
  length size - 1+ 0 max 0 ?do
    text i + c@ first = if text i + name size bytes-at? if text i + size + c@ 0= if text i + unloop exit then then then
    packed? if text i + packed-name 4 bytes-at? if text i + unloop exit then then
  loop 0 ;
: acpi-device? { name length | n -- flag }
  begin n acpi-program dup while
    name length find-device-name if true exit then  1 +to n
  repeat 2drop false ;

export acpi-program find-device-name acpi-device?
