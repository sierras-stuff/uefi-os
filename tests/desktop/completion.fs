\ Completing names and arguments with Tab in the Forth window.
new
gui
look-inside

\ With the capitals of the definition and a space after it. This line is typed into the window.
: Tabbed-Word 42 ;
tabbed-	. 5 .
\ expect: Tabbed-Word . 5 . 42 5  ok
console

\ COMPLETED does the same in a field of its own, with the cursor N characters before the end. AS? compares the text,
\ and leaves the position of the cursor and whether the possible names were listed.
200 field: own-field
: completed ( text length n -- text length cursor listed? )
  alone >r own-field set-field r> negate field-cursor +! complete-name >r own-field field-text field-cursor @ r> ;
: as? ( text length text length n -- cursor listed? flag )
  completed { text length used size cursor listed? } cursor listed? used size text length text= ;
T{ s" 1 Tabbed-Word " s" 1 tabbed-w" 0 as? -> 14 false true }T
\ A space that is there already is not added again.
T{ s" Tabbed-Word 2" s" tabbed-w 2" 2 as? -> 12 false true }T
T{ s" 1 no-such-name" s" 1 no-such-name" 0 as? -> 14 false true }T
T{ s" 1 " s" 1 " 0 as? -> 2 false true }T
\ If several names are possible, only what they have in common is added. The next Tab lists them.
: tabbed-worth 43 ;
T{ s" Tabbed-Wor" s" tabb" 0 as? -> 10 false true }T
T{ s" tabbed-wor" s" tabbed-wor" 0 as? -> 10 true true }T
\ expect: T{ s" tabbed-wor" s" tabbed-wor" 0 as? -> 10 true true }T tabbed-worth Tabbed-Word
\ A name that is defined twice counts once.
: once-more 1 ;
: once-more 2 ;
T{ s" once-more " s" once-m" 0 as? -> 10 false true }T
\ Many names are not all listed.
T{ s" c" s" c" 0 as? offered max-shown > -> 1 true true true }T
\ Only the lists that are available to the line count.
wordlist tab-list
: hidden-tab 1 ;
T{ s" hidden-tab " s" hidden-t" 0 as? -> 11 false true }T
end-wordlist
T{ s" hidden-t" s" hidden-t" 0 as? -> 8 false true }T

\ ---- A completer of a program
: paint parse-name parse-name 2drop 2drop ;
: offer-colours s" red" offer s" reddish brown" offer s" green" offer s" rgb:" offer-part ;
' offer-colours 2 completes paint
T{ s" paint green " s" paint g" 0 as? -> 12 false true }T
\ An empty argument can be anything.
T{ s" paint " s" paint " 0 as? -> 6 true true }T
\ expect: T{ s" paint " s" paint " 0 as? -> 6 true true }T red "reddish brown" green rgb:
\ No space follows a part of an argument.
T{ s" paint rgb:" s" paint rg" 0 as? -> 10 false true }T
\ One with blanks gets quotes. These texts contain quotes, so they are put together here.
create quoted 100 allot
: `` quoted place-text ;
: with-quotes ( -- text length ) \ each ` is a quote
  quoted count bounds ?do i c@ [char] ` = if [char] " i c! then loop quoted count ;
create wanted 100 allot
: quotes-as? ( text length text length n -- cursor listed? flag )
  >r 2swap `` with-quotes wanted place-text `` with-quotes wanted count 2swap r> as? ;
T{ s" paint `reddish brown` " s" paint redd" 0 quotes-as? -> 22 false true }T
T{ s" paint `reddish brown` " s" paint `reddish b" 0 quotes-as? -> 22 false true }T
T{ s" paint `reddish brown` 1" s" paint `redd` 1" 3 quotes-as? -> 22 false true }T
\ The second argument, also after one with blanks, and then words again
T{ s" paint red green " s" paint red g" 0 as? -> 16 false true }T
T{ s" paint `a b` green " s" paint `a b` g" 0 quotes-as? -> 18 false true }T
T{ s" paint a b once-more " s" paint a b once-m" 0 as? -> 20 false true }T
\ A command directly after another is its argument. Later, it is the next command.
T{ s" paint paint green " s" paint paint g" 0 as? -> 18 false true }T
T{ s" see paint once-more " s" see paint once-m" 0 as? -> 20 false true }T
T{ s" paint a paint green " s" paint a paint g" 0 as? -> 20 false true }T
\ The number of the argument, and what came before
: offer-same-again argument-number if 0 earlier-argument offer else s" first" offer then ;
' offer-same-again 2 completes paint
T{ s" paint first " s" paint " 0 as? -> 12 false true }T
T{ s" paint other other " s" paint other " 0 as? -> 18 false true }T
\ An error in a completer is shown, and changes nothing.
: wrong-completer s" red" offer 1 0 / ;
' wrong-completer 1 completes paint
T{ s" paint r" s" paint r" 0 as? -> 7 true true }T
\ expect: error: divide error
\ Without one, the argument is a word again. A new version of a command replaces the completer of the old one.
' offer-colours 0 completes paint
T{ s" paint once-more " s" paint once-m" 0 as? -> 16 false true }T
completer-count constant count-before
' offer-colours 1 completes paint
: paint parse-name 2drop ;
' offer-colours 1 completes paint
T{ completer-count count-before - -> 1 }T
' offer-colours 0 completes paint
' offer-colours -1 completes paint
\ expect: error: a completer needs the number of arguments
\ If the field has no room, nothing changes.
create long-line 200 allot  long-line 200 bl fill
s" once-m" long-line 192 + swap move
T{ long-line 198 0 completed 2swap nip -> 198 false 198 }T

\ ---- Files
: text$ s" text" ;
text$ s" tab-one" write-file  text$ s" tab-two" write-file  text$ s" shared:docs/tab three" write-file
T{ s" load tab-one " s" load tab-o" 0 as? -> 13 false true }T
T{ s" load tab-" s" load ta" 0 as? -> 9 false true }T
T{ s" copy tab-one tab-two " s" copy tab-one tab-t" 0 as? -> 21 false true }T
\ On other disks and in folders. A folder can go on.
T{ s" view data:tab-one " s" view data:tab-o" 0 as? -> 18 false true }T
T{ s" view shared:docs/" s" view shared:do" 0 as? -> 17 false true }T
T{ s" view `shared:docs/tab three` " s" view shared:docs/ta" 0 quotes-as? -> 29 false true }T
T{ s" view data:" s" view dat" 0 as? -> 10 false true }T
T{ s" view nowhere:x" s" view nowhere:x" 0 as? -> 14 true true }T
\ expect: error: there is no disk of that name
\ The attributes of a file
set tab-one tint=blue
T{ s" set tab-one tint=" s" set tab-one ti" 0 as? -> 17 false true }T
\ A command without texts to offer
T{ s" find ti" s" find ti" 0 as? -> 7 false true }T
delete tab-one
delete tab-two
delete "shared:docs/tab three"

\ ---- The network. Names come from earlier lines, and are shared by these commands.
: remember-line history-count history-entry 2dup ! cell+ swap move 1 +to history-count ;
s" dig gate.test MX" remember-line  s" web gate.test/other" remember-line  s" ping other.test" remember-line
T{ s" dig gate.test " s" dig ga" 0 as? -> 14 false true }T
T{ s" host other.test " s" host ot" 0 as? -> 16 false true }T
T{ s" dig gate.test CNAME " s" dig gate.test cn" 0 as? -> 20 false true }T
s" download page.test/page tab-page" remember-line
T{ s" web page.test/page " s" web p" 0 as? -> 19 false true }T
\ An application can have a command that takes the name of a word.
T{ s" help-window transcript-width " s" help-window transcript-w" 0 as? -> 29 false true }T

\ ---- Wordlists
T{ s" forget tab-list " s" forget tab-l" 0 as? -> 16 false true }T
