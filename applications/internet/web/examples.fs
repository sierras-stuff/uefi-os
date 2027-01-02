\ Examples of the documentation, which the OS has on its own disk. A click on one puts it in the Forth window, where Enter runs it. The
\ pages mark them as PRE with the class "session", in which KBD has what is typed, or "code", in which each line is typed. Other pages can
\ contain any text, so examples are only links if EXAMPLES? is set.

false value examples?
0 enum: no-examples session-examples code-examples
no-examples value example-state
: in-session? ( -- flag ) example-state session-examples = ;

\ A definition can have several lines, which are one example.
0 value example-link                     \ the link of the one that has not ended, or 0
: has-word? { text length word size -- flag }
  begin length while
    text length bl split word size text= if 2drop true exit then to length to text
  repeat false ;
: opens? ( text length -- flag )
  2dup s" :" has-word? >r 2dup s" code" has-word? >r s" structure" has-word? r> or r> or ;
: closes? ( text length -- flag )
  2dup s" ;" has-word? >r 2dup s" end-code" has-word? >r s" end-structure" has-word? r> or r> or ;
false value still-open
: example-part { text length kind | entry -- } \ makes this a part of the last example, or a new one
  example-link still-open text c@ bl = or and if
    example-link web-link to entry  text length + entry link-text @ - entry link-length !
  else text length kind new-link to example-link  false to still-open then
  text length opens? if true to still-open then  text length closes? if false to still-open then
  example-link begin-link  mark mark-example or to mark ;

: until-text ( text length -- length ) \ how much of the page comes before this
  { text length | at }
  source to at
  begin at source-end < if at source-end over - text length starts? 0= else false then while 1 +to at repeat  at source - ;
: example-tag ( -- ) \ KBD in a session
  closing-tag if end-link  mark mark-strong invert and mark-quiet or to mark exit then
  examples? if source s" </kbd>" until-text to-typed example-part then
  mark mark-quiet invert and mark-strong or to mark ;
: example-line ( -- ) \ at the beginning of a line of code
  example-state code-examples <> examples? 0= or if exit then
  end-link  source  dup source-end over - 10 first-of  s" </pre>" until-text min
  dup if to-lines example-part else 2drop  still-open 0= if 0 to example-link then then ;
' example-line to line-word
: begin-examples ( -- )
  0 to example-link  false to still-open  no-examples to example-state
  s" session" class? if session-examples to example-state  mark mark-quiet or to mark then
  s" code" class? if code-examples to example-state  example-line then ;
: end-examples ( -- ) no-examples to example-state  0 to example-link ;

\ What is typed for an example, with a line end after each line
memory: typed-memory  0 value typed-count
: typed-char ( char -- ) typed-memory memory-at @ typed-count + c!  1 +to typed-count ;
: typed-line { text length -- }
  text length typed-memory memory-at @ typed-count + length plain-text +to typed-count  10 typed-char ;
: after-text { text length part size -- text length } \ what comes after this, or nothing
  begin length while text length part size starts? if text length size /string exit then text length 1 /string to length to text repeat
  text 0 ;
: part-before { text length part size | at -- length } \ how much comes before this
  begin at length < if text length at /string part size starts? 0= else false then while 1 +to at repeat at ;
: typed-example { n | entry text length size -- text length }
  n web-link to entry  entry link-text @ to text  entry link-length @ to length
  length 2* 16 + typed-memory need-memory drop  0 to typed-count
  begin length while
    entry link-kind @ to-typed = if
      text length s" </kbd>" part-before to size  text size typed-line
      text length size /string s" <kbd>" after-text
    else
      text length 10 first-of to size  text size typed-line  text length size 1+ length min /string
    then to length to text
  repeat
  typed-memory memory-at @ typed-count ;
