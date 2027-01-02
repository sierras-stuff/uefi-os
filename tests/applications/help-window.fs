\ The help window. Its words run here in the kernel, so that the tests can use its variables. The end is about the
\ process that a window really has.
new
include libraries/reference/reference.fs
include libraries/selection/main.fs
include applications/help/help/main.fs
default-words
reference-words internals current-wordlist forth constant reference-list
selection-words internals current-wordlist forth constant selection-list
help-window-words internals current-wordlist forth constant window-list
: look-at-help definition-changes @ look-inside system-words internals reference-list enter-wordlist selection-list enter-wordlist window-list enter-wordlist definition-changes ! ;
look-at-help
begin-help
: listed? ( n text length -- flag ) rot dup listed-count < if nth-listed nth-name text= else drop 2drop false then ;
: shown? ( text length -- flag ) shown-entry 0< if 2drop false else shown-entry nth-name text= then ;
: looks-for ( text length -- ) search-field set-field search ;
: keys ( key -- ) help-key drop ;

\ All entries are found, in the order of the reference. At first, the window lists the subjects.
T{ word-count 400 > word-count nth-name s" subjects" text= 0 nth-name s" dup" text= -> true true true }T
T{ listed-count entry-count word-count - 1- = shows-list? 0 s" stack" listed? 1 s" arithmetic" listed? -> true true true true }T
T{ s" dup" entry-of s" DUP" entry-of s" no-such-word" entry-of s" files" entry-of word-count < -> 0 0 -1 true }T
\ The entries of a subject are those that it names, which relies on their order.
: names-match? { subject | text length name size good -- flag }
  true to good  subject list-subject
  subject nth-entry after-empty-line after-empty-line to length to text
  listed-count 0 ?do
    text length next-name to size to name to length to text
    i name size listed? 0= if false to good then
  loop  text length next-name nip nip nip 0=  listed-count 0>  and good and ;
: all-match? ( -- flag ) true entry-count word-count 1+ do i names-match? and loop ;
T{ all-match? -> true }T

\ Searching. The word with that name comes first, then other names, and then the descriptions. Capitals make no difference.
s" DUP" looks-for
T{ 0 s" dup" listed? 1 s" ?dup" listed? 2 s" 2dup" listed? listed-count 3 > -> true true true true }T
s" stack return" looks-for
T{ listed-count 0> 0 s" >r" listed? say-state nip 0> -> true true true }T
s" zebra" looks-for
T{ listed-count chosen say-state s" Nothing mentions that." text= -> 0 0 true }T
key-enter keys  key-down keys
T{ shown-entry chosen -> -1 0 }T
\ Blanks behind the text do not matter, and an empty text leads to the subjects.
s"   " looks-for
T{ 0 s" stack" listed? -> true }T

\ It is fast enough for a search with each key.
: search-time ( text length -- ms ) uptime >r list-matches uptime r> - ;
T{ s" the e" search-time 1000 < -> true }T

\ The keys choose an entry and open it. Nothing leaves the list, and the chosen row stays visible.
begin-help
: chosen-visible? ( -- flag ) chosen top-row @ dup visible-rows + within ;
key-up keys T{ chosen -> 0 }T
key-down keys key-down keys T{ chosen -> 2 }T
key-page-down keys key-page-down keys T{ chosen listed-count 1- = chosen-visible? -> true true }T
s" e" looks-for
key-page-down keys key-page-down keys T{ chosen visible-rows 2 - 2* = chosen-visible? top-row @ 0> -> true true true }T
: to-the-end ( -- ) 100 0 do key-page-down keys loop ;
to-the-end T{ chosen listed-count 1- = chosen-visible? -> true true }T
T{ char x help-key -> false }T

\ From the subjects to a subject, to a word, and back. Each step has the same row as before.
begin-help
key-down keys key-enter keys
T{ s" arithmetic" shown? shows-list? 0 s" +" listed? -> true true true }T
key-down keys key-enter keys
T{ s" -" shown? shows-list? row-count 3 > -> true false true }T
key-escape keys T{ s" arithmetic" shown? chosen -> true 1 }T
key-escape keys T{ shown-entry chosen listed-count entry-count word-count - 1- = -> -1 1 true }T
key-escape keys T{ past-count shown-entry -> 0 -1 }T
\ Typing in an entry searches. Going back shows the entry again, and only that first change of the text counts as a step.
s" nip" open-help
s" r" looks-for s" ro" looks-for s" rot" looks-for
T{ shown-entry 0 s" rot" listed? past-count -> -1 true 2 }T
key-enter keys T{ s" rot" shown? past-count -> true 3 }T
key-escape keys T{ search-field field-text s" rot" text= shown-entry 0 s" rot" listed? -> true -1 true }T
key-escape keys T{ s" nip" shown? search-field field-text nip -> true 0 }T
show-subjects T{ shown-entry past-count -> -1 2 }T
show-subjects T{ past-count -> 2 }T
\ There is no limit to the steps.
: many-steps ( -- ) 100 0 do i show-entry loop  99 0 do go-back loop ;
begin-help many-steps T{ shown-entry past-count -> 0 1 }T

\ A command opens an entry. What has none is looked for, and the same one again is no step.
begin-help s" swap" open-help s" SWAP" open-help
T{ s" swap" shown? past-count -> true 1 }T
s" remainder" open-help
T{ shown-entry 0 s" drop" listed? search-field field-text s" remainder" text= -> -1 true true }T

\ Lines that are too long go on in the next row, and no rows at the end are empty. Examples have another background.
create sample 200 allot
: sample-line ( text length -- ) sample append-text 10 sample append-char ;
s" " sample place-text
s" paint  n --" sample-line  s" " sample-line  s"   Like dup." sample-line  s" " sample-line
: long-example ( -- ) s"     " sample append-text  100 0 do [char] 0 i 10 mod + sample append-char loop  10 sample append-char ;
long-example s" " sample-line s" " sample-line
sample count lay-out
T{ row-count 4 nth-row row-length @ 5 nth-row row-length @ 5 nth-row row-text @ c@ -> 6 64 40 char 0 }T
T{ 0 example-row? 2 example-row? 4 example-row? 5 example-row? -> false false true true }T
\ Examples to try. A mark ends what is typed, and is not shown. An example can have several lines.
create marked-sample 200 allot  s" twice" marked-sample place-text  10 marked-sample append-char
: sample-typed { text length mark output size -- } \ a line: what is typed, and the output
  s"     " marked-sample append-text  text length marked-sample append-text  mark marked-sample append-char
  output size marked-sample append-text  10 marked-sample append-char ;
: no-output ( -- text length ) s" " ;
s" : twice" typed-goes-on no-output sample-typed  s"   dup + ;" typed-goes-on no-output sample-typed  s" 4 twice ." typed-ends s"  8  ok" sample-typed
: output-line ( -- ) s"     more output" marked-sample append-text 10 marked-sample append-char ;
output-line  s" 5 twice" typed-ends no-output sample-typed
marked-sample count lay-out
T{ row-count 3 nth-row row-length @ 3 nth-row row-typed @ 4 nth-row row-typed @ -> 6 19 13 0 }T
T{ 3 nth-row row-text @ 13 + 3 s"  8 " text= -> true }T
create wanted 100 allot  s" : twice" wanted place-text 10 wanted append-char
s" dup + ;" wanted append-text 10 wanted append-char  s" 4 twice ." wanted append-text 10 wanted append-char
: is-wanted? ( line -- flag ) example-at wanted count text= ;
T{ 1 is-wanted? 2 is-wanted? 3 is-wanted? 5 example-at 1- s" 5 twice" text= -> true true true true }T
\ The first line has the name, even if that is as short as the indentation of an example.
T{ s" :" entry-of nth-entry lay-out  0 example-row? -> false }T
\ HELP does not print the marks.
: unmarked ( -- ) marked-sample count .entry ;
\ expect:     4 twice . 8  ok
cr unmarked
\ In the whole reference, each example fits in the lines of the prompt, and in a message between two processes.
: entry-fits? { n | size -- flag }
  n nth-entry lay-out
  line-count 0 ?do i nth-line line-typed @ 200 > if false exit then  i example-at nip size max to size loop
  size mail-size 255 - < ;
: all-fit? ( -- flag ) word-count 0 do i entry-fits? 0= if false exit then loop true ;
T{ all-fit? -> true }T
\ A definition of several lines is one example, and so is one in assembly.
: lines-in ( text length -- n ) 0 -rot bounds ?do i c@ 10 = if 1+ then loop ;
: first-example ( -- text length ) line-count 0 do i nth-line line-typed @ if i example-at leave then loop ;
T{ s" code" entry-of nth-entry lay-out  first-example lines-in -> 9 }T

\ A paragraph fills the width of the window. It is broken between words, and a word that is too long anywhere.
create prose 200 allot  s" name" prose place-text  10 prose append-char  10 prose append-char
s"   one two three" prose append-text  10 prose append-char  s"   four five" prose append-text  10 prose append-char
10 prose append-char  s"   abcdefghijklmnopqrstuvwxyz" prose append-text
: row? ( text length n -- flag ) nth-row dup row-text @ swap row-length @ text= ;
prose count lay-out
T{ row-count s"   one two three four five" 2 row? -> 5 true }T
12 to help-columns make-rows
T{ s"   one two" 2 row? s" three four" 3 row? s" five" 4 row? 3 nth-row row-indent @ -> true true true 2 }T
T{ row-count s" uvwxyz" row-count 1- row? -> 9 true }T
64 to help-columns
\ At any width, no part of an entry gets lost: counted without blanks.
: visible-characters ( text length -- n ) 0 -rot bounds ?do i c@ bl > if 1+ then loop ;
: row-characters ( -- n ) 0 row-count 0 ?do i nth-row dup row-text @ swap row-length @ visible-characters + loop ;
: rows-fit? ( -- flag ) row-count 0 ?do i nth-row dup row-length @ swap row-indent @ + help-columns > if false exit then loop true ;
: same-characters? { n columns | before -- flag }
  64 to help-columns  n nth-entry lay-out  row-characters to before
  columns to help-columns make-rows  row-characters before =  rows-fit? and  64 to help-columns ;
: all-same? ( columns -- flag ) word-count 0 do i over same-characters? 0= if drop false unloop exit then loop drop true ;
T{ 40 all-same? 100 all-same? -> true true }T

\ The word under the mouse, in a text, at the ends and between words
: part ( column -- text length ) >r s" ab  cde f" r> word-around ;
T{ 0 part s" ab" text= 1 part s" ab" text= 2 part nip 5 part s" cde" text= 8 part s" f" text= 9 part nip 70 part nip -> true true 0 true true 0 0 }T
T{ s" dup." named-entry s" dup," named-entry s" dup;" named-entry s" ." named-entry nth-name s" ." text= s" " named-entry -> 0 0 -1 true -1 }T

\ The mouse. A click on a row opens it, and one on a word of an entry opens that, except for the shown word itself.
true canvas
begin-help
: draw ( -- ) draw-help-window no-window 0 to ui-key ;
: mouse-at ( column row -- ) \ in the text of the window
  line-height * help-y + help-frame window-y @ + title-height + 5 + to mouse-y
  text-width 16 + help-frame window-x @ + 5 + to mouse-x ;
: click ( column row -- ) \ The first frame finds out which window is under the mouse.
  mouse-at  draw  help-frame to top-window  help-frame to press-window  mouse-x to press-x mouse-y to press-y
  true to mouse-released  draw-help-window  false to mouse-released no-window ;
search-field to focus
3 2 click T{ s" comparing" shown? -> true }T
3 0 click T{ s" =" shown? -> true }T
s" nip" open-help
0 0 click T{ s" nip" shown? -> true }T
\ The first example is "1 2 nip .s drop".
12 4 click T{ s" .s" shown? -> true }T
go-back 14 2 click T{ s" nip" shown? -> true }T
\ Below the text, there is nothing.
go-back 30 20 click T{ s" =" shown? -> true }T
\ Beside the words, a click passes the example on, and the margin shows that. Output and other lines do not.
s" nip" open-help
1 6 mouse-at  draw  help-frame to top-window  draw
T{ hot-start hot-end 6 example-row? -> 6 6 true }T
30 2 mouse-at draw  help-frame to top-window  draw
T{ hot-start -> -1 }T
\ Selecting with the mouse in an entry, also over a word that leads to another one. Rows of a paragraph are one line again.
: one-frame ( -- ) help-frame dup to top-window to press-window  draw-help-window  false to mouse-pressed  false to mouse-released  no-window ;
: press ( column row -- ) mouse-at  mouse-x to press-x mouse-y to press-y  true to mouse-down  true to mouse-pressed  one-frame ;
: drag ( column row -- ) mouse-at one-frame ;
: let-go ( -- ) false to mouse-down  true to mouse-released  one-frame ;
: clipped ( -- text length ) s" " clip!  key-copy keys  clip-length if clipboard else here then clip-length ;
s" nip" open-help
T{ 4 4 press 14 4 drag let-go s" nip" shown? clipped s" 1 2 nip .s" text= focus search-field = -> true true true }T
T{ 4 4 press 4 4 drag let-go selected? -> false }T
prose count lay-out  12 to help-columns make-rows  2 2 row-spot to select-from  4 4 row-spot to select-to
T{ clipped s" one two three four five" text= -> true }T
64 to help-columns
\ A list has nothing to select, and another entry begins without a selection.
s" dup" open-help select-entry
T{ selected? s" drop" open-help selected? show-subjects select-entry selected? -> true false false }T
\ Another size of the window: the text fills it, and the chosen row and the links stay right.
help-frame window-width @ help-frame window-height @
: size-help ( width height -- ) help-frame window-height ! help-frame window-width ! draw ;
s" nip" open-help  700 300 size-help
T{ help-columns visible-rows row-count 7 > -> 40 7 true }T
100 100 size-help T{ help-frame window-width @ help-frame window-height @ -> 696 280 }T
12 4 click T{ s" .s" shown? -> true }T
size-help T{ help-columns -> 64 }T
\ The stack is as before, in all kinds of pictures.
T{ draw s" over" open-help draw s" stack" looks-for draw s" zebra" looks-for draw -> }T
0 to focus false canvas page

\ The process of a window. A command opens it, and an entry in it.
true in-desktop ! help-window nip
false in-desktop !
\ The window has its own copy of all this. AT-HELP runs a text there, and returns what that leaves.
: program ( -- program ) s" Help" check-application entry-word @ ;
create order 200 allot
: at-help ( text length n -- results )
  >r s" help-window-words internals " order place-text order append-text
  order count program last-window window-process mail 2 r> ['] evaluate program last-window window-process in-process ;
T{ s" shown-entry entry-count" 2 at-help entry-count = swap nth-name s" nip" text= -> true true }T
\ An example arrives in the Forth window, and a definition line by line.
: prompt-has ( text length n -- results )
  >r s" forth-window-words internals " order place-text order append-text
  order count prompt-program last-window window-process mail 2 r> ['] evaluate prompt-program last-window window-process in-process ;
true in-desktop !
s" 4 try-example" 0 at-help
T{ s" try-failed?" 1 at-help -> 0 }T
T{ s" command field-text nip suggested-at suggested-end =" 2 prompt-has -> 15 true }T
s" command clear-field" 0 prompt-has
false in-desktop !
\ The next word opens in the same window.
true in-desktop ! help-window swap
false in-desktop !
T{ program window-count s" shown-entry past-count" 2 at-help swap nth-name s" swap" text= -> 1 2 true }T
: close-all ( -- ) place-room 0 do i nth-place program window-of? if i nth-place close-window then loop ;
close-all
T{ program window-count -> 0 }T
0 to focus
