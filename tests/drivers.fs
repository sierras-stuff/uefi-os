\ The drivers of the keyboard, the mouse and the serial port, and words that run in interrupts.
\ For keyboard and mouse, the first tests act as the device: they pass on the bytes that it would send.
include libraries/input/main.fs
include drivers/ps2/ps2.fs
include drivers/usb/input.fs
include drivers/serial/serial.fs
default-words
ui-words internals system-words internals driver-words internals input-words internals ps2-words internals serial-words internals
driver ps2 constant ps2-driver  driver serial constant serial-driver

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
\ The driver in its process has found out that there is a wheel. So that the words of the tests are the same as its own,
\ it uses those of the kernel for this.
ps2-driver server-main @ constant right-main
: restart-driver ( xt -- ) ps2-driver server-main !  ps2-driver stop-server  ps2-driver watch-server ;
' run-ps2 restart-driver
: of-driver ( xt -- n ) >body ps2-driver server-process @ get-value ;
T{ 1000 ms ' packet-size of-driver packet-size -> 4 3 }T
right-main restart-driver  500 ms
4 to packet-size  mouse-wheel drop
T{ 100 100 0 mouse!  $09 5 3 1 message  mouse mouse-wheel mouse-wheel -> 105 97 1 1 0 }T
T{ 100 100 0 mouse!  $38 -6 -5 -1 message  mouse mouse-wheel -> 94 105 0 -1 }T
\ The pointer stays on the screen. If a movement is too large for a byte, only the buttons count.
T{ 5 5 0 mouse!  $18 -9 9 0 message  mouse -> 0 0 0 }T
T{ screen-width 2 - screen-height 2 - 0 mouse!  $28 9 -9 0 message  mouse -> screen-width 1- screen-height 1- 0 }T
T{ 100 100 0 mouse!  $4a 5 3 0 message  mouse -> 100 100 2 }T
\ A byte that cannot be the first is skipped.
T{ 100 100 0 mouse!  0 receive-mouse  $08 5 3 0 message  mouse -> 105 97 0 }T

\ The whole way: the controller can be told to act as if a device had sent a byte. That causes an
\ interrupt, and the driver in user mode does the rest.
: tell-ps2 ( byte command -- )
  begin $64 port-c@ 3 and while repeat $64 port-c!  begin $64 port-c@ 2 and while repeat $60 port-c!  5 ms ;
: from-key ( code -- ) $d2 tell-ps2 ;
: from-mouse-now ( byte -- ) $d3 tell-ps2 ;
: press-key ( code -- ) dup from-key 128 + from-key ;
create pad-text 100 allot
\ The next lines of this file would be keys as well, so run-tests.py waits after each line that reads some.
: read cr ." read" cr ;
: typed-text ( -- text length ) 0 begin 50 ms key? while key over pad-text + c! 1+ repeat pad-text swap ;
: type-abc $1e press-key $2a from-key $30 press-key $aa from-key $2e press-key ;
T{ type-abc typed-text s" aBc" text= -> true }T read
\ until: read
: move-now $08 from-mouse-now 7 from-mouse-now 0 from-mouse-now 1 from-mouse-now ;
T{ 100 100 0 mouse! mouse-wheel drop move-now 50 ms mouse mouse-wheel -> 107 100 0 1 }T

\ While nothing else can run, what is typed waits in the controller.
: busy alone $1e from-key 200 ms typed? ;
T{ busy $9e from-key typed-text s" a" text= -> false true }T read
\ until: read
\ A process that may read keys and waits for one with IN-PROCESS gets it, although no task can run.
: next-key ( -- char ) key ;
: ask-key ( -- char )
  process dup to key-reader  0 1 ['] next-key key-reader in-process
  0 to key-reader  swap end-process ;
T{ $1e press-key ask-key -> 97 }T read
\ until: read

\ Ctrl-C from the keyboard stops Forth, and machine code in a process that SCHEDULE runs. The c is
\ not typed.
code endless-code .again: jmp .again end-code
: press-stop $1d from-key $2e from-key ;
: release-stop $ae from-key $9d from-key ;
: stuck cr ." stuck" cr press-stop begin again ;
stuck
\ until: stuck
\ until: stopped
release-stop
: press-later 100 ms press-stop ;
process constant stuck-process
: stuck-there ['] press-later start-task drop  0 0 ['] endless-code stuck-process start-in-process  stuck-process wait-for-process ;
cr .( stuck there) cr stuck-there
\ until: stuck there
\ until: stopped
stuck-process end-process
release-stop
T{ typed-text nip -> 0 }T read
\ until: read
\ Without Ctrl, or as part of the code of another key, it is none.
T{ $1d from-key $e0 from-key $2e press-key $9d from-key $2e press-key typed-text s" c" text= -> true }T read
\ until: read
\ As a character, it goes to the driver. If nobody reads it, the next one stops the command.
: copies true takes-ctrl-c ! press-stop release-stop 20 ms key 0 takes-ctrl-c ! ;
T{ copies -> 3 }T read
\ until: read
: does-not-copy true takes-ctrl-c ! cr ." ignores" cr press-stop release-stop 600 ms press-stop release-stop 1000 ms ." went on" ;
does-not-copy
\ until: ignores
\ until: stopped
0 takes-ctrl-c ! release-stop

\ A driver that fails is started again after a second.
: fails-now 44 throw ;
T{ ' fails-now restart-driver 50 ms ps2-driver server-process @ alive? -> false }T
right-main ps2-driver server-main !
T{ 1500 ms type-abc typed-text s" aBc" text= -> true }T read
\ until: read
: hangs-later wait-interrupt drop begin again ;
\ One that hangs takes no keys. The next one begins with the devices as they are.
' hangs-later restart-driver  50 ms  $1e from-key
T{ 50 ms key? -> false }T read
\ until: read
T{ right-main restart-driver 1000 ms type-abc typed-text s" aBc" text= -> true }T read
\ until: read
\ Nobody else can type.
: types-key [char] x type-key ;
: in-new ( xt -- ) 0 0 rot process >r r@ ['] in-process catch r> end-process throw ;
' types-key in-new
\ expect: error: this process is not a server
\ USB keyboards and mice. FROM-USB uses a report of a keyboard, as their driver does. Its bytes are in hexadecimal:
\ those for Shift and Ctrl, an unused one, and the numbers of the keys that are held, where 04 is a.
create usb-bytes 8 allot
create held-by-one 8 allot  held-by-one 8 erase
create held-by-two 8 allot  held-by-two 8 erase
held-by-one value test-keyboard
: from-usb ( text length -- ) usb-bytes 8 erase
  8 0 do dup 0> if next-code usb-bytes i + c! 3 /string then loop  2drop  usb-bytes test-keyboard use-keys ;
: none-held s" 00" from-usb ;
\ a, then b with Shift while a is still held, then only c
: usb-abc s" 00 00 04" from-usb s" 02 00 04 05" from-usb s" 00 00 06" from-usb none-held ;
T{ usb-abc typed-text s" aBc" text= -> true }T read
\ until: read
\ A report with too many keys has only ones, and changes nothing.
: too-many s" 00 00 04" from-usb s" 00 00 01 01 01 01 01 01" from-usb s" 00 00 04 05" from-usb none-held ;
T{ too-many typed-text s" ab" text= -> true }T read
\ until: read
\ What one keyboard holds does not change when another sends a report.
: two-keyboards
  s" 00 00 04" from-usb  held-by-two to test-keyboard s" 00 00 05" from-usb none-held
  held-by-one to test-keyboard s" 00 00 04 06" from-usb none-held ;
T{ two-keyboards typed-text s" abc" text= -> true }T read
\ until: read
\ Keys such as the arrows have two codes. The driver repeats a key after half a second, until it is released.
: hold ( ms -- ) uptime + begin repeat-key 1 ms dup uptime < until drop ;
: hold-left s" 00 00 50" from-usb 700 hold none-held 100 hold ;
T{ hold-left typed-text over c@ 2 = swap 4 12 within rot drop 100 ms key? -> true true false }T read
\ until: read
\ Ctrl-C does not repeat, as it would stop the next commands, too.
: hold-stop s" 01 00 06" from-usb 700 hold none-held ;
T{ hold-stop typed-text swap c@ -> 1 3 }T read
\ until: read
\ The keys of a keyboard that is removed are released.
T{ s" 00 00 04" from-usb repeated-key held-by-one release-all repeated-key typed-text s" a" text= -> 4 0 true }T read
\ until: read
\ The mouse. Its wheel counts in the other direction, and some have none.
: from-usb-mouse ( buttons right down wheel length -- )
  >r usb-bytes 3 + c! usb-bytes 2 + c! usb-bytes 1+ c! usb-bytes c!  usb-bytes r> use-movement ;
T{ 100 100 0 mouse! mouse-wheel drop 1 5 -3 -1 4 from-usb-mouse mouse mouse-wheel -> 105 97 1 1 }T
T{ 100 100 0 mouse! 0 -5 3 9 3 from-usb-mouse mouse mouse-wheel -> 95 103 0 0 }T
old-mouse mouse-state !

\ The serial port. Its driver in user mode is at work, and the kernel only fetches.
T{ serial-driver server-process @ alive?  serial-irq irq-state irq-collector @ ' collect-serial = -> true true }T
\ Enter, Backspace, and what is not ASCII
T{ 13 from-terminal 127 from-terminal 65 from-terminal 3 from-terminal 200 from-terminal -> 10 8 65 3 0 }T
: takes-text received-text 2drop ;
' takes-text in-new
\ expect: error: this process is not a server
: types-text s" x" 0 type-serial ;
' types-text in-new
\ expect: error: this process is not a server

\ While nothing reads what is typed, 256 characters fit in the queue. The others wait in that of the kernel and
\ in the serial port.
create long-text 700 allot
: read-late cr ." busy" cr 500 ms long-text 700 accept ;
: in-order? ( length -- flag ) true swap 0 ?do long-text i + c@ i 10 mod [char] 0 + = and loop ;
read-late constant long-length
\ until: busy
01234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789
T{ long-length dup in-order? -> 380 true }T

\ Without the driver, the kernel does the same. This is also how these lines arrive.
serial-driver stop-server
T{ serial-driver server-process @ alive?  1 2 + -> false 3 }T
read-late constant kernel-length
\ until: busy
01234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789
T{ kernel-length dup in-order? -> 380 true }T
\ Ctrl-C from the serial port stops machine code in both cases, as the kernel looks for it.
cr .( waiting) cr endless-code
\ until: waiting
\ press: ctrl-c
\ until: stopped
serial-driver watch-server
T{ 50 ms serial-driver server-process @ alive? -> true }T
cr .( waiting again) cr endless-code
\ until: waiting again
\ press: ctrl-c
\ until: stopped

\ If the driver fails, the kernel takes over until the next one starts.
serial-driver server-main @ constant right-serial
: restart-serial ( xt -- ) serial-driver server-main !  serial-driver stop-server  serial-driver watch-server ;
T{ ' fails-now restart-serial 50 ms serial-driver server-process @ alive? -> false }T
T{ right-serial serial-driver server-main !  serial-driver server-process @ alive? -> false }T
T{ 1500 ms serial-driver server-process @ alive? -> true }T
\ If it hangs, the next driver gets what has arrived.
: hang-serial ['] hangs-later restart-serial  50 ms  cr ." hanging" cr  500 ms  right-serial restart-serial ;
hang-serial
\ until: hanging
T{ 3 4 + -> 7 }T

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
T{ processor-count start-processors processor-count = -> true }T

\ One that does not exist is reported, and the system goes on.
: start-missing
  200 add-processor  processor-total 1-  prepare-processors 4096 / start-request or  start-processor  finish-processors ;
T{ processor-count start-missing processor-count = -> true }T
T{ processor-total 1- running? -> false }T
processors
-1 +to processor-total
\ The same number is listed only once, and request 255 would reach every processor.
T{ processor-total this-cpu add-processor processor-total = 255 $4500 send-request -> true false }T
default-words
forget ps2-words
forget serial-words
forget input-words
