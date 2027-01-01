\ Wordlists: which of them are available, and in which order they are searched.
\ Removing lists is tested in forget.fs.

\ An inner list hides names of the outer one. EXPORT makes some of its words visible there, and
\ exporting them again takes them one list further.
wordlist one
: secret 1 ;
: shown secret 1+ ;
: passed-on 10 ;
wordlist two
: deep-secret shown 1+ ;
: passed-on 20 ;
T{ secret shown deep-secret passed-on -> 1 2 3 20 }T
export passed-on deep-secret
end-wordlist
export deep-secret
one
T{ secret passed-on deep-secret -> 1 20 3 }T
export shown
code one-code mov eax, 11 dpush rax ret end-code
export one-code
export nothing-here
\ expect: error: nothing-here is not in this wordlist
forget one
\ expect: error: one is in use; leave it first
end-wordlist
T{ shown deep-secret one-code -> 2 3 11 }T

\ Outside, the other names are unknown.
secret
\ expect: error: secret is not defined
passed-on
\ expect: error: passed-on is not defined
end-wordlist
\ expect: error: this is the outermost wordlist

\ After an error, the current list is what it was before the line.
one nonsense7
\ expect: error: nonsense7 is not defined
T{ current-wordlist default-words current-wordlist = -> true }T
T{ s" one nonsense8" ' evaluate catch nip nip current-wordlist default-words current-wordlist = -> -1 true }T
\ expect: error: nonsense8 is not defined
: in-between one ;
T{ in-between secret default-words -> 1 }T

\ Forgetting a list takes the words along that it made visible outside.
forget one
shown
\ expect: error: shown is not defined
deep-secret
\ expect: error: deep-secret is not defined

\ A list cannot start in the middle of a definition.
: half [ wordlist inside ] ;
\ expect: error: already in a definition; end it with ;
inside
\ expect: error: inside is not defined

\ ONLY leaves the words about wordlists. The name of a list is a word of the list around it, so it
\ is unknown until that one is available.
only
dup
\ expect: error: dup is not defined
net-words
\ expect: error: net-words is not defined
words
\ expect: only: wordlist forget wordlists words default-words export end-wordlist forth only  ok
end-wordlist
\ expect: error: this is the outermost wordlist
export only
\ expect: error: this is the outermost wordlist
forth
T{ 1 dup -> 1 1 }T
find-address
\ expect: error: find-address is not defined
net-words
T{ ' find-address 0= -> false }T
only forth
find-address
\ expect: error: find-address is not defined
default-words
T{ ' find-address 0= ' edit 0= -> false false }T
end-wordlist
\ expect: error: this is the outermost wordlist

\ The internal words of a part of the system need a second step.
in-packet
\ expect: error: in-packet is not defined
only forth net-words internals
T{ ' in-data 0= -> false }T
default-words

\ Naming a list puts it first, also if it was available before. END-WORDLIST takes it out.
wordlist left  : side 1 ;  : left-only 3 ; end-wordlist
wordlist right : side 2 ; end-wordlist
T{ left right side left-only left side right side -> 2 3 1 2 }T
end-wordlist
T{ side left-only -> 1 3 }T
\ That has gone to FORTH, which is around it, and new words go there.
: outside 4 ;
end-wordlist
\ expect: error: this is the outermost wordlist
T{ side left end-wordlist outside -> 1 4 }T
side
\ expect: error: side is not defined

\ An error takes back what the line did to the search order, and so does CATCH.
left right
only nonsense9
\ expect: error: nonsense9 is not defined
T{ side left-only -> 2 3 }T
: fails only -1 throw ;
T{ ' fails catch side left-only -> -1 2 3 }T
default-words

\ Lists that are available can be forgotten, if new words do not go there.
left right forth
forget right
T{ side left-only -> 1 3 }T
forget left
left-only
\ expect: error: left-only is not defined

\ A list can also begin after ONLY, and is there again after it.
only wordlist top-list forth top-list
: in-top 8 ;
end-wordlist default-words
in-top
\ expect: error: in-top is not defined
T{ top-list in-top -> 8 }T
forth forget top-list

\ A task has a search order of its own, which it gets from the one that starts it.
wordlist apart : hidden 5 ; end-wordlist
variable seen
: look s" hidden" evaluate seen ! only ;
T{ apart ' look start-task finish seen @ hidden -> 5 5 }T
default-words
T{ 0 seen ! ' look start-task finish seen @ -> 0 }T
\ expect: error: hidden is not defined
\ So has a process.
: show-hidden s" hidden" evaluate cr 0 .r cr ;
apart safely show-hidden
\ expect: 5
default-words
forget apart

\ PART makes a list that DEFAULT-WORDS includes, until it is forgotten.
part extra-words
: inner-extra 6 ;  : extra inner-extra 1+ ;
export extra
only default-words
T{ extra -> 7 }T
inner-extra
\ expect: error: inner-extra is not defined
forget extra-words
default-words
extra
\ expect: error: extra is not defined

\ Any number of lists can be available, also in a process, after an error, and in another task.
only default-words system-words internals
: lists-available ( -- n ) 0 begin dup available while 1+ repeat ;
lists-available constant few-lists
: outermost? ( -- flag ) lists-available 1- available root-list = ;
: many-lists 600 0 do i 20 mod 0= if s" wordlist nested" evaluate then loop ;
wordlist crowd
many-lists
T{ lists-available few-lists - outermost? -> 31 true }T
: fail-below ( -- ) s" only forth  77 throw" evaluate ;
T{ ' fail-below catch lists-available few-lists - outermost? -> 77 31 true }T
variable seen-there
: count-there ( -- ) lists-available seen-there ! ;
T{ ' count-there start-task drop 50 ms seen-there @ few-lists - -> 31 }T
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
T{ 0 1 ' lists-available in-user few-lists - -> 31 }T
: enter-there ( -- n flag ) s" wordlist inner" evaluate lists-available outermost? ;
T{ 0 2 ' enter-there in-user swap few-lists - -> true 32 }T
