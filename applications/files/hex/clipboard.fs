\ Copying and pasting bytes. The clipboard has texts, and all applications share it. So on the side of the numbers, it gets
\ these as text, such as "4d 5a", and on the other side the characters. Pasting depends on the side in the same way.

: digit-of ( char -- n true | false ) \ in hexadecimal
  capital dup [char] 0 [char] 9 1+ within if [char] 0 - true exit then
  dup [char] A [char] F 1+ within if [char] A - 10 + true else drop false then ;
\ From a text to bytes, which need half as much room. Blanks and line ends do not matter, so "4d 5a" and "4d5a" are the same.
\ Returns -1 if it is not such a text. The bytes can begin where the text does.
: read-digits { text length to-place | digits place -- n | -1 }
  0 to digits
  length 0 ?do
    text i + c@ dup bl > 0= if drop else
      digit-of 0= if -1 exit then
      digits 2/ to-place + to place
      digits 1 and if place c@ 4 lshift or then  place c!  1 +to digits
    then
  loop
  digits 1 and if -1 else digits 2/ then ;

create number-digits 24 allot
: digit-char ( n -- char ) dup 10 < if [char] 0 else [char] a 10 - then + ;
: hex-text { n digits -- text length }
  digits 0 ?do  n 15 and digit-char  number-digits digits 1- i - + c!  n 4 rshift to n  loop
  number-digits digits ;

memory: clip-copy                        \ of what goes to the clipboard or comes from it
: as-numbers { offset length | place -- text length } \ 16 in a line
  length 3 * clip-copy need-memory to place
  length 0 ?do
    offset i + hx-at c@ 2 hex-text  place i 3 * + swap move
    i 1+ hx-columns mod if bl else 10 then  place i 3 * + 2 + c!
  loop
  place length 3 * 1- ;                  \ nothing after the last one
: (copy-bytes) ( -- )
  hx-length 0= abort" there is nothing to copy"  selection { offset length }
  hx-text? if
    offset hx-at length 0 count-char abort" these bytes are no text; copy them as numbers"
    offset hx-at length
  else offset length as-numbers then clip!
  s" copied " doc-status place-text  length n>text doc-status append-text
  length 1 = if s"  byte" else s"  bytes" then doc-status append-text ;
: copy-bytes ( -- ) ['] (copy-bytes) catch if say-error then ;

\ What is pasted replaces as many bytes as it has, from the first one that is selected. If the rest of the file is shorter,
\ nothing changes.
: (paste-bytes) { | place length -- }
  clip-size 1 max clip-copy need-memory to place
  place clip-size clip@ to length
  hx-text? 0= if
    place length place read-digits to length
    length 0< abort" the clipboard has no hexadecimal numbers"
  then
  length 0= abort" the clipboard is empty"
  selection drop length + hx-length > abort" that is too long for the rest of the file"
  place length selection drop put-bytes ;
: paste-bytes ( -- ) ['] (paste-bytes) catch if say-error then ;
