\ Tab in the Forth window completes the name of a word, or the argument of a command.
\
\ What can be an argument is known to a completer, a word that calls OFFER with each possible text:
\
\   : offer-colours ( -- ) s" red" offer  s" green" offer ;
\   ' offer-colours 1 completes paint
\
\ The task of the desktop runs it, so it must not take long. It can offer everything, as OFFER leaves out what does not
\ begin like the argument. Names of words are found as the first task would find them, as that runs the line.

\ ---- Which completer a command has

8 constant most-arguments
48 constant max-completers
structure
  cell: completed-word
  cell: word-completer
  cell: word-arguments                   \ how many arguments it is for
end-structure completer-size
max-completers completer-size table: nth-completer
0 value completer-count

: completer-of { word -- completer | 0 }
  completer-count 0 ?do i nth-completer completed-word @ word = if i nth-completer exit then loop 0 ;
: remove-completer ( n -- )
  -1 +to completer-count
  completer-count nth-completer swap nth-completer completer-size move
  completer-count nth-completer completer-size erase ;     \ so that FORGET can free its words
: remove-completers { word | n -- } \ also that of an older version of the word
  completer-count to n
  begin n while
    -1 +to n  word n nth-completer completed-word @ replaces? if n remove-completer then
  repeat ;
: add-completer ( xt count word -- ) \ A count of 0 only removes the completer.
  alone { xt count word }
  count 0 most-arguments 1+ within 0= abort" a completer is for at most 8 arguments"
  word remove-completers
  part-of-program
  count 0= if exit then
  completer-count max-completers = abort" there are too many completers"
  word completer-count nth-completer completed-word !
  xt completer-count nth-completer word-completer !
  count completer-count nth-completer word-arguments !  1 +to completer-count ;
: completes ( xt count "name" -- ) ' add-completer ;

\ ---- The arguments in a line

\ What TAKE-TOKEN has found. An argument with blanks is in quotes, which do not count.
0 value token  0 value token-length
false value token-quoted?
false value token-complete?              \ whether something follows, if only a space
: take-token { text length quotes? -- text length } \ returns the rest
  begin length if text c@ bl <= else false then while 1 +to text -1 +to length repeat
  quotes? length 0<> and if text c@ [char] " = else false then to token-quoted?
  token-quoted? if 1 +to text -1 +to length then
  text to token  0 to token-length
  begin
    token-length length < if
      text token-length + c@  token-quoted? if [char] " <> else bl > then
    else false then
  while 1 +to token-length repeat
  token-length length < to token-complete?
  text length  token-length token-complete? 1 and +  /string ;

: find-for-line { name length | n list -- word | 0 }
  begin first-task n available-to dup to list while
    name length list find-in ?dup if exit then  1 +to n
  repeat 0 ;
: token-completer ( -- completer | 0 ) token token-length find-for-line dup if completer-of then ;

\ Goes through a line, and calls EACH ( text length n completer -- ) for each argument that is complete. The rest is in
\ TOKEN, and belongs to the completer that is returned. What follows a command directly is an argument, even if a
\ command has the same name. Other arguments can be left out, so there the next command can follow.
: scan-line { text length each | completer n new -- completer n }
  begin
    text length completer 0<> take-token to length to text
  token-complete? while
    completer 0<> n 0= and if 0 else token-completer then to new
    new if new to completer  0 to n else
      completer if
        token token-length n completer each execute
        1 +to n  n completer word-arguments @ = if 0 to completer  0 to n then
      then
    then
  repeat
  completer n ;

\ ---- For completers

0 value line-completer                   \ of the command in whose arguments the cursor is, or 0
0 value argument-number                  \ from 0
0 value argument-start  0 value argument-length  false value argument-quoted?
create arguments most-arguments 2* cells allot
: >argument ( n -- address ) 2* cells arguments + ;
: argument ( -- text length ) argument-start argument-length ;     \ as far as it has been typed
: earlier-argument ( n -- text length )
  dup argument-number u< if >argument dup @ swap cell+ @ else drop s" " then ;
: keep-argument { text length n completer -- } \ COMPLETER is not used here.
  completer drop  text n >argument !  length n >argument cell+ ! ;

\ What has been offered is listed if there is nothing to add. Without room, it only counts.
8192 constant offers-size
offers-size buffer: offers
0 value offers-used
0 value offered                          \ how many
create common-text 256 allot             \ the start that all have
false value more-follows?                \ whether the last one is only the first part of an argument

: same-start { one other length -- n } \ how many characters are the same
  length 0 ?do one i + c@ capital other i + c@ capital <> if i exit then loop length ;
: offered-before? { text length | at -- flag }
  begin at offers-used < while
    offers at + count text length text= if true exit then
    offers at + c@ 1+ +to at
  repeat false ;
: add-offer { text length more? -- }
  length 1 256 within 0=  length argument-length < or if exit then
  text argument-length argument text= 0= if exit then
  text length offered-before? if exit then
  offered 0= if text length common-text place-text else
    common-text 1+ text  common-text c@ length min  same-start common-text c!
  then
  more? to more-follows?  1 +to offered
  offers-used length + 1+ offers-size > if exit then
  text length offers offers-used + place-text  length 1+ +to offers-used ;
: offer      ( text length -- ) false add-offer ;
: offer-part ( text length -- ) true add-offer ;           \ No space follows it, as for a folder.

\ These call XT ( word -- ) for all words that WORDS would show.
: each-available { xt | n word -- }
  begin first-task n available-to dup to word while
    begin word @ dup to word while word internal? 0= if word xt execute then repeat
    1 +to n
  repeat ;
: offer-word ( word -- ) word-name offer ;
: offer-words ( -- ) argument-length if ['] offer-word each-available then ;
: offer-list ( word -- ) dup wordlist-name? if offer-word else drop then ;
: offer-wordlists ( -- ) ['] offer-list each-available ;

\ ---- Tab

60 constant max-shown                    \ These fit in the window.
0 value shown-columns
: has-blank? ( text length -- flag ) bl scan nip 0<> ;
: show-offer { text length | quotes columns -- } \ on the next line if it does not fit
  text length has-blank? 1 and to quotes
  length quotes 2* + to columns
  shown-columns columns + 1+ transcript-width > if cr 0 to shown-columns then
  shown-columns if space 1 +to shown-columns then  columns +to shown-columns
  quotes if [char] " emit then  text length type  quotes if [char] " emit then ;
: show-offers { | at shown -- }
  0 to shown-columns
  begin at offers-used <  shown max-shown < and while
    offers at + count show-offer  offers at + c@ 1+ +to at  1 +to shown
  repeat
  offered shown > if cr ." and " offered shown - . ." more" then  cr ;

: pass-or-insert { char -- } \ goes behind the character if it is there already
  field-rest if field-at c@ char = else false then
  if 1 field-cursor +! else char insert-char then ;
: insert-text ( text length -- ) bounds ?do i c@ insert-char loop ;
\ Replaces what was typed by what is common to all, also because of capitals.
: insert-common { | quotes? typed -- added? }
  common-text count has-blank? argument-quoted? or to quotes?
  argument-length argument-quoted? 1 and + to typed
  field-length @ typed - common-text c@ + 3 + field @ > if false exit then
  typed negate field-cursor +!  typed 0 ?do delete-char loop
  quotes? if [char] " insert-char then  common-text count insert-text
  offered 1 =  more-follows? 0= and if
    quotes? if [char] " pass-or-insert then  bl pass-or-insert
  then
  common-text c@ argument-length >  quotes? argument-quoted? <> or ;

: run-completer ( -- )
  line-completer if line-completer word-completer @ else ['] offer-words then execute ;
: complete-name ( -- printed? ) \ in FIELD, before the cursor
  alone  0 to offered  0 to offers-used
  field-start field-cursor @ ['] keep-argument scan-line to argument-number to line-completer
  token to argument-start  token-length to argument-length  token-quoted? to argument-quoted?
  ['] run-completer catch if true exit then                \ That has shown the error.
  offered 0= if false exit then
  insert-common 0=  offered 1 > and  dup if show-offers then ;

export completes offer offer-part offered offer-words offer-wordlists argument argument-number earlier-argument
