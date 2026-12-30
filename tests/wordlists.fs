\ Wordlists: a list sees the names of the lists around it, but they do not see its own.
\ Removing lists is tested in forget.fs.

\ An inner list hides names of the outer one. PUBLIC and EXPORT make some of its words
\ visible outside.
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

\ Outside, the other names are unknown.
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
