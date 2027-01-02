\ What is on the disk is still there after a restart. The first half saves some
\ programs, and the second half loads them again.

\ A program with a variable and machine code, which is loaded, changed and saved again
new
variable apples
: basket ( -- n ) apples @ 2 * ;
code apple-tree ( -- n )
  mov rax, [apples]
  dpush rax
  ret
end-code
save orchard
new
load orchard
: more basket 1+ ;
save

\ A program with a wordlist
new
wordlist basket-words
: melon 6 ;
: melons melon * ;
export melons
end-wordlist
save baskets
new

\ A program that was saved in the Forth window
gui
: from-window 77 ;
save window-file
console
new

\ A large file, a program that loads itself, and STARTUP, which runs at every start
create big 200003 allot  9 big !
big 200003 s" large" write-file
: self s" load self" ; self s" self" write-file
s" 3 constant three" s" startup" write-file

\ restart

\ After the new start, only what is in STARTUP is left of the tests above.
tests
\ expect: error: tests is not defined
load tester
load orchard
T{ apples @ more three -> 0 1 3 }T
T{ 8 apples ! apple-tree 0 apples ! -> 8 }T

\ The other programs. The inner words of the wordlist are still hidden.
load baskets
T{ 2 melons -> 12 }T
melon
\ expect: error: melon is not defined
forget basket-words
load window-file
T{ from-window -> 77 }T
T{ s" large" read-file dup -rot over @ -rot free-file -> 200003 9 }T

\ Nothing that STARTUP defines is part of the program, but what LOAD added is.
new
load orchard
T{ program-text nip s" orchard" read-file dup -rot free-file = -> true }T

\ The assembler can go, which frees its memory, and what it made stays.
code four mov eax, 4 dpush rax ret end-code
T{ pages-free forget asm-words pages-free swap - 400 > four -> true 4 }T
code
\ expect: error: code is not defined
\ Programs that name it as a library then load their own copy, such as SEE, and the driver of the screen after a restart.
see four
\ expect:   mov eax, 4                      ; b804000000
system-words internals driver-words internals
T{ graphics-driver stop-server  true canvas show false canvas  graphics-driver server-process @ alive? page -> true }T
default-words
\ It can also come back to the prompt.
include libraries/assembler/main.fs
default-words
code five mov eax, 5 dpush rax ret end-code
T{ five four -> 5 4 }T
forget asm-words

\ A program that loads itself fills the return stack, where CATCH is, and that is reported. The innermost LOAD may have
\ no room to clean up, which is then the same error again.
load self
\ expect: error: return stack overflow
\ allow: error: return stack overflow

\ REBOOT starts the OS again while the computer stays on. The assembler, which is gone
\ now, is back then, and so are the files.
\ reboot
load tester
load orchard
T{ apple-tree three -> 0 3 }T
