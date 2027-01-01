\ Asking the user, on the desktop or at the text prompt. The desktop shows the open question (user/desktop/dialog.fs)
\ and answers it, while the first task waits.

240 buffer: question  100 buffer: choices
false value name-wanted                  \ whether the first choice needs a name
0 value question-count
0 value question-number                  \ of the open one, or 0
-1 value answer-choice                   \ -1 until there is one
create answer-name max-path 1+ allot

: open-question    ( -- number | 0 ) question-number ;
: wants-name?      ( -- flag ) name-wanted ;
: question-text    ( -- text length ) question count ;
: question-choices ( -- text length ) choices count ;
: answer-question ( name length choice number -- )
  alone  dup 0<> swap open-question = and 0= if drop 2drop exit then
  to answer-choice  max-path min answer-name place-text ;

: on-desktop? ( -- flag ) in-desktop @ desktop-alive? and ;
\ Without a question, it is the error that has just happened. At the prompt, that stands above.
: or-error ( question length -- question length )
  dup if exit then 2drop  on-desktop? if last-error else s" Try again?" then ;
: set-question ( question length choices length name? -- )
  to name-wanted  99 min choices place-text  or-error 239 min question place-text
  0 answer-name c!  -1 to answer-choice ;

: wait-for-choice ( -- )
  begin answer-choice 0< while
    desktop-alive? 0= abort" the desktop has ended"  1 ms
  repeat ;
: open-now ( -- ) alone 1 +to question-count  question-count to question-number  2 to frames-due ;
: ask-on-desktop ( -- choice )
  open-now ['] wait-for-choice catch  0 to question-number  2 to frames-due  throw  answer-choice ;

255 buffer: typed-name
: typed-choice ( -- choice ) \ 1 is the first. Esc is for the last
  question-choices choice-count { all }
  begin
    key dup key-escape = if drop all else [char] 0 - then
    dup 1 all 1+ within 0=
  while drop repeat 1- ;
: ask-in-text ( -- choice )
  cr question-text type cr
  question-choices choice-count 0 do i 1+ . question-choices i nth-choice type 2 spaces loop
  typed-choice dup 1+ . cr
  dup 0= wants-name? and if
    ." Name: " typed-name dup 255 accept answer-name place-text cr
  then ;

\ Returns the name that was typed, if there is one, and the number of the choice, from 0. The
\ last choice should be the one that changes nothing, as Esc stands for it.
: ask ( question length choices length name? -- name length choice )
  this-task first-task <> abort" only the first task can ask"
  set-question
  on-desktop? if ask-on-desktop else ask-in-text then
  answer-name count rot ;

export open-question question-text question-choices wants-name? answer-question ask
