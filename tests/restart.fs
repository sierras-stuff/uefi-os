\ Typed into the prompt after a restart, to check that the files are still there.
T{ 1 -> 1 }T
\ expect: error: T{ is not defined
load tester
load fruit
T{ apples @ more three -> 0 1 3 }T
T{ 8 apples ! apple-tree 0 apples ! -> 8 }T
load baskets
T{ 2 melons -> 12 }T
melon
\ expect: error: melon is not defined
forget basket-words
load window-file
T{ from-window -> 77 }T
T{ s" big" read-file over @ -rot free-file -> 9 }T
\ Nothing that STARTUP defines is part of the program, but what LOAD added is.
new
load fruit
T{ program-text nip s" fruit" read-file dup -rot free-file = -> true }T
\ The assembler can go, and what it made stays.
code four mov eax, 4 dpush rax ret end-code
T{ pages-free forget asm-words pages-free swap - 500 > four -> true 4 }T
code
\ expect: error: code is not defined
load self
\ expect: error: kernel stack overflow
: report cr failures @ if failures @ . ." TESTS FAILED" else tests @ . ." tests passed" then cr ; report
