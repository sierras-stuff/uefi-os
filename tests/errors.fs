\ Mistakes must be reported, and must leave a working prompt.
\ Most of them are found by the hardware: a page fault means that a stack is empty or
\ full, and the kernel turns it into an error that CATCH can get.

\ CATCH gets what THROW throws, and puts the stack back to its old depth.
: thrower 5 throw ;
: deep ['] thrower catch 1+ throw ;
T{ ' thrower catch ' deep catch 7 0 throw -> 5 6 7 }T
T{ 1 2 ' + catch -> 3 0 }T

\ It also gets errors that the kernel reports. Their number is always -1.
: bad-address 0 @ ;
T{ ' bad-address catch -> -1 }T
\ expect: error: cannot access address $0
: underflow begin drop again ;
T{ ' underflow catch depth start @ - -> -1 1 }T
\ expect: error: stack underflow
: runaway recurse 1 ;
: once 4 3 do i loop ;
T{ ' runaway catch once -> -1 3 }T
\ expect: error: return stack overflow
T{ s" nonsense5" ' evaluate catch nip nip -> -1 }T
\ expect: error: nonsense5 is not defined

\ What nothing catches is reported at the prompt, and the rest of the line is dropped.
5 throw
\ expect: error: nothing caught 5
drop
\ expect: error: stack underflow

\ Every stack has an end, also the one of the kernel.
: forever begin 1 again ; forever
\ expect: error: stack overflow
: endless recurse 1 ; endless
\ expect: error: return stack overflow
: unbalanced begin r> drop again ; unbalanced
\ expect: error: return stack underflow
: again-and-again s" again-and-again" evaluate ; again-and-again
\ expect: error: kernel stack overflow

\ Wrong addresses and numbers
0 @
\ expect: error: cannot access address $0
1 0 /
\ expect: error: divide error
-1 execute
\ expect: error: cannot access address $7

\ Names that do not exist, and definitions that are wrong. None of these leaves a
\ definition open.
nonsense
\ expect: error: nonsense is not defined
if
\ expect: error: if only works inside a definition
: open if ;
\ expect: error: unfinished IF, DO, BEGIN or similar in this definition
open
\ expect: error: open is not defined
: broken nonsense2 ;
\ expect: error: nonsense2 is not defined
] nonsense3
\ expect: error: nonsense3 is not defined

\ Asking for too much memory, or giving back pages that were not allocated. The dictionary has room
\ for the first line, which is undone at the end: FORGET would search all of it.
$200000 5000000 allot allot
1 allot 100000000 allot
\ expect: error: dictionary full
-7097153 allot
0 1 free-pages
\ expect: error: those pages are not allocated

\ Settings that would make the prompt unusable are put right.
99 base ! 1 .
\ expect: error: BASE must be from 2 to 36; it is now 10
true canvas nonsense4
\ expect: error: nonsense4 is not defined

\ After all this, everything still works.
: factorial dup 1 > if dup 1- recurse * then ;
T{ 20 factorial -> 2432902008176640000 }T
T{ depth start @ - state @ -> 0 0 }T
