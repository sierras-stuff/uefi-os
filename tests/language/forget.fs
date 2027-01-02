\ FORGET removes the names of a wordlist, and frees the words that nothing else uses.
\ PAGES-FREE shows whether all memory comes back.

\ Only lists can be forgotten, and only while they are not in use.
forget dup
\ expect: error: dup is not a wordlist
forget forth
\ expect: error: forth is needed by the system
forget only
\ expect: error: only is needed by the system
forget driver-words
\ expect: error: driver-words is needed by the system
forget system-words
\ expect: error: system-words is needed by the system

\ First free what earlier files left, so that it is not counted below. The first lists
\ in a part of the memory also need page tables, which stay, so this makes some lists.
wordlist room1 end-wordlist  wordlist room2 end-wordlist  wordlist room3 end-wordlist
wordlist room4 end-wordlist  wordlist room5 end-wordlist
forget room1  forget room2  forget room3  forget room4  forget room5
wordlist empty end-wordlist forget empty

\ All of a list that is not used is freed, with its machine code. An old address
\ of the last one may still lie in the kernel stack, so that goes with the next FORGET.
: make-lists 40 0 do s" wordlist many code c mov eax, 3 dpush rax ret end-code c drop end-wordlist forget many" evaluate loop ;
pages-free constant pages-at-first
make-lists  wordlist empty end-wordlist forget empty
T{ pages-free pages-at-first = -> true }T

\ Words that are used elsewhere stay, but their names are gone. The users here are
\ words in Forth and in assembly, a word made with DOES>, a constant and data.
\ SEE keeps the memory that it takes the first time. BIG-DATA covers whole pages, but is no larger than that needs, as
\ old addresses in variables of earlier files can lie in it by chance, and FORGET would then keep it.
see nip
: seen-once 1 2 + ;  see seen-once
pages-free constant pages-before
wordlist kept
: inner 5 ;
: used inner 1+ ;
: unused 1 ;
variable kept-count  7 kept-count !
code kept-code mov eax, 20 dpush rax ret end-code
code kept-add mov rax, [kept-count] add [rbp], rax ret end-code
: adder create , does> @ + ;
create big-data 12000 allot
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

\ Now other things get the free memory, to see that nothing needs it.
overwrite
wordlist later : filler 1 ; code fill-code ud2 end-code end-wordlist
used
\ expect: error: used is not defined
kept-code
\ expect: error: kept-code is not defined

\ The users still work.
users
T{ caller asm-caller asm-forth 1 add3 unused-xt execute -> 33 27 6 4 1 }T
T{ unused-xt word-exists? -> true }T
enters
\ expect: error: this wordlist has been forgotten
see caller
\ expect: : caller used kept-code + kept-count @ + ;
default-words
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

\ What fills up a cell after a text is not zero. With zeros, "age" would look like the
\ address $656761, and the word that is there would be kept.
create short-text 97 c, 103 c, 101 c, align
T{ short-text @ $ffffff and short-text @ -1 $ffffff xor and -> $656761 -1 $ffffff xor }T
