\ The stack and arithmetic: the words in assembly that everything else is made of.

\ Moving items around
T{ 1 2 swap -> 2 1 }T
T{ 1 2 over -> 1 2 1 }T
T{ 1 2 3 rot -> 2 3 1 }T
T{ 1 2 3 -rot -> 3 1 2 }T
T{ 1 2 nip -> 2 }T
T{ 1 2 tuck -> 2 1 2 }T
T{ 1 2 3 4 2swap -> 3 4 1 2 }T
T{ 1 2 3 4 2over -> 1 2 3 4 1 2 }T
T{ 5 6 7 2 pick -> 5 6 7 5 }T
T{ 0 ?dup 5 ?dup -> 0 5 5 }T

\ Arithmetic. Division rounds towards zero, and */ must not overflow in the middle.
T{ 7 -3 + 7 -3 - 7 -3 * -> 4 10 -21 }T
T{ -7 2 / -7 2 mod 17 5 /mod -> -3 -1 2 3 }T
T{ 4000000000000000000 6 8 */ -> 3000000000000000000 }T
T{ 7 10 4 */mod -> 2 17 }T
T{ -5 abs 3 9 min 3 9 max -> 5 3 9 }T

\ Bits. A shift by 64 or more gives 0, unlike the instruction of the processor.
T{ 1 63 lshift 1 64 lshift -1 63 rshift -8 2/ -> $-8000000000000000 0 1 -4 }T
T{ 12 10 and 12 10 or 12 10 xor 0 invert -> 8 14 6 -1 }T

\ Comparing, signed and unsigned
T{ 1 2 < 2 1 < 1 2 > -1 1 u< 3 3 = 3 3 <> -> true false false false true false }T
T{ 5 1 10 within 10 1 10 within 1 1 10 within -> true false true }T

\ Ways to write a number
T{ $ff %101 #12 $-1 'A' -> 255 5 12 -1 65 }T
T{ hex ff decimal -> 255 }T
