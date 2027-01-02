\ SEE: the text it shows has to define the same word again.
include applications/programming/see/main.fs
only forth default-words asm-words internals see-words internals
create see-copy 4000 allot
: again-from-see ( xt -- ) see-word see-text tuck see-copy swap move see-copy swap evaluate ;
: same-text? ( xt -- flag ) \ also after defining it from that text
  dup again-from-see see-word see-text tuck see-copy swap move
  newest see-word see-text rot see-copy swap text= ;

\ One word for each kind of jump, and for text and DOES>
: see1 dup 0< if drop -1 else 0> if 1 else 0 then then ;
: see2 0 begin 1+ dup 10 < while dup 5 = if drop 99 exit then repeat ;
: see3 0 swap 0 ?do i 7 = if leave then i + dup 50 > if unloop exit then 2 +loop ;
: see4 case 1 of ." one" endof 2 of s" two" type endof 3 + 0 endcase ;
: see5 dup 0= abort" zero" 100 swap begin 2dup > while 2/ repeat drop ;
: see6 create , does> @ + ;
: see7 dup if 1- recurse then ; immediate
: see8 begin dup 100 > 0= while 2* dup 64 = until 1+ then ;
T{ ' see1 same-text? ' see2 same-text? ' see3 same-text? -> true true true }T
T{ ' see4 same-text? ' see5 same-text? ' see6 same-text? -> true true true }T
T{ ' see7 same-text? ' see8 same-text? -> true true }T
T{ -5 see1 0 see1 9 see1 -> -1 0 1 }T
T{ see2 5 see3 4 see3 -> 99 6 2 }T
T{ ' see7 again-from-see newest immediate? -> true }T

\ Names of values
: see13 { width height | area } width height * to area area 9 > if area exit then 1 +to area area ;
: see14 { a } create a , does> { n place } place @ n + ;
T{ ' see13 same-text? ' see14 same-text? -> true true }T
T{ 2 5 see13 2 3 see13 -> 10 7 }T
5 see14 see15  see see15
\ expect:   { n place }
\ expect:   place @ n + ;

\ Every word that is part of the system can be shown. A dot for each wordlist shows the tester that this goes on,
\ as it takes long on an emulated processor.
: see-list @ begin dup while dup see-word see-length 0= abort" nothing" @ repeat drop ;
: see-all 0 begin next-wordlist dup while dup see-list [char] . emit repeat drop ;
\ This would notice a kind of word for which SEE leaves something on the stack.
T{ see-all -> }T

\ Machine code, too, can be assembled again from what SEE shows.
code see9 ( n -- n ) .a: dec rax
  jnz .a
  mov rcx, [rbp+rax*8-300]
  call see1
  lock add byte [rcx], 5
  ret end-code
T{ ' see9 same-text? -> true }T

\ What it looks like
see see1
\ expect: : see1 dup 0< if drop -1 else 0> if 1 else 0 then then ;
see see9
\ expect: .1:
\ expect:   dec rax                         ; 48ffc8
\ expect:   jne .1                          ; 75fb
\ expect:   call see1                       ; e807000000
\ expect: end-code
3 24 table: see17
T{ ' see17 again-from-see 2 see17 0 see17 - -> 48 }T
T{ ' split same-text? 24 offset: see16 ' see16 again-from-see 1 see16 -> true 25 }T
see see16
\ expect: 24 offset: see16
see bl
\ expect: 32 constant bl
5 see6 plus5  see plus5
\ expect:   @ + ;
: see10 case bl of 1 endof 2 swap endcase ;  see see10
\ expect: : see10 case bl of 1 endof 2 swap endcase ;

\ Words for functions of the kernel, and variables of the task
see emit
\ expect: 1 procedure: emit console_put
2 test: see-taken? pages_in_use  see see-taken?
\ expect: 2 test: see-taken? pages_in_use
see state
\ expect: 64 kernel' task part-of: state
see uptime
\ expect: 0 function: uptime uptime_ms any-processor
: see19 1 ; first-only  see see19
\ expect: : see19 1 ; first-only

\ Bytes that are no instruction. MOV with a control register cannot have a place in memory.
code see11 db $0f, $20, $00, $c3 end-code  see see11
\ expect:   db 15                           ; 0f
\ expect:   and [rax], al                   ; 2000
\ expect:   ret                             ; c3
code see12 db $0f, $22, $00, $c3 end-code  see see12
\ expect:   db 15                           ; 0f
\ expect:   and al, [rax]                   ; 2200
code see18 db $0f, $20, $0d, $00, $c3 end-code  see see18
\ expect:   db 15                           ; 0f

\ Words that cannot be shown
see evaluate
\ expect: c-word: evaluate w_evaluate
see :
\ expect: \ : is written in C. See src/kernel.
see j
\ expect:   mov rax, [r12+16]               ; 498b442410
see not-a-word
\ expect: error: not-a-word is not defined

\ SEE runs in a process, which shows what the word is in the kernel. That includes services, and words that the user has
\ defined with the name of one that SEE itself uses.
: type ." mine" drop drop ;
see type
\ expect: : type ." mine" drop drop ;
see shutdown
\ expect: : shutdown may-stop? if turn-off then ;
hex see bl decimal
\ expect: 32 constant bl
