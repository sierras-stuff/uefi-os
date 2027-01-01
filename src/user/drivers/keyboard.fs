\ Keyboard with a US layout: turns the codes of keys into characters.
\
\ A key sends its code when it is pressed, and the code + 128 when it is released. $e0 comes before
\ the codes of keys that the first keyboards did not have.

$1d constant control-key
$e0 constant extended-code
128 constant released                    \ added to the code of a key

: keys: ( "characters" -- ) parse-name  here over allot  swap move ;
create plain-keys                        \ the characters by code, from 0
  0 c, 27 c, keys: 1234567890-=
  8 c,  9 c, keys: qwertyuiop[]
  10 c, 0 c, keys: asdfghjkl;'`
  0 c,       keys: \zxcvbnm,./
  0 c, char * c, 0 c, bl c,
here plain-keys - constant key-count
create shifted-keys
  0 c, 27 c, keys: !@#$%^&*()_+
  8 c,  9 c, keys: QWERTYUIOP{}
  10 c, 0 c, keys: ASDFGHJKL:"~
  0 c,       keys: |ZXCVBNM<>?
  0 c, char * c, 0 c, bl c,

\ The keys of the numeric keypad follow. With $e0, the same codes are keys that move or delete. They
\ send control characters, so those work over the serial port, too. Most have long done the same in
\ Unix command lines. Page Up, Page Down and Right differ, because Ctrl-V, Ctrl-Y and Ctrl-F are
\ needed to paste, redo and find. common/ui/fields.fs has names for them.
$47 constant keypad-start
create keypad-keys  keys: 789-456+1230.
here keypad-keys - constant keypad-count
: ctrl: ( "characters" -- ) \ a dot stands for a key without one
  parse-name bounds do i c@ dup [char] . = if drop 0 else $1f and then c, loop ;
create editing-keys  ctrl: APT.B.\.ENL.D
align

$1c constant enter-key       $35 constant slash-key
$2a constant left-shift-key  $36 constant right-shift-key  $3a constant caps-lock-key
128 constant shifted                     \ added to an editing key if Shift is held

variable left-shift   0 left-shift !     \ whether they are held
variable right-shift  0 right-shift !
variable control      0 control !
variable caps-lock    0 caps-lock !      \ whether it is on
variable extended     0 extended !       \ whether $e0 was the last code
: shift? ( -- flag ) left-shift @ right-shift @ or ;

: in-table ( code table count -- char | 0 ) >r over r> u< if + c@ else 2drop 0 then ;
: editing-key ( code -- char | 0 )
  keypad-start - editing-keys keypad-count in-table
  dup if shift? if shifted or then then ;
: letter? ( char -- flag ) capital [char] A [char] Z 1+ within ;
: with-modifiers ( char -- char )
  dup letter? 0= if exit then
  caps-lock @ if 32 xor then             \ swaps upper and lower case
  control @ if $1f and then ;
: character-key { key-code extended? -- char | 0 }
  key-code keypad-start - keypad-keys keypad-count in-table
  ?dup 0= if
    key-code  shift? extended? 0= and if shifted-keys else plain-keys then  key-count in-table
  then
  with-modifiers ;

: decode-key { key-code | extended? pressed? -- char | 0 }
  key-code extended-code = if true extended ! 0 exit then
  extended @ to extended?  false extended !
  key-code 128 < to pressed?  key-code 127 and to key-code
  key-code control-key = if pressed? control ! 0 exit then
  \ Of the keys with $e0, two on the keypad produce ordinary characters.
  extended? key-code enter-key <> and key-code slash-key <> and if
    pressed? if key-code editing-key else 0 then exit
  then
  key-code left-shift-key = if pressed? left-shift ! then
  key-code right-shift-key = if pressed? right-shift ! then
  pressed? 0= if 0 exit then
  key-code caps-lock-key = if caps-lock @ 0= caps-lock ! then
  key-code extended? character-key ;
: receive-key ( code -- ) decode-key ?dup if type-key then ;
