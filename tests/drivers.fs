\ The drivers of the keyboard, the mouse and the serial port, and words that run in interrupts.
\ For keyboard and mouse, these tests act as the device: they pass on the bytes that it would send.
system-words internals driver-words internals

\ KEYED takes the codes of keys in hexadecimal, and gives the characters that they type. The
\ first line has a and b, pressed and released.
create decoded 64 allot
: next-code ( text length -- text length code ) 2dup 2 min hex text>n decimal drop ;
: keyed ( text length -- text length )
  0 decoded c!  begin dup 0> while next-code decode-key ?dup if decoded append-char then 3 /string repeat 2drop decoded count ;
T{ s" 1e 9e 30 b0" keyed s" ab" text= -> true }T
\ Either Shift, also when it is held for several keys, and Caps Lock, which only changes letters
T{ s" 2a 1e 9e 02 82 aa 1e 36 1e b6 1e" keyed s" A!aAa" text= -> true }T
T{ s" 3a ba 1e 02 2a 1e 02 aa 3a ba 1e" keyed s" A1a!a" text= -> true }T
\ Ctrl changes only letters, too.
: as-numbers ( text length -- characters ) bounds ?do i c@ loop ;
T{ s" 1d 1e 02 9d 1e" keyed as-numbers -> 1 49 97 }T
\ $e0 makes some keys of the keypad move the cursor. Shift adds 128 to these, but does nothing for / and Enter.
T{ s" 4b cb e0 4b e0 cb 2a e0 4b e0 cb e0 35 e0 1c aa e0 49" keyed as-numbers -> 52 2 130 47 10 20 }T
\ Keys without a character
T{ s" 00 01 3b 58 7f e0 5b e0 52 54 46" keyed as-numbers -> 27 }T

\ The mouse. Its messages have four bytes, because that of QEMU has a wheel. The second byte is added
\ to x, and the third is taken from y. The first has the signs, and the buttons in the lowest bits.
mouse-state @ constant old-mouse
: message { flags dx dy turned -- }
  flags receive-mouse dx 255 and receive-mouse dy 255 and receive-mouse turned 255 and receive-mouse ;
T{ packet-size mouse-wheel drop -> 4 }T
T{ 100 100 0 mouse!  $09 5 3 1 message  mouse mouse-wheel mouse-wheel -> 105 97 1 1 0 }T
T{ 100 100 0 mouse!  $38 -6 -5 -1 message  mouse mouse-wheel -> 94 105 0 -1 }T
\ The pointer stays on the screen. If a movement is too large for a byte, only the buttons count.
T{ 5 5 0 mouse!  $18 -9 9 0 message  mouse -> 0 0 0 }T
T{ screen-width 2 - screen-height 2 - 0 mouse!  $28 9 -9 0 message  mouse -> screen-width 1- screen-height 1- 0 }T
T{ 100 100 0 mouse!  $4a 5 3 0 message  mouse -> 100 100 2 }T
\ A byte that cannot be the first is skipped.
T{ 100 100 0 mouse!  0 receive-mouse  $08 5 3 0 message  mouse -> 105 97 0 }T
old-mouse mouse-state !

\ While nothing reads what is typed, 256 characters fit in the queue. The serial port holds the others back.
create long-text 400 allot
: read-late cr ." busy" cr 500 ms long-text 400 accept ;
: in-order? ( length -- flag ) true swap 0 ?do long-text i + c@ i 10 mod [char] 0 + = and loop ;
read-late constant long-length
\ until: busy
01234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789
T{ long-length dup in-order? -> 380 true }T

\ A word can run in interrupts, here those of the clock that keeps the time while the computer is off.
\ It interrupts anything, such as machine code that uses all registers, or a word that is ALONE.
: clock@ ( register -- n ) $70 port-c! $71 port-c@ ;
: clock! ( n register -- ) $70 port-c! $71 port-c! ;
variable clock-ticks  0 clock-ticks !
: clock-tick $0c clock@ drop  1 clock-ticks +! ;
' clock-tick 8 connect-irq
: clock-on $0b clock@ $40 or $0b clock!  $0c clock@ drop ;  \ 1024 times per second
: clock-off undisturbed $0b clock@ $40 invert and $0b clock! ;
code use-registers ( n -- n+1 )
  push rbp
  xor ebp, ebp
  mov rbx, -1
  mov r12, rbx
  mov r15, rbx
  mov ecx, 20000
.next:
  dec ecx
  jnz .next
  pop rbp
  inc qword [rbp]
  ret
end-code
: work alone 0 uptime 300 + begin swap use-registers swap dup uptime < until drop ;
T{ clock-on work clock-off 0>  clock-ticks @ 50 > -> true true }T
T{ clock-ticks @ 20 ms clock-ticks @ = -> true }T

\ All processors that the firmware lists as enabled have started. Number 0 runs this.
: enabled? ( entry -- flag )
  dup entry-type c@ case 0 of 4 + l@ 1 and endof 9 of 8 + l@ 1 and endof nip 0 swap endcase 0<> ;
: enabled-count 0 entries ?do i enabled? if 1+ then i +entry +loop ;
T{ processor-count enabled-count = -> true }T
processors
\ expect: 0: runs Forth (APIC 0)

\ They can be started again, as after a request to reset them.
: restart-others processor-count  listed 1 ?do 0 i processor processor-memory ! loop start-processors processor-count = ;
T{ restart-others -> true }T

\ One that does not exist is reported, and the system goes on.
: start-missing
  200 add-processor  listed 1-  prepare-processors 4096 / start-request or  start-processor  finish-processors ;
T{ processor-count start-missing processor-count = -> true }T
T{ listed 1- running? -> false }T
processors
-1 +to listed
\ The same number is listed only once, and request 255 would reach every processor.
T{ listed this-cpu add-processor listed = 255 $4500 send-request -> true false }T
default-words
