\ What the kernel offers to Forth: time, memory and text output.

\ The clock. The upper limit leaves some room, as the computer may be busy.
T{ uptime 100 ms uptime swap - 100 120 within -> true }T

\ Pages of memory have an address, and can be given back.
T{ pages-free 3 pages dup 0= swap 3 free-pages swap pages-free = -> false true }T

\ ACCEPT reads a line from the keyboard. What does not fit is ignored, and Backspace works.
create typed-text 8 allot
typed-text 5 accept constant typed-size
\ press: abcdefg
\ press: backspace
X
T{ typed-text typed-size s" abcdX" text= -> true }T

\ Numbers as text, in other bases, and at both ends of what fits
T{ 255 16 base ! n>text decimal s" ff" text= -> true }T
T{ -1 1 rshift invert 2 base ! n>text decimal nip -> 65 }T
\ Printing a number does not change the result of N>TEXT.
T{ 77 n>text 5 . s" 77" text= -> true }T
5 1 base ! .
\ expect: error: BASE must be from 2 to 36; it is now 10
T{ -1234 n>text swap c@ -> 5 45 }T

\ What the words for output print
cr -42 . 42 5 .r -1 1 .r space hex 255 decimal . 1 2 .s 2drop
\ expect: -42    42-1 597 <2> 1 2  ok

\ What drivers use: tables of the firmware, ports, and the numbers of disks.
T{ s" FACP" drop 0 acpi-table 4 s" FACP" text= s" FACP" drop 1 acpi-table s" NONE" drop 0 acpi-table -> true 0 0 }T
\ $cf8 keeps what is written to it, as it says which PCI device is meant.
T{ $80000000 $cf8 port-l! $cf8 port-l@ $cfc port-l@ $ffff and $cfc port-w@ = -> $80000000 true }T
T{ drives 0> drives drive-size drives drive-writable? -> true 0 false }T
1 pages constant sector
\ expect: error: cannot read from that disk
sector 512 0 drives drive-read
\ expect: error: cannot read from that disk
sector 512 0 drive-size 0 drive-read
\ expect: error: cannot read from the disk
sector 512 disk-size disk-read

\ Lists of names with values, which are not in the dictionary. A later name comes before an earlier one.
names: planets
4 s" Mars" planets add-name  3 s" Earth" planets add-name  44 s" Mars" planets add-name
T{ s" earth" planets find-name s" mars" planets find-name s" Pluto" planets find-name -> 3 true 44 true false }T
