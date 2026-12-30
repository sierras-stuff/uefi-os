\ SEE shows how a word is defined, as text that would define it again.
\
\ A definition in Forth is a list of words with jumps between them. IF, BEGIN and similar words are
\ gone, so SEE works out where they must have been. Machine code is disassembled to the syntax that
\ CODE accepts. Comments cannot be recovered.
\
\ This file is about definitions in Forth. The others of this folder continue it.

\ It needs the lists of the assembler, so its words are inside of those.
asm-words wordlist see-words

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
64 constant operand-flag                 \ of words that use the next cell of a definition
: immediate? ( xt -- flag ) word-flags 1 and 0<> ;

\ What WORD-KIND returns (see system/word-kinds.fs)
0 enum: kind-built-in kind-code kind-forth kind-constant kind-created
5 enum: kind-does kind-c kind-wordlist kind-offset kind-part kind-table
11 enum: kind-procedure kind-function kind-test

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
  dup @ word-flags operand-flag and 0= if drop 8 exit then
  dup @ case
    x-text of cell+ @ 23 + -8 and endof
    x-locals of 12 + l@ 16 + endof       \ see struct locals in locals.c
    2drop 16 0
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
: later-if? { item end | goal -- flag } \ is there one with the same target?
  item target to goal
  begin item next-item to item  item end u< while
    item forward-if? if item target goal = if true exit then then
  repeat false ;
: taken? { item | end -- flag }
  item target 16 - to end
  item end u< 0= if false exit then
  end x-branch item-is? 0= if false exit then
  end leave-jump? if false exit then
  end forward? 0= if item end target u< if false exit then then
  item end later-if? 0= ;

\ An IF that jumps out of a BEGIN loop has to be a WHILE.
: while? { item | other -- flag }
  item next-item to other
  begin other items-end u< while
    other jump? if other forward? 0= if
      item other target u< 0=  other item target u< and if true exit then
    then then other next-item to other
  repeat false ;

: repeat? { branch | item -- flag } \ or else AGAIN
  items-start to item
  begin item branch u< while
    item forward-if? if
      item target 16 - branch = if item taken? if true exit then then
    then item next-item to item
  repeat false ;

: targeted? ( address -- flag )
  dup in-items? if item-flags c@ 2 and 0<> else drop false then ;
: set-item-flag ( flag address -- ) item-flags dup c@ rot or swap c! ;
: map-items ( -- )
  { | item }
  items-end items-start - 8 / max-cells > abort" this word is too long to show"
  item-map max-cells erase
  items-start to item
  begin item items-end u< while
    1 item set-item-flag
    item jump? if item target in-items? if 2 item target set-item-flag then then
    item next-item to item
  repeat ;
\ Whether an item is a certain word, and always follows the one before it.
: follows? ( address xt -- flag )
  over targeted? if 2drop false else item-is? then ;

\ ABORT" is IF, a text, ERROR and THEN.
: abort? ( if-item -- flag )
  dup 16 + x-text follows? 0= if drop false exit then
  { item | error }
  item 16 + next-item to error
  error x-error follows?  item target error cell+ = and ;

\ OF is OVER = IF DROP. ENDOF is ELSE, and ENDCASE is DROP and a THEN for each
\ ENDOF. So all of a CASE jump to one address, its end.
: of-else ( over-item -- item ) 16 + target 16 - ;
: maybe-of-end ( item -- address | 0 ) \ if it looks like an OF
  dup x-over item-is? 0= if drop 0 exit then
  { item | end }
  item 8 + x-= follows?  item 16 + x-0branch follows? and
  item 32 + x-drop follows? and 0= if 0 exit then
  item 16 + forward? 0= if 0 exit then
  item of-else to end
  end x-branch item-is? 0= if 0 exit then
  end forward? 0= if 0 exit then
  end target to end
  end 8 - x-drop item-is? if end else 0 then ;
\ TAKEN? is slow, so it comes last.
: of-end ( item -- address | 0 ) \ if it can be an OF
  dup maybe-of-end dup if swap 16 + taken? 0= if drop 0 then else nip then ;
: first-of-case { end | item -- item | 0 }
  items-start to item
  begin item end u< while
    item maybe-of-end end = if item of-end if item exit then then
    item next-item to item
  repeat 0 ;
: of-with-else { branch | item -- item | 0 }
  items-start to item
  begin item branch u< while
    item maybe-of-end if item of-else branch = if
      item of-end if item exit then then then
    item next-item to item
  repeat 0 ;
\ It is no CASE if there is another jump to its end from inside.
: ends-case? { end | item -- flag }
  end first-of-case to item
  item 0= if false exit then
  begin item end u< while
    item jump? if item target end = if
      item @ x-branch = if item of-with-else else item taken? then
      0= if false exit then
    then then item next-item to item
  repeat true ;
\ Each part of a long CASE asks this about the same address, so keep the answer.
0 value asked-end  false value asked-answer
: case-end? ( address -- flag )
  dup asked-end <> if dup to asked-end  dup ends-case? to asked-answer then
  drop asked-answer ;
: of? ( item -- flag ) of-end dup if case-end? then ;
: endof? ( branch-item -- flag )
  dup target 8 - x-drop item-is? 0= if drop false exit then
  of-with-else dup if of? then ;
: first-of-case? ( item -- flag ) dup of? if dup of-end first-of-case = else drop false then ;

: thens-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  { address | n item }
  items-start to item
  begin item items-end u< while
    item jump? if item forward? if item target address = if
      item @ x-0branch = if item taken? item abort? or
      else item leave-jump? item endof? or then
      0= if 1 +to n then
    then then then item next-item to item
  repeat n ;
: begins-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  { address | n item }
  items-start to item
  begin item items-end u< while
    item jump? if item forward? 0= if item target address = if 1 +to n then then then
    item next-item to item
  repeat n ;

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
: out-name { xt text length -- } \ a word that takes the name of another
  xt word-name nip length + 1+ start-token  text length out  bl out-char  xt word-name out ;
: out-quote ( -- ) [char] " out-char ;
: out-quoted { quoted size name length -- } \ and one that takes a text, like S"
  size length + 3 + start-token
  name length out out-quote  bl out-char  quoted size out out-quote ;

: item-text ( text-item -- text length ) cell+ dup cell+ swap @ ;
: show-text ( item -- item )
  dup item-text  2 pick next-item x-type follows? if
    s" ." out-quoted next-item
  else s" s" out-quoted then next-item ;

: constant-of ( address -- xt | 0 ) \ if it is where a constant is kept
  0 >body - dup word-exists? if
    dup word-kind kind-constant = 0= if drop 0 then
  else drop 0 then ;
: show-literal { item | n next -- item }
  item target to n  item next-item to next
  n word-exists? if
    next x-compile, follows?  n immediate? 0= and if
      n s" postpone" out-name  next next-item exit then
    n s" [']" out-name  next exit
  then
  n constant-of if
    next x-! follows? if n constant-of s" to" out-name  next next-item exit then
    next x-+! follows? if n constant-of s" +to" out-name  next next-item exit then
  then
  n n>text out-token  next ;

: constant-item? ( address -- flag )
  dup item? if @ word-kind kind-constant = else drop false then ;
\ CASE compiles nothing. It is shown before the number in front of the first OF.
: case-value? ( item -- flag )
  dup x-literal item-is? over constant-item? or if
    next-item dup targeted? 0= swap first-of-case? and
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
: show-item { item -- item }
  item thens-at  0 ?do s" then" out-closing loop
  item begins-at 0 ?do s" begin" out-opening loop
  item case-value? if s" case" out-opening then
  item of? if
    item first-of-case? if item after-value? 0= if s" case" out-opening then then
    s" of" out-opening  item 40 + exit
  then
  item @ case
    x-literal of item show-literal exit endof
    x-text    of item show-text exit endof
    x-0branch of
      item abort? if
        item 16 + item-text s" abort" out-quoted  item 16 + next-item next-item exit then
      item forward? 0= if s" until" out-closing else
      item while? if s" while" out-token true to new-line-due
      else s" if" out-opening then then
    endof
    x-branch of
      item forward? if
        item endof? if s" endof" out-closing else
        s" else" out-closing 1 +to depth-of-lines then else
      item repeat? if s" repeat" else s" again" then out-closing then
    endof
    x-drop of
      item next-item case-end? if s" endcase" out-closing else s" drop" out-token then
    endof
    x-do of s" do" out-opening endof
    x-?do of s" ?do" out-opening endof
    x-loop of s" loop" out-closing endof
    x-+loop of s" +loop" out-closing endof
    x-locals of item show-names endof
    x-local of item value-name out-token endof
    x-to-local of item s" to" out-value endof
    x-+to-local of item s" +to" out-value endof
    x-exit of s" exit" out-token endof
    x-drop-locals of endof               \ DOES> compiles it
    x-does of true to new-line-due s" does>" out-token endof
    x-unloop of
      item leave? if s" leave" out-token  item next-item to item else s" unloop" out-token then
    endof
    seen of s" recurse" out-token endof
    dup immediate? if dup s" postpone" out-name else dup word-name out-token then
  endcase  item next-item ;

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
: maker { address | xt -- xt | 0 }
  first-word to xt
  begin xt while
    xt word-kind kind-forth = if
      address xt >body xt body-end within if xt exit then
    then xt next-word to xt
  repeat 0 ;
: out-hex ( n -- ) base @ >r hex n>text s" 0x" out out r> base ! ;
: see-does { xt | code -- }
  0 to seen clear-text
  xt >does @ to code
  s" \ " out xt word-name out  s"  was made with " out code maker word-name out
  s" . Its data is at " out xt >body out-hex  s" . It runs:" out
  code to items-start  code maker body-end to items-end  0 to asked-end
  true to several-lines show-items  xt out-flags ;
