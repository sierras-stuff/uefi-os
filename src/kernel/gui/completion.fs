\ Tab in the Forth window completes the name of a word.
\
\ The task of the desktop does this, but the names are those that the first task would find, as that runs the line.

\ Capitals do not matter, as when a line is run.
: begins-with? { name length start size -- flag }
  length size < if false else name size start size text= then ;
: each-completion { start size xt | n word -- } \ calls XT ( word -- ) for each word that begins like this
  begin first-task n available-to dup to word while
    begin word @ dup to word while
      word internal? 0= if
        word word-name start size begins-with? if word xt execute then
      then
    repeat
    1 +to n
  repeat ;
: find-for-line { name length | n list -- word | 0 }
  begin first-task n available-to dup to list while
    name length list find-in ?dup if exit then  1 +to n
  repeat 0 ;

\ What all of them have in common
0 value common-name  0 value common-length     \ the start of the first one that was found
false value several?                     \ whether there are different names
: same-start { one other length -- n } \ how many characters are the same
  length 0 ?do one i + c@ capital other i + c@ capital <> if i exit then loop length ;
: compare-completion { word | name length -- }
  word word-name to length to name
  common-name 0= if name to common-name  length to common-length exit then
  length common-length =  name common-name length common-length min same-start length =  and if exit then
  true to several?
  common-name name length common-length min same-start to common-length ;

\ If there is nothing to add, all of them are listed. A word that another one hides is left out.
60 constant max-shown                    \ These fit in the window.
0 value shown  0 value shown-columns
: show-name ( text length -- ) \ on the next line if it does not fit
  dup 1+ shown-columns + transcript-width > if cr 0 to shown-columns then
  shown-columns if space 1 +to shown-columns then  dup +to shown-columns  type ;
: show-completion ( word -- )
  dup word-name find-for-line over <> if drop exit then
  shown max-shown < if dup word-name show-name then drop  1 +to shown ;
: show-completions ( start size -- )
  0 to shown  0 to shown-columns  ['] show-completion each-completion
  shown max-shown > if cr ." and " shown max-shown - . ." more" then  cr ;

: typed-name ( -- text length ) \ from the last space to the cursor, in FIELD
  field-at 0 begin over field-start > if over 1- c@ bl > else false then while 1+ swap 1- swap repeat ;
: end-name ( -- ) \ with a space, or after the one that is there
  field-rest if field-at c@ bl = else false then if 1 field-cursor +! else bl insert-char then ;
: complete-name ( -- listed? )
  alone typed-name { start size }
  size 0= if false exit then
  0 to common-name  false to several?
  start size ['] compare-completion each-completion
  common-name 0= if false exit then
  common-name start size move            \ with the capitals of the definition
  common-length size ?do common-name i + c@ insert-char loop
  several? 0= if end-name false exit then
  common-length size = dup if start size show-completions then ;
