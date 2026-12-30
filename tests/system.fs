\ What the kernel offers to Forth: time, memory and text output.

\ The clock. The upper limit leaves some room, as the computer may be busy.
T{ uptime 100 ms uptime swap - 100 120 within -> true }T

\ Pages of memory have an address, and can be given back.
T{ pages-free 3 pages dup 0= swap 3 free-pages swap pages-free = -> false true }T

\ Numbers as text
T{ -1234 n>text swap c@ -> 5 45 }T

\ What the words for output print
cr -42 . 42 5 .r -1 1 .r space hex 255 decimal . 1 2 .s 2drop
\ expect: -42    42-1 597 <2> 1 2  ok
