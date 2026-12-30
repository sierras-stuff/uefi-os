\ Typed into the prompt by "make test". Each T{ code -> results }T compares the
\ stack that the code leaves with the results.
variable failures  variable tests  variable start  variable got  create saved 256 allot
: T{ depth start ! 1 tests +! ;
: -> depth start @ - got ! got @ 0 ?do saved i cells + ! loop ;
: failed 1 failures +! cr ." wrong result in test " tests @ . ;
: }T depth start @ - got @ <> if failed else true got @ 0 ?do swap saved i cells + @ = and loop 0= if failed then then begin depth start @ > while drop repeat ;

\ The second test, after a restart, loads these words from the disk.
save tester
new

\ Stack and arithmetic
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
T{ 7 -3 + 7 -3 - 7 -3 * -> 4 10 -21 }T
T{ -7 2 / -7 2 mod 17 5 /mod -> -3 -1 2 3 }T
T{ 4000000000000000000 6 8 */ -> 3000000000000000000 }T
T{ 7 10 4 */mod -> 2 17 }T
T{ -5 abs 3 9 min 3 9 max -> 5 3 9 }T
T{ 1 63 lshift 1 64 lshift -1 63 rshift -8 2/ -> $-8000000000000000 0 1 -4 }T
T{ 12 10 and 12 10 or 12 10 xor 0 invert -> 8 14 6 -1 }T
T{ 1 2 < 2 1 < 1 2 > -1 1 u< 3 3 = 3 3 <> -> true false false false true false }T
T{ 5 1 10 within 10 1 10 within 1 1 10 within -> true false true }T
T{ $ff %101 #12 $-1 'A' -> 255 5 12 -1 65 }T
T{ hex ff decimal -> 255 }T

\ Control structures
: sign dup 0< if drop -1 else 0> if 1 else 0 then then ;
T{ -5 sign 0 sign 9 sign -> -1 0 1 }T
: sum 0 swap 1+ 0 ?do i + loop ;
T{ 10 sum 0 sum -> 55 0 }T
: none 0 0 ?do i loop ;
T{ none -> }T
: down 0 10 do i -5 +loop ;
T{ down -> 10 5 0 }T
: up 10 0 do i 4 +loop ;
T{ up -> 0 4 8 }T
: nested 2 0 do 2 0 do j 10 * i + loop loop ;
T{ nested -> 0 1 10 11 }T
: find-7 100 0 do i 7 = if i leave then i 50 = if 99 leave then loop ;
T{ find-7 -> 7 }T
: early 10 0 do i 3 = if i unloop exit then loop 99 ;
T{ early -> 3 }T
: gcd begin ?dup while tuck mod repeat ;
T{ 48 36 gcd -> 12 }T
: count-up 0 begin 1+ dup 5 = until ;
T{ count-up -> 5 }T
: name case 1 of 10 endof 2 of 20 endof 30 swap endcase ;
T{ 1 name 2 name 3 name -> 10 20 30 }T
: factorial dup 1 > if dup 1- recurse * then ;
T{ 20 factorial -> 2432902008176640000 }T

\ Defining words, compiling, memory and strings
: array create cells allot does> swap cells + ;
5 array squares
: fill-squares 5 0 do i dup * i squares ! loop ;
fill-squares
T{ 4 squares @ 2 squares @ -> 16 4 }T
5 value v
: set-v to v ;
T{ v 6 to v v 7 set-v v 1 +to v v -> 5 6 7 8 }T
: unless postpone 0= postpone if ; immediate
: test-unless unless 1 else 2 then ;
T{ 0 test-unless 1 test-unless -> 1 2 }T
: star [char] * ; : seven [ 3 4 + ] literal ; : tick-dup ['] dup ;
T{ star seven 9 tick-dup execute 9 ' dup execute -> 42 7 9 9 9 9 }T
: greeting s" hello" ;
T{ greeting nip greeting drop c@ -> 5 104 }T
T{ s" 2 3 +" evaluate -> 5 }T
create bytes 1 c, 2 c, 3 c, align
T{ bytes 1+ c@ bytes w@ -> 2 $201 }T
create area 16 allot
T{ area 16 $ab fill area l@ area 8 + @ -> $abababab $-5454545454545455 }T
T{ bytes area 3 move area 2 + c@ -> 3 }T
T{ 3 area ! 4 area +! area @ -> 7 }T
: multi ( a comment )
  1 2 \ another comment
  + ;
T{ multi -> 3 }T
T{ 1 2 depth -> 1 2 start @ 2 + }T

\ Errors
: thrower 5 throw ;
: deep ['] thrower catch 1+ throw ;
T{ ' thrower catch ' deep catch 7 0 throw -> 5 6 7 }T
T{ 1 2 ' + catch -> 3 0 }T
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
5 throw
\ expect: error: nothing caught 5

\ The system
T{ uptime 100 ms uptime swap - 100 120 within -> true }T
T{ pages-free 3 pages dup 0= swap 3 free-pages swap pages-free = -> false true }T
T{ $ff0000 5 6 pixel screen 6 screen-stride * 5 + 4 * + l@ -> $ff0000 }T
T{ $ff0000 900 700 pixel page screen 700 screen-stride * 900 + 4 * + l@ $ff0000 = -> false }T
T{ 1 -1 0 pixel 1 0 screen-height pixel -> }T

\ Words in assembly
code asm-square ( n -- n*n ) dpop rax  imul rax, rax  dpush rax  ret end-code
T{ 12 asm-square -> 144 }T
\ Over several lines, with labels in both directions and comments.
code asm-gcd ( a b -- gcd )
  dpop rcx              ; a comment
  dpop rax              \ another
.next:
  test rcx, rcx
  jz .done              ; forward
  xor edx, edx
  div rcx
  mov rax, rcx
  mov rcx, rdx
  jmp .next
.done: dpush rax
  ret
end-code
T{ 48 36 asm-gcd 17 5 asm-gcd -> 12 1 }T
: use-gcd 1000 0 do 48 36 asm-gcd drop loop 270 192 asm-gcd ;
T{ use-gcd -> 6 }T
\ Variables, constants, other code, data in the code, and names with a dash.
variable asm-count  5 constant five-5  8 value cell-8
code asm-bump add qword [asm-count], five-5-1  inc qword [asm-count] ret end-code
T{ 10 asm-count ! asm-bump asm-bump asm-count @ -> 20 }T
code asm-twice call asm-bump  mov rax, asm-count  add qword [rax], cell-8 * 10  jmp asm-bump end-code
T{ asm-count @ asm-twice asm-count @ swap - -> 90 }T
\ A value is read when the code is assembled, not when it runs.
T{ 9 to cell-8 asm-twice asm-count @ -> 200 }T
code asm-prime ( n -- prime ) mov rax, [rbp]  lea rdx, [.primes]  movzx eax, byte [rdx+rax]
  mov [rbp], rax  ret
.primes: db 2, 3, 5, 7
  dw $1234
end-code
T{ 0 asm-prime 3 asm-prime 4 asm-prime -> 2 7 $34 }T
code asm-table mov eax, [.data + 4]  dpush rax ret .data: dd 1, 0xabc end-code
T{ asm-table -> $abc }T
\ The built-in words are written the same way, so that code can call them.
code asm-calls ( a b -- b*b+a ) call dup call *  call +  call dup  call . ret end-code
T{ 2 5 asm-calls -> 27 }T
T{ ' dup code-of 0> swap 0> -> true true }T
\ Every register except the stack pointers may be changed.
code asm-trash mov rbx, -1 mov r12, rbx mov rcx, rbx mov r13, rbx mov r14, rbx mov r15, rbx mov rdi, rbx std ret end-code
T{ 1 asm-trash 2 -> 1 2 }T
: asm-in-loop 3 0 do i asm-trash loop ;
T{ asm-in-loop -> 0 1 2 }T
T{ s" code asm-seven mov eax, 7 dpush rax ret end-code asm-seven" evaluate -> 7 }T
T{ ' asm-square code-of nip ' asm-square code-of drop c@ -> 21 $48 }T
\ Names of instructions mean the same as before in Forth.
T{ 12 10 and 0 or -> 8 }T
T{ 1 2 asm-square + -> 5 }T
\ Mistakes in the text. None of them leaves a definition open.
code asm-bad mov rax, ebx
\ expect: error: the operands have different sizes
code asm-bad mov ax, bl
\ expect: error: the operands have different sizes
code asm-bad inc [rax]
\ expect: error: say byte, word, dword or qword to give the size
code asm-bad jmp .nowhere end-code
\ expect: error: .nowhere is not defined
code asm-bad .a: .a:
\ expect: error: .a is already defined
code asm-bad frob rax
\ expect: error: frob is not an instruction
code asm-bad again: ret
\ expect: error: again: is not a label; labels start with a dot
code asm-bad mov rax, space
\ expect: error: space cannot be used as an operand
code asm-bad mov rax,
\ expect: error: an operand is missing
code asm-bad add al, 256
\ expect: error: the number is too big
code asm-bad mov rax, [rbx + rcx*3]
\ expect: error: a register can only be multiplied by 1, 2, 4 or 8
code asm-bad mov rax, .x
\ expect: error: get the address of a label with lea, as in lea rax, [.name]
code asm-bad mov [rax], [rbx]
\ expect: error: say byte, word, dword or qword to give the size
code asm-bad mov qword [rax], [rbx]
\ expect: error: this instruction does not take these operands
code asm-bad ret rax
\ expect: error: rax is not an instruction
asm-bad
\ expect: error: asm-bad is not defined
\ Words in Forth too, with CALL, JMP and conditional jumps.
: cube dup dup * * ;
: cell-array create cells allot does> swap cells + ;
5 cell-array asm-cells
code asm-cube mov rbx, 7 mov r12, rbx std push rbx call cube pop rcx sub rcx, rbx add [rbp], rcx jmp cube end-code
T{ 2 asm-cube -> 512 }T
code asm-if ( n flag -- ) dpop rax test rax, rax jnz cube call cube call negate ret end-code
T{ 3 1 asm-if 3 0 asm-if -> 27 -27 }T
: asm-use 3 0 do i asm-cube loop ;
T{ asm-use -> 0 1 512 }T
\ In both directions, several levels deep, with loops and the return stack in use.
code asm-down ( n -- ) call execute ret end-code
variable deeper
: level ( n -- sum ) dup if dup 1- deeper @ asm-down 1 0 do + loop then ;
' level deeper !
T{ 100 level -> 5050 }T
\ Words made with DOES>, words in C, and errors that pass through the code.
code asm-does mov eax, 3 dpush rax call asm-cells mov rcx, rbp dpop rax mov qword [rax], 77 ret end-code
T{ asm-does 3 asm-cells @ -> 77 }T
code asm-evaluate call evaluate ret end-code
T{ s" 1 2 +" asm-evaluate s" asm-cube" asm-evaluate -> 19683 }T
code asm-throw push 1 push 2 push 3 call thrower ret end-code
T{ 1 ' asm-throw catch 2 -> 1 5 2 }T
: asm-catches ['] asm-throw catch 10 + ;
code asm-around call asm-catches call asm-catches ret end-code
: asm-loop 2 0 do asm-around i loop ;
T{ asm-loop -> 15 15 0 15 15 1 }T
code asm-no-return call cube end-code
T{ 2 ' asm-no-return catch nip -> -1 }T
\ expect: error: invalid opcode
\ Wrong code must not damage the words that exist.
: finish-at-zero 0 5 finish-code ;
' finish-at-zero start-code asm-bad
\ expect: error: cannot access address $0
T{ 5 asm-square -> 25 }T
: finish-negative here -1 finish-code ;
' finish-negative start-code asm-bad
\ expect: error: there is no room for more machine code
T{ 6 asm-square -> 36 }T
here -5 add-to-program
\ expect: error: the program is too long to be saved
code asm-bad call cube+1
\ expect: error: nothing can be added to a word
code asm-bad call if
\ expect: error: if cannot be used as an operand
code asm-bad jmp [cube]
\ expect: error: cube cannot be used as an operand
code asm-bad call exit
\ expect: error: exit cannot be used as an operand
' space code-of
\ expect: error: that word is not written in assembly
\ Mistakes while it runs
code asm-null xor eax, eax mov rax, [rax] ret end-code
T{ ' asm-null catch -> -1 }T
\ expect: error: cannot access address $0
asm-square
\ expect: error: stack underflow
code asm-divide xor ecx, ecx div rcx ret end-code asm-divide
\ expect: error: divide error
code asm-endless nop end-code asm-endless
\ expect: error: invalid opcode
code asm-deep call .again .again: call .again end-code asm-deep
\ expect: error: kernel stack overflow
code asm-modify lea rax, [.x] mov byte [rax], 0 .x: ret end-code
T{ ' asm-modify catch -> -1 }T
\ expect some error: it contains the address
T{ 7 asm-square -> 49 }T
\ Interrupts must not need room on the kernel stack. This waits for some with
\ the stack pointer close to the end of it.
code asm-edge ( room -- ) dpop rdx  mov rbx, rsp  mov rax, rbx  and rax, -4096
  lea rsp, [rax + rdx - 0xf000]
  mov ecx, 100000000
.wait: dec ecx  jnz .wait
  mov rsp, rbx  ret end-code
T{ 16 asm-edge 192 asm-edge 5 -> 5 }T

\ Graphics. "at" reads a pixel of the screen.
: at screen-stride * + 4 * screen + l@ ;
T{ 0 0 10 1 1 box  $ff0000 1 63 lshift 10 -1 5 box  0 10 at -> 0 }T
T{ -1234 n>text swap c@ -> 5 45 }T
T{ $123456 -10 -10 20 20 box 9 9 at 10 9 at $123456 = -> $123456 false }T
T{ $123456 100 500 110 505 line 100 500 at 110 505 at 104 502 at -> $123456 $123456 $123456 }T
T{ $123456 100 520 100 520 line 100 520 at 101 520 at $123456 = -> $123456 false }T
T{ $abcdef 300 500 20 10 frame 300 500 at 319 509 at 310 505 at $abcdef = -> $abcdef $abcdef false }T
true canvas
T{ $654321 900 700 pixel 900 700 at $654321 = show 900 700 at -> false $654321 }T
\ The inner words of the desktop are in lists of their own. LOOK-INSIDE goes there
\ without becoming a part of the program.
file-words ui-words gui-words editor-words
current-wordlist forth constant inner-words
: look-inside definition-changes @ inner-words enter-wordlist definition-changes ! ;
look-inside
\ Pretend that the mouse was pressed at one place and is now at another.
: mouse! to mouse-y to mouse-x to press-y to press-x ;
: click mouse! true to mouse-released s" b" 100 100 50 30 button false to mouse-released ;
T{ 110 110 120 120 click 10 10 120 120 click 110 110 10 10 click -> true false false }T
variable setting
: toggle 105 105 105 105 mouse! true to mouse-released s" c" setting 100 100 checkbox false to mouse-released setting @ ;
T{ toggle toggle -> true false }T
: slide 110 110 rot 110 mouse! true to mouse-down setting 100 100 100 101 slider false to mouse-down setting @ ;
T{ 150 slide 0 slide 999 slide -> 50 0 100 }T
: scroll 110 110 rot 110 swap mouse! true to mouse-down setting 100 20 100 100 200 scrollbar false to mouse-down setting @ ;
T{ 200 scroll 0 scroll 999 scroll -> 40 0 80 }T
100 100 200 100 window: w
: press-title 150 110 150 110 mouse! true to mouse-down true to mouse-pressed w drag-window false to mouse-pressed ;
: drag-to to mouse-y to mouse-x w drag-window false to mouse-down w drag-window ;
T{ press-title 170 140 drag-to w @ w cell+ @ -> 120 130 }T
T{ 500 500 drag-to w @ -> 120 }T
10 field: f
: type-key f to field edit-field ;
T{ char a type-key char b type-key char c type-key char d type-key f field-text nip -> 4 }T
T{ key-left type-key key-backspace type-key char X type-key f field-text swap l@ -> 4 $64586261 }T
T{ key-home type-key key-delete type-key key-end type-key f field-text nip field-cursor @ -> 3 3 }T
T{ s" 0123456789abc" f set-field f field-text nip key-home type-key char ! type-key f field-text nip -> 10 10 }T
T{ key-clear type-key f field-text nip -> 0 }T
\ Only the window on top reacts to the mouse.
T{ 110 110 110 110 w to top-window click 0 to top-window -> false }T
false canvas page

\ The interpreter window. What follows is typed into its text field.
variable frames
new
gui
\ In the window now.
look-inside
6 7 * .
\ expect: 6 7 * . 42  ok
: twice
  2 * ;
\ expect:   2 * ;  ok
21 twice
.
\ expect: . 42  ok
drop
\ expect: error: stack underflow
0 @
\ expect: error: cannot access address $0
: counter 1 frames +! ;  ' counter open-window
100 ms
: faulty 1 0 / ;  ' faulty open-window
\ expect: error: divide error
\ expect: That window has been closed.
100 ms
T{ app-count frames @ 0> ' faulty opened? -> 2 true false }T
\ A window goes on when its wordlist is forgotten.
forth wordlist drawings
variable drawn
: drawing 1 drawn +! ;  ' drawing open-window
look-inside
drawings drawn forth forget drawings look-inside
0 over !
100 ms
T{ dup @ 0> app-count -> true 3 }T
drop
gui
\ expect: gui The GUI is already running.
\ Commands run in the first task, and the desktop goes on drawing meanwhile.
this-task first-task = ui-task @ desktop-task = . .
\ expect: this-task first-task = ui-task @ desktop-task = . . -1 -1  ok
last-frame 300 ms last-frame <> .
\ expect: last-frame 300 ms last-frame <> . -1  ok
\ A command gets the keys, and what it does not read is the next line.
key emit cr
Q6 8 * .
\ expect: key emit cr Q
\ expect: 6 8 * . 48  ok
\ An error clears the stack.
1 2 nonsense10
\ expect: error: nonsense10 is not defined
5 throw
\ expect: error: nothing caught 5
depth .
\ expect: depth . 0  ok
\ A command can borrow the screen, and the desktop gets it back in any case. These
\ return the key that they may have got, which belongs to the next line.
: return-key ui-key ?dup if pass-key then ;
: brief return-key close-ui ;
' brief run-ui ui-task @ desktop-task = 2 .r
\ expect: ' brief run-ui ui-task @ desktop-task = 2 .r -1 ok
: breaks return-key 6 throw ;
' breaks run-ui
\ expect: error: nothing caught 6
ui-task @ desktop-task = 3 .r
\ expect: ui-task @ desktop-task = 3 .r  -1 ok
\ If its task ends, another one draws the desktop.
desktop-task stop-task
300 ms desktop-alive? .
\ expect: 300 ms desktop-alive? . -1  ok
new
: from-window 77 ;
save window-file
look-inside
T{ program-changed? -> false }T
console
T{ canvas? ui-running depth start @ - -> false false 2 }T

\ Leaving the interface is not leaving the desktop, but CONSOLE is.
gui
close-ui
T{ in-desktop @ canvas? ui-running -> true true true }T
console
T{ in-desktop @ canvas? -> 0 false }T

\ Files
forth
: text$ s" The quick brown fox" ;
T{ text$ s" fox" write-file s" FOX" read-file 2dup text$ text= -rot free-file -> true }T
T{ s" " s" empty" write-file s" empty" read-file dup -rot free-file -> 0 }T
\ A file larger than the buffer of the disk driver, and not a round number.
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
T{ big 200003 s" big" write-file s" big" read-file 2dup big 200003 text= -rot free-file -> true }T
\ Replacing a file, and using the space of deleted ones again. The disk has room
\ for five of these.
: replace 10 0 do i big ! big 200003 s" big" write-file loop ; replace
T{ s" big" read-file over @ -rot free-file -> 9 }T
T{ big 200003 s" big5" write-file big 200003 s" big2" write-file big 200003 s" big3" write-file big 200003 s" big4" write-file s" big4" file-exists? -> true }T
big 200003 s" big6" write-file
\ expect: error: the disk is full
T{ s" big6" file-exists? s" big" file-exists? -> false true }T
delete big2
delete big3
delete big4
delete big5
T{ s" big3" file-exists? -> false }T
view missing
\ expect: error: there is no file of that name
text$ s" " write-file
\ expect: error: a file needs a name of 1 to 47 characters
: many 200 0 do s" x" i n>text write-file loop ; many
\ expect: error: there are too many files
: clean 200 0 do i n>text file-exists? if i n>text delete-file then loop ; clean
0 1 disk-size disk-read
\ expect: error: cannot read from the disk
\ Damage a file behind the back of the file system.
s" oops" s" bad" write-file
look-inside s" oopz" s" bad" existing entry-start l@ disk-write forth
view bad
\ expect: error: the file is damaged
delete bad

\ Saving a program keeps the lines that define something, and only those.
new
save nothing
\ expect: error: there is no program to save
variable apples
5 apples !
: basket ( -- n )
  \ a comment
  apples @ 2 *
  ;
: wrong 1
  nonsense6 ;
\ expect: error: nonsense6 is not defined
2 basket . drop
: now! 7 ;
immediate
code apple-tree ( -- n )
  mov rax, [apples]
  dpush rax
  ret
end-code
T{ apple-tree -> 5 }T
T{ basket -> 10 }T
save fruit
: expected s" variable apples: basket ( -- n )  \ a comment  apples @ 2 *  ;: now! 7 ;immediatecode apple-tree ( -- n )  mov rax, [apples]  dpush rax  retend-code" ;
: without-newlines 0 -rot over + swap ?do i c@ 10 <> if i c@ over big + c! 1+ then loop big swap ;
T{ s" fruit" read-file 2dup without-newlines expected text= -rot free-file -> true }T
new
: other ;
save fruit
\ expect: error: that file exists already; load or delete it first
new
load fruit
: more basket 1+ ;
save
s" 3 constant three" s" startup" write-file
: self s" load self" ; self s" self" write-file

\ A program with a wordlist, for after the restart
new
wordlist basket-words
: melon 6 ;
: melons melon * ;
export melons
end-wordlist
save baskets
new

\ The editor
look-inside
: keys over + swap ?do i c@ ed-key loop ;
s" notes" ed-open
s" : two" keys key-enter ed-key s" 2 ;" keys
T{ ed-lines ed-cursor ed-changed -> 2 9 true }T
key-up ed-key key-home ed-key char X ed-key key-delete ed-key
T{ ed-text ed-length s" X two" text= ed-text 5 s" X two" text= -> false true }T
key-backspace ed-key char : ed-key
\ Moving over a short line keeps the column.
key-end ed-key key-down ed-key
T{ cursor-line cursor-column -> 1 3 }T
key-up ed-key
T{ cursor-line cursor-column -> 0 5 }T
s" other" ed-open
\ expect: error: the editor has unsaved changes; save or discard them
ed-store
T{ ed-changed s" notes" read-file 2dup + 1- c@ -rot free-file -> false 10 }T
T{ ed-evaluate two -> 2 }T
\ Neither the editor nor SAVE may overwrite what the other wrote.
new
load notes
look-inside
key-end ed-key char ! ed-key ed-store
: three 3 ;
save
\ expect: error: that file was changed elsewhere; use another name
save notes2
char ! ed-key
s" from elsewhere" s" notes" write-file
ed-store
\ expect: error: the file was changed elsewhere; try edit-as
discard
T{ ed-text ed-length s" from elsewhere" text= ed-changed -> true false }T
\ An error moves the cursor to its place in the text.
key-end ed-key key-enter ed-key s" 1 drop missing 2" keys
ed-evaluate
\ expect: error: from is not defined
show-error
T{ cursor-line cursor-column -> 0 4 }T
\ Stopping is possible only the second time if something is not saved.
: unsaved ;
shutdown
\ expect: Not saved yet:
\ expect:   what you defined at the prompt (use save, or new to drop it)
\ expect:   the text in the editor, notes
discard
new
look-inside
T{ program-changed? ed-changed may-stop? -> false false true }T

\ SEE: the text it shows has to define the same word again.
forth asm-words see-words
create see-copy 4000 allot
: again-from-see ( xt -- ) see-word see-text tuck see-copy swap move see-copy swap evaluate ;
: same-text? ( xt -- flag ) \ also after defining it from that text
  dup again-from-see see-word see-text tuck see-copy swap move
  newest see-word see-text rot see-copy swap text= ;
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
\ Every word that is part of the system can be shown.
: see-list @ begin dup while dup see-word see-length 0= abort" nothing" @ repeat drop ;
: see-all 0 begin next-wordlist dup while dup see-list repeat drop ;
T{ see-all -> }T
code see9 ( n -- n ) .a: dec rax
  jnz .a
  mov rcx, [rbp+rax*8-300]
  call see1
  lock add byte [rcx], 5
  ret end-code
T{ ' see9 same-text? -> true }T
see see1
\ expect: : see1 dup 0< if drop -1 else 0> if 1 else 0 then then ;
see see9
\ expect: .1:
\ expect:   dec rax                         ; 48ffc8
\ expect:   jne .1                          ; 75fb
\ expect:   call see1                       ; e807000000
\ expect: end-code
see bl
\ expect: 32 constant bl
5 see6 plus5  see plus5
\ expect:   @ + ;
: see10 case bl of 1 endof 2 swap endcase ;  see see10
\ expect: : see10 case bl of 1 endof 2 swap endcase ;
see catch
\ expect: \ catch is written in C. See src/forth.
see not-a-word
\ expect: error: not-a-word is not defined

\ Wordlists
forth
wordlist one
: secret 1 ;
: shown secret 1+ ;
: shared 10 ;
wordlist two
: deep-secret shown 1+ ;
: shared 20 ;
T{ secret shown deep-secret shared -> 1 2 3 20 }T
public deep-secret
export shared
end-wordlist
T{ secret shared deep-secret -> 1 20 3 }T
export shown
code one-code mov eax, 11 dpush rax ret end-code
export one-code
export nothing-here
\ expect: error: nothing-here is not in this wordlist
forget one
\ expect: error: one is in use; leave it first
end-wordlist
T{ shown deep-secret one-code -> 2 3 11 }T
secret
\ expect: error: secret is not defined
shared
\ expect: error: shared is not defined
end-wordlist
\ expect: error: this is the outermost wordlist
\ After an error, the current list is what it was before the line.
one nonsense7
\ expect: error: nonsense7 is not defined
T{ current-wordlist forth current-wordlist = -> true }T
T{ s" one nonsense8" ' evaluate catch nip nip current-wordlist forth current-wordlist = -> -1 true }T
\ expect: error: nonsense8 is not defined
: in-between one ;
T{ in-between secret forth -> 1 }T
\ Forgetting takes the exported words along and gives back all the memory.
forget one
shown
\ expect: error: shown is not defined
deep-secret
\ expect: error: deep-secret is not defined
forget dup
\ expect: error: dup is not a wordlist
forget forth
\ expect: error: forth is in use; leave it first
: make-lists 40 0 do s" wordlist many code c mov eax, 3 dpush rax ret end-code c drop end-wordlist forget many" evaluate loop ;
T{ pages-free make-lists pages-free = -> true }T
\ Words that are used elsewhere stay, but their names are gone.
pages-free constant pages-before
wordlist kept
: inner 5 ;
: used inner 1+ ;
: unused 1 ;
variable kept-count  7 kept-count !
code kept-code mov eax, 20 dpush rax ret end-code
code kept-add mov rax, [kept-count] add [rbp], rax ret end-code
: adder create , does> @ + ;
create big-data 100000 allot
export used unused kept-count kept-code kept-add adder
end-wordlist
wordlist users
: caller used kept-code + kept-count @ + ;
code asm-caller call kept-code call kept-add ret end-code
code asm-forth call used ret end-code
3 adder add3
' unused constant unused-xt
create odd-place 1 c, ' unused , align
: enters kept ;
end-wordlist
forget kept
\ Overwrite what is free now, to see that nothing needs it.
: overwrite 0 600 0 do 1 pages tuck ! loop begin dup while dup @ over 4096 $ff fill swap 1 free-pages repeat drop ; overwrite
wordlist later : filler 1 ; code fill-code ud2 end-code end-wordlist
used
\ expect: error: used is not defined
kept-code
\ expect: error: kept-code is not defined
users
T{ caller asm-caller asm-forth 1 add3 unused-xt execute -> 33 27 6 4 1 }T
T{ unused-xt word-exists? -> true }T
enters
\ expect: error: this wordlist has been forgotten
see caller
\ expect: : caller used kept-code + kept-count @ + ;
forth
wordlists
\ Most of the memory is free, and the rest is when the users are forgotten.
T{ pages-before pages-free - 520 < -> true }T
forget later
forget users
T{ pages-free pages-before = -> true }T
\ Lists that call each other can go once nothing else calls them.
wordlist circle
variable link  : first link @ execute ;  : second 0 if first then 8 ;  ' second link !
export first
end-wordlist
T{ ' first forget circle execute -> 8 }T
wordlist empty end-wordlist forget empty
T{ pages-free pages-before = -> true }T
\ The link of a removed list to the word before it is not a use.
wordlist before : lone 1 ; export lone
end-wordlist
wordlist after end-wordlist
forget after
forget before
T{ pages-free pages-before = -> true }T
\ A word can forget the list that it is in, and go on.
wordlist busy
: suicide s" forget busy" evaluate 9 ;
: caught ['] suicide catch ;
export suicide caught
end-wordlist
T{ caught -> 9 0 }T
suicide
\ expect: error: suicide is not defined
wordlist busy
: again-busy s" forget busy" evaluate ;
code busy-code call again-busy mov eax, 4 dpush rax ret end-code
export busy-code
end-wordlist
T{ busy-code -> 4 }T
: half [ wordlist inside ] ;
\ expect: error: already in a definition; end it with ;
inside
\ expect: error: inside is not defined

\ Tasks have their own stacks and state. A switch can happen between any two words,
\ so these tests wait for what a task does, and do not count turns.
create turns 20 allot  variable turn#
: turn ( char -- ) alone turns turn# @ + c! 1 turn# +! ;
: turns? ( text length -- flag ) turns turn# @ text= 0 turn# ! ;
: finish ( task -- ) begin dup task-exists? while pause repeat drop ;
: pinger 3 0 do 'a' turn pause loop ;
' pinger start-task ' pinger start-task finish finish  \ This only warms up the page tables.
0 turn# !
\ Free what the tests above have left, so that it does not happen later.
wordlist empty end-wordlist forget empty
pages-free constant pages-without
T{ ' pinger start-task ' pinger start-task 2dup = pages-free pages-without < 2swap finish finish -> false true }T
T{ s" aaaaaa" turns? pages-free pages-without = -> true true }T
variable seen
: own-state depth base @ state @ source nip 16 base ! 1 2 3 pause 2drop drop base @ + + + + seen ! ;
T{ 7 8 ' own-state start-task finish base @ seen @ -> 7 8 10 26 }T
\ CATCH in one task does not end another, nor get its errors.
: thrower 5 throw ;
: slow-thrower pause 6 throw ;
: catcher ['] slow-thrower catch seen ! ;
: catch-both ['] catcher start-task ['] thrower catch swap finish seen @ ;
T{ catch-both -> 5 6 }T
\ An error ends only the task that it happens in. The rest of the line goes on.
: missing-item drop ;
: ending ( xt -- flag ) start-task finish pages-free pages-without = ;
T{ ' missing-item ending -> true }T
\ expect: error: stack underflow
\ expect: the task has ended
: fills-stack begin 1 again ;
T{ ' fills-stack ending -> true }T
\ expect: error: stack overflow
: fills-return recurse 1 ;
T{ ' fills-return ending -> true }T
\ expect: error: return stack overflow
: fills-kernel s" fills-kernel" evaluate ;
T{ ' fills-kernel ending -> true }T
\ expect: error: kernel stack overflow
T{ ' thrower ending -> true }T
\ expect: error: nothing caught 5
\ A task keeps running when the first one makes a mistake.
' pinger start-task constant survivor nonsense9
\ expect: error: nonsense9 is not defined
T{ survivor finish s" aaa" turns? -> true }T
\ Machine code can pause, too.
code pausing call pause call pause ret end-code
: after-code pausing 'c' turn ;
T{ ' after-code start-task finish s" c" turns? -> true }T
\ Stopping tasks
: endless-task begin pause again ;
T{ ' endless-task start-task dup pause stop-task task-exists? pages-free pages-without = -> false true }T
: stops-itself this-task stop-task 'x' turn ;
T{ ' stops-itself ending turn# @ -> true 0 }T
T{ this-task first-task = 0 task-exists? -> true false }T
first-task stop-task
\ expect: error: the first task cannot be stopped
5 stop-task
\ expect: error: there is no such task
\ Tasks switch by themselves, between words and while waiting.
variable beats
: beating begin 1 beats +! again ;
' beating start-task constant beater
: sees-beat beats @ begin beats @ over <> until drop ;
T{ sees-beat -> }T
T{ beats @ 5 ms beats @ = -> false }T
\ ALONE prevents that, until the definition ends in whatever way.
: spend uptime 20 + begin uptime over > until drop ;
: quiet alone beats @ spend beats @ = ;
T{ quiet sees-beat -> true }T
: nested alone beats @ quiet drop spend beats @ = ;
T{ nested sees-beat -> true }T
: quiet-waiting alone beats @ pause 5 ms beats @ = ;
T{ quiet-waiting sees-beat -> true }T
: leaves-early alone true if exit then ;
T{ leaves-early sees-beat -> }T
: fails-alone alone 7 throw ;
T{ ' fails-alone catch sees-beat -> 7 }T
fails-alone
\ expect: error: nothing caught 7
T{ sees-beat -> }T
see fails-alone
\ expect: : fails-alone alone 7 throw ;
\ The desktop belongs to the first task.
T{ ' ui-demo start-task finish -> }T
\ expect: error: only the first task can do this; use open-window
\ Files work while another task runs, and in several tasks at once.
: writes s" from a task" s" task-file" write-file ;
T{ ' writes start-task ' writes start-task finish finish s" task-file" read-file 2dup s" from a task" text= -rot free-file -> true }T
delete task-file
beater stop-task
\ A task that is nearly always in ALONE still lets others run in between.
: hogs alone spend ;
: hogs-and-throws alone spend 1 throw ;
: greedy begin hogs ['] hogs-and-throws catch drop again ;
: ten-turns 10 0 do pause loop ;
' greedy start-task constant glutton
T{ uptime ten-turns uptime swap - 3000 < -> true }T
glutton stop-task
\ Each task can define words in a wordlist of its own. One list is not for two.
variable stage  variable go
: until-stage begin dup stage @ = until drop ;
wordlist apart end-wordlist
: half-word s" : half 4 5 0 do leave " evaluate 1 stage ! begin go @ until s" loop ; : whole half ;" evaluate ;
apart ' half-word start-task forth constant worker
1 until-stage
apart create in-the-way
\ expect: error: another task is adding words to this wordlist
wordlist other-list end-wordlist
\ FORGET waits for definitions to end, unless it cannot.
: forgets-alone alone s" forget other-list" evaluate ; forgets-alone
\ expect: error: another task is defining a word
: between 5 0 do leave [ true go ! worker finish ] loop 3 ;
T{ between apart whole forth -> 3 4 }T
apart : more 5 ; end-wordlist
: intruder s" create intruding" evaluate ;
T{ ' intruder start-task finish -> }T
\ expect: error: another task is adding words to this wordlist
: sneaks s" public whole" evaluate ;
T{ apart ' sneaks start-task forth finish -> }T
\ expect: error: another task is adding words to this wordlist
T{ apart ' endless-task start-task forth constant dweller -> }T
forget apart
\ expect: error: apart is in use by another task
dweller stop-task
: slow-word s" : slow 1 " evaluate 3 stage ! spend s" ;" evaluate ;
T{ apart ' slow-word start-task forth 3 until-stage s" forget other-list" evaluate apart slow forth swap finish -> 1 }T
forget apart
\ A task that is stopped in a definition leaves nothing of it.
wordlist unfinished end-wordlist
: half-word2 s" : partial 4 " evaluate 2 stage ! begin pause again ;
T{ unfinished here ' half-word2 start-task 2 until-stage stop-task here = forth -> true }T
unfinished partial
\ expect: error: partial is not defined
forget unfinished
\ Words that a task still needs are not freed.
wordlist needed
: helper 'n' turn ;
: needs-helper begin go @ until helper ;
end-wordlist
false go !
needed ' needs-helper forth start-task constant worker2 pause
T{ pages-free forget needed pages-free swap - 200 > -> true }T
overwrite
T{ true go ! worker2 finish s" n" turns? -> true }T
wordlist empty end-wordlist forget empty
T{ pages-free pages-without = -> true }T

\ Mistakes must be reported and must leave a working prompt.
drop
\ expect: error: stack underflow
: forever begin 1 again ; forever
\ expect: error: stack overflow
: endless recurse 1 ; endless
\ expect: error: return stack overflow
: unbalanced r> r> r> r> ; unbalanced
\ expect: error: return stack underflow
0 @
\ expect: error: cannot access address $0
1 0 /
\ expect: error: divide error
-1 execute
\ expect: error: cannot access address $7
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
: again-and-again s" again-and-again" evaluate ; again-and-again
\ expect: error: kernel stack overflow
$200000 5000000 allot allot
1 allot 100000000 allot
\ expect: error: dictionary full
0 1 free-pages
\ expect: error: those pages are not allocated
99 base ! 1 .
\ expect: error: BASE must be from 2 to 36; it is now 10
true canvas nonsense4
\ expect: error: nonsense4 is not defined
] nonsense3
\ expect: error: nonsense3 is not defined
T{ 20 factorial -> 2432902008176640000 }T
T{ depth start @ - state @ -> 0 0 }T

\ Output
cr -42 . 42 5 .r -1 1 .r space hex 255 decimal . 1 2 .s 2drop
\ expect: -42    42-1 597 <2> 1 2  ok
: report cr failures @ if failures @ . ." TESTS FAILED" else tests @ . ." tests passed" then cr ; report
