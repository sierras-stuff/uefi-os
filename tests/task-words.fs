\ Tasks that define words and forget them. A wordlist is for one task at a time.

\ The tasks tell each other with these variables how far they are.
variable stage  variable go
: until-stage begin dup stage @ = until drop ;
: endless-task begin pause again ;
: spend uptime 20 + begin uptime over > until drop ;

\ Free what earlier files left. The first tasks and lists in a part of the memory also
\ need page tables, which stay, so this starts tasks behind more and more lists.
: nothing ;
' nothing start-task finish  wordlist room1 end-wordlist
' nothing start-task finish  wordlist room2 end-wordlist
' nothing start-task finish  wordlist room3 end-wordlist
' nothing start-task finish
forget room1  forget room2  forget room3
wordlist empty end-wordlist forget empty
pages-free constant pages-without

\ While one task is in the middle of a definition, another cannot use its list.
wordlist apart end-wordlist
: half-word s" : half 4 5 0 do leave " evaluate 1 stage ! begin go @ until s" loop ; : whole half ;" evaluate ;
apart ' half-word start-task forth constant worker
1 until-stage
apart create in-the-way
\ expect: error: another task is adding words to this wordlist

\ FORGET waits for definitions to end, unless it cannot.
wordlist other-list end-wordlist
: forgets-alone alone s" forget other-list" evaluate ; forgets-alone
\ expect: error: another task is defining a word or is busy in machine code
: between 5 0 do leave [ true go ! worker finish ] loop 3 ;
T{ between apart whole forth -> 3 4 }T

\ Nor can another task add to a list that the first task adds to. It can be in that
\ list, but then the list cannot be forgotten.
apart : more 5 ; end-wordlist
: intruder s" create intruding" evaluate ;
T{ ' intruder start-task finish -> }T
\ expect: error: another task is adding words to this wordlist
: sneaks s" export whole" evaluate ;
T{ apart ' sneaks start-task forth finish -> }T
\ expect: error: another task is adding words to this wordlist
T{ apart ' endless-task start-task forth constant dweller -> }T
forget apart
\ expect: error: apart is in use by another task
dweller stop-task

\ Here FORGET meets a definition of another task that takes a while.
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
variable helped
wordlist needed
: helper 1 helped +! ;
: needs-helper begin go @ until helper ;
end-wordlist
false go !
needed ' needs-helper forth start-task constant worker2 pause
T{ pages-free forget needed pages-free swap - 200 > -> true }T
overwrite
T{ true go ! worker2 finish helped @ -> 1 }T

\ In the end, all memory is back. An old address in the kernel stack can keep a page until
\ the next FORGET, so there are two.
wordlist empty end-wordlist forget empty
wordlist empty end-wordlist forget empty
T{ pages-free pages-without = -> true }T
