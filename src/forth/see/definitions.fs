\ SEE shows how a word is defined, as text that would define it again.
\
\ A definition in Forth is a list of words with jumps between them. IF, BEGIN and
\ the like are gone, so SEE works out where they must have been. Machine code is
\ disassembled to the syntax that CODE accepts. Comments cannot be recovered.
\
\ This file is about definitions in Forth. The others of this folder continue it.

\ It needs the lists of the assembler, so its words are inside of those.
wordlist see-words

\ ---- The text is collected in a buffer first.

65536 constant max-see
create see-buffer max-see allot
0 value see-length
0 value last-line                        \ where in the buffer the line begins
: see-text ( -- text length ) see-buffer see-length ;
: clear-text ( -- ) 0 to see-length 0 to last-line ;
: out ( text length -- )
  dup see-length + max-see > abort" this word is too long to show"
  tuck see-text + swap move  +to see-length ;
: out-char ( char -- )
  see-length max-see >= abort" this word is too long to show"
  see-text + c!  1 +to see-length ;
: out-line ( -- ) 10 out-char  see-length to last-line ;
: column ( -- n ) see-length last-line - ;
: out-spaces ( n -- ) 0 max 0 ?do bl out-char loop ;

\ ---- Words. See struct word in internal.h.

16 offset: >does                         \ what is after DOES>, or the length of the body
: immediate? ( xt -- flag ) word-flags 1 and 0<> ;

\ What WORD-KIND returns
0 constant kind-built-in   1 constant kind-code      2 constant kind-forth
3 constant kind-constant   4 constant kind-created   5 constant kind-does
6 constant kind-c          7 constant kind-wordlist

\ Goes through the words of all wordlists, whether they are in use or not. Each
\ word starts with a link to the one before it.
0 value walked-list
: skip-empty ( xt | 0 -- xt | 0 ) \ to the next list, at the end of one
  begin dup 0= while
    drop walked-list next-wordlist dup to walked-list
    dup 0= if exit then @
  repeat ;
: first-word ( -- xt ) 0 to walked-list 0 skip-empty ;
: next-word ( xt -- xt | 0 ) @ skip-empty ;

: out-flags ( xt -- )
  dup immediate? if s"  immediate" out then
  word-flags 2 and if s"  compile-only" out then ;

\ ---- Definitions in Forth. An item is a word in the list and what belongs to it:
\ a number, the target of a jump, or a text.

' (literal) constant x-literal   ' (s") constant x-text
' branch constant x-branch       ' 0branch constant x-0branch
' (do) constant x-do             ' (?do) constant x-?do
' (loop) constant x-loop         ' (+loop) constant x-+loop
' unloop constant x-unloop       ' (does>) constant x-does
' type constant x-type           ' error constant x-error
' over constant x-over           ' = constant x-=
' drop constant x-drop
' (locals) constant x-locals      ' (local) constant x-local
' (to-local) constant x-to-local ' (+to-local) constant x-+to-local
' (exit-locals) constant x-exit  ' (drop-locals) constant x-drop-locals
' compile, constant x-compile,   ' ! constant x-!    ' +! constant x-+!

0 value items-start  0 value items-end
: item-size ( item -- n )
  dup @ case
    x-text of cell+ @ 23 + -8 and endof
    x-locals of 12 + l@ 16 + endof       \ see struct locals in locals.c
    x-literal of drop 16 endof  x-branch of drop 16 endof  x-0branch  of drop 16 endof
    x-?do     of drop 16 endof  x-loop   of drop 16 endof  x-+loop    of drop 16 endof
    x-local   of drop 16 endof  x-to-local of drop 16 endof  x-+to-local of drop 16 endof
    nip 8 swap
  endcase ;
: next-item ( item -- item ) dup item-size + ;

\ For each cell: 1 if an item starts there, plus 2 if something jumps to it
16384 constant max-cells
create item-map max-cells allot
: item-flags ( address -- address ) items-start - 8 / item-map + ;
: in-items? ( address -- flag ) items-start items-end within ;
: item? ( address -- flag ) dup in-items? if item-flags c@ 1 and 0<> else drop false then ;
: item-is? ( address xt -- flag )
  over item? if swap @ = else 2drop false then ;

: target ( item -- address ) cell+ @ ;
: jump? ( item -- flag ) @ dup x-branch = swap x-0branch = or ;
: forward? ( item -- flag ) dup target u< ;
: forward-if? ( item -- flag )
  dup @ x-0branch = if forward? else drop false then ;
: loop-end? ( address -- flag ) dup x-loop item-is? swap x-+loop item-is? or ;

\ LEAVE is UNLOOP and a jump to just after the loop.
: leave? ( unloop-item -- flag )
  dup cell+ x-branch item-is? 0= if drop false exit then
  dup cell+ target 16 -                              \ item loop
  dup loop-end? if target swap u> 0= else 2drop false then ;
: leave-jump? ( branch-item -- flag )
  8 - dup x-unloop item-is? if leave? else drop false then ;

\ An IF or WHILE does not need a THEN of its own if it jumps to just after an
\ ELSE or REPEAT. If more than one does, that goes with the last of them.
: later-if? ( item end -- flag ) \ is there one with the same target?
  over target >r swap next-item
  begin 2dup u> while
    dup forward-if? if dup target r@ = if r> drop 2drop true exit then then
    next-item
  repeat 2drop r> drop false ;
: taken? ( if-item -- flag )
  dup target 16 -                                    \ item end
  2dup u< 0= if 2drop false exit then
  dup x-branch item-is? 0= if 2drop false exit then
  dup leave-jump? if 2drop false exit then
  dup forward? 0= if 2dup target u< if 2drop false exit then then
  later-if? 0= ;

\ An IF that jumps out of a BEGIN loop has to be a WHILE.
: while? ( if-item -- flag )
  dup next-item begin dup items-end u< while         \ item other
    dup jump? if dup forward? 0= if
      2dup target u< 0= if 2dup swap target u< if 2drop true exit then then
    then then next-item
  repeat 2drop false ;

: repeat? ( branch-item -- flag ) \ or else AGAIN
  items-start begin 2dup u> while
    dup forward-if? if
      2dup target 16 - = if dup taken? if 2drop true exit then then
    then next-item
  repeat 2drop false ;

: targeted? ( address -- flag )
  dup in-items? if item-flags c@ 2 and 0<> else drop false then ;
: map-items ( -- )
  items-end items-start - 8 / max-cells > abort" this word is too long to show"
  item-map max-cells erase
  items-start begin dup items-end u< while
    dup item-flags dup c@ 1 or swap c!
    dup jump? if dup target in-items? if
      dup target item-flags dup c@ 2 or swap c! then then
    next-item
  repeat drop ;
\ Whether an item is a certain word, and always follows the one before it.
: follows? ( address xt -- flag )
  over targeted? if 2drop false else item-is? then ;

\ ABORT" is IF, a text, ERROR and THEN.
: abort? ( if-item -- flag )
  dup 16 + x-text follows? 0= if drop false exit then
  dup 16 + next-item                                 \ item error-item
  dup x-error follows? if cell+ swap target = else 2drop false then ;

\ OF is OVER = IF DROP. ENDOF is ELSE, and ENDCASE is DROP and a THEN for each
\ ENDOF. So all of a CASE jump to one address, its end.
: of-else ( over-item -- item ) 16 + target 16 - ;
: maybe-of-end ( item -- address | 0 ) \ if it looks like an OF
  dup x-over item-is? 0= if drop 0 exit then
  dup 8 + x-= follows?  over 16 + x-0branch follows? and
  over 32 + x-drop follows? and 0= if drop 0 exit then
  dup 16 + forward? 0= if drop 0 exit then
  of-else dup x-branch item-is? 0= if drop 0 exit then
  dup forward? 0= if drop 0 exit then
  target dup 8 - x-drop item-is? 0= if drop 0 then ;
\ TAKEN? is slow, so it comes last.
: of-end ( item -- address | 0 ) \ if it can be an OF
  dup maybe-of-end dup if swap 16 + taken? 0= if drop 0 then else nip then ;
: first-of ( end -- item | 0 )
  items-start begin 2dup u> while
    dup maybe-of-end 2 pick = if dup of-end if nip exit then then
    next-item
  repeat 2drop 0 ;
: of-with-else ( branch-item -- item | 0 )
  items-start begin 2dup u> while
    dup maybe-of-end if dup of-else 2 pick = if
      dup of-end if nip exit then then then
    next-item
  repeat 2drop 0 ;
\ It is no CASE if there is another jump to its end from inside.
: ends-case? ( address -- flag )
  dup first-of dup 0= if nip exit then               \ end item
  begin 2dup u> while
    dup jump? if 2dup target = if
      dup @ x-branch = if dup of-with-else else dup taken? then
      0= if 2drop false exit then
    then then next-item
  repeat 2drop true ;
\ Each part of a long CASE asks this about the same address, so keep the answer.
0 value asked-end  false value asked-answer
: case-end? ( address -- flag )
  dup asked-end <> if dup to asked-end  dup ends-case? to asked-answer then
  drop asked-answer ;
: of? ( item -- flag ) of-end dup if case-end? then ;
: endof? ( branch-item -- flag )
  dup target 8 - x-drop item-is? 0= if drop false exit then
  of-with-else dup if of? then ;
: first-of? ( item -- flag ) dup of? if dup of-end first-of = else drop false then ;

: thens-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  0 items-start begin dup items-end u< while         \ address n item
    dup jump? if dup forward? if dup target 3 pick = if
      dup @ x-0branch = if dup taken? over abort? or else
      dup leave-jump? over endof? or then
      0= if swap 1+ swap then
    then then then next-item
  repeat drop nip ;
: begins-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  0 items-start begin dup items-end u< while
    dup jump? if dup forward? 0= if dup target 3 pick = if
      swap 1+ swap
    then then then next-item
  repeat drop nip ;

\ Layout: a short definition fits in one line. Others get a line for each part.
64 constant see-width
false value several-lines
0 value depth-of-lines
false value new-line-due

: start-token ( length -- )
  several-lines if
    column + 1+ see-width > new-line-due or if
      out-line depth-of-lines 2* out-spaces
    else bl out-char then
    false to new-line-due
  else drop bl out-char then ;
: out-token ( text length -- ) dup start-token out ;
: out-opening ( text length -- )
  out-token 1 +to depth-of-lines true to new-line-due ;
: out-closing ( text length -- )
  -1 +to depth-of-lines true to new-line-due out-token true to new-line-due ;
: out-name ( xt text length -- ) \ a word that takes the name of another
  dup 3 pick word-name nip + 1+ start-token  out bl out-char word-name out ;
: out-quote ( -- ) [char] " out-char ;
: out-quoted ( text length text length -- ) \ and one that takes a text, like S"
  dup 3 pick + 3 + start-token out out-quote bl out-char out out-quote ;

: item-text ( text-item -- text length ) cell+ dup cell+ swap @ ;
: show-text ( item -- item )
  dup item-text  2 pick next-item x-type follows? if
    s" ." out-quoted next-item
  else s" s" out-quoted then next-item ;

: constant-of ( address -- xt | 0 ) \ if it is where a constant is kept
  0 >body - dup word-exists? if
    dup word-kind kind-constant = 0= if drop 0 then
  else drop 0 then ;
: show-literal ( item -- item )
  dup target over next-item                          \ item n next
  over word-exists? if
    dup x-compile, follows? 2 pick immediate? 0= and if
      swap s" postpone" out-name nip next-item exit
    then
    swap s" [']" out-name nip exit
  then
  over constant-of if
    dup x-! follows? if
      swap constant-of s" to" out-name nip next-item exit then
    dup x-+! follows? if
      swap constant-of s" +to" out-name nip next-item exit then
  then
  swap n>text out-token nip ;

: constant-item? ( address -- flag )
  dup item? if @ word-kind kind-constant = else drop false then ;
\ CASE leaves no trace. It is shown before the number in front of the first OF.
: case-value? ( item -- flag )
  dup x-literal item-is? over constant-item? or if
    next-item dup targeted? 0= swap first-of? and
  else drop false then ;
: after-value? ( of-item -- flag )
  dup targeted? if drop false exit then
  dup 16 - x-literal item-is? swap 8 - constant-item? or ;

\ The names of values are after the word that takes these from the stack. Other words only
\ have the distance to the value: 8 bytes for the first one, 16 for the second.
0 value names-item                       \ where the names are
: value-names ( -- text length ) names-item 16 + names-item 10 + w@ ;
: value-name ( item -- text length )
  { item | nth -- }  item target negate 8 / to nth
  value-names begin
    next-name 2dup s" |" text= 0= if -1 +to nth then
  nth while 2drop repeat 2swap 2drop ;
: show-names ( item -- )
  to names-item  s" {" out-token
  value-names begin next-name dup while out-token repeat 2drop 2drop  s" }" out-token
  true to new-line-due ;
: out-value ( item text length -- ) \ TO and +TO with the name of a value
  { item text length -- }
  item value-name nip length + 1+ start-token
  text length out  bl out-char  item value-name out ;

0 value seen                             \ the word that SEE is about
: show-item ( item -- item )
  dup thens-at  0 ?do s" then" out-closing loop
  dup begins-at 0 ?do s" begin" out-opening loop
  dup case-value? if s" case" out-opening then
  dup of? if
    dup first-of? if dup after-value? 0= if s" case" out-opening then then
    s" of" out-opening 40 + exit
  then
  dup @ case
    x-literal of show-literal exit endof
    x-text    of show-text exit endof
    x-0branch of
      dup abort? if
        16 + dup item-text s" abort" out-quoted next-item next-item exit then
      dup forward? 0= if s" until" out-closing else
      dup while? if s" while" out-token true to new-line-due
      else s" if" out-opening then then
    endof
    x-branch of
      dup forward? if
        dup endof? if s" endof" out-closing else
        s" else" out-closing 1 +to depth-of-lines then else
      dup repeat? if s" repeat" else s" again" then out-closing then
    endof
    x-drop of
      dup next-item case-end? if s" endcase" out-closing else s" drop" out-token then
    endof
    x-do of s" do" out-opening endof
    x-?do of s" ?do" out-opening endof
    x-loop of s" loop" out-closing endof
    x-+loop of s" +loop" out-closing endof
    x-locals of dup show-names endof
    x-local of dup value-name out-token endof
    x-to-local of dup s" to" out-value endof
    x-+to-local of dup s" +to" out-value endof
    x-exit of s" exit" out-token endof
    x-drop-locals of endof               \ DOES> compiles it
    x-does of true to new-line-due s" does>" out-token endof
    x-unloop of
      dup leave? if s" leave" out-token next-item else s" unloop" out-token then
    endof
    seen of s" recurse" out-token endof
    dup immediate? if dup s" postpone" out-name else dup word-name out-token then
  endcase next-item ;

\ Shows the items up to the EXIT that ; put at the end.
: show-items ( -- )
  map-items
  1 to depth-of-lines  several-lines to new-line-due
  items-start begin dup items-end 8 - u< while show-item repeat
  dup thens-at  0 ?do s" then" out-closing loop
  begins-at 0 ?do s" begin" out-opening loop
  false to new-line-due s" ;" out-token ;

: body-end ( xt -- address ) dup >body swap >does @ + ;
: definition-text ( xt -- )
  dup to seen  dup >body to items-start  dup body-end to items-end
  0 to asked-end
  clear-text  [char] : out-char bl out-char dup word-name out
  show-items out-flags ;
: see-forth ( xt -- )
  false to several-lines dup definition-text
  see-length see-width > if true to several-lines definition-text else drop then ;

\ Words made with a word that uses DOES>. That contains the code they run.
: maker ( address -- xt | 0 )
  first-word begin dup while
    dup word-kind kind-forth = if
      2dup dup >body swap body-end within if nip exit then
    then next-word
  repeat nip ;
: out-hex ( n -- ) base @ >r hex n>text s" 0x" out out r> base ! ;
: see-does ( xt -- )
  0 to seen clear-text
  dup >does @ dup maker                               \ xt code maker
  s" \ " out 2 pick word-name out s"  was made with " out dup word-name out
  s" . Its data is at " out 2 pick >body out-hex s" . It runs:" out
  body-end to items-end to items-start  0 to asked-end
  true to several-lines show-items out-flags ;
