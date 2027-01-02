\ Settings with a few choices, such as the theme, which is "light" or "dark". Each is a value with the number of the choice. In
\ settings.txt, it has a line such as "theme=dark" if it is not as usual (settings.fs). At the prompt, CHOOSE changes one, and the settings
\ program shows each as a drop-down list.
\
\   0 value theme-choice
\   ' theme-choice ' use-colours option: theme light dark
\
\ The second word runs after a change. The choice at the time of the definition is the usual one.

0 enum: as-before not-saved saved        \ whether settings.txt has all settings
as-before value settings-state

structure
  cell: option-place                     \ the address of the value
  cell: option-usual
  cell: option-word
  24 bytes: option-name
  128 bytes: option-choices              \ with blanks between them
end-structure option-size
16 option-size table: nth-option
0 value option-count
: option: ( value-word word "name" "choices" -- )
  option-count ['] nth-option need-entry { value-word word new }
  word new option-word !  value-word >body new option-place !  new option-place @ @ new option-usual !
  parse-name new option-name place-text  10 parse trim new option-choices place-text  1 +to option-count ;
: option-choice ( option -- n ) option-place @ @ ;

: nth-part { text length n | part size -- text length } \ of names with blanks between them, or empty
  n 1+ 0 ?do text length next-name to size to part to length to text loop  part size ;
: choice-name ( n option -- text length ) option-choices count rot nth-part ;
: count-choices { option | n -- n } begin n option choice-name nip while 1 +to n repeat n ;
: find-choice { name length option | n -- n | -1 }
  begin n option choice-name dup while name length text= if n exit then 1 +to n repeat 2drop -1 ;
: find-option { name length -- n | -1 }
  option-count 0 ?do i nth-option option-name count name length text= if i unloop exit then loop -1 ;

: set-option ( choice option -- ) dup >r option-place @ !  r> option-word @ execute  redraw-soon ;
: use-option { choice n -- }
  n 0 option-count within 0= abort" there is no such setting"
  choice 0 n nth-option count-choices within 0= abort" that setting has no such choice"
  choice n nth-option set-option  not-saved to settings-state ;
2 0 service use-option

: show-option { option -- }
  option option-name count type ." :"
  option count-choices 0 ?do
    space  i option option-choice = if [char] * emit then  i option choice-name type
  loop cr ;
\ CHOOSE THEME DARK. Without the choice, it shows which there are, and alone, it shows all settings.
: choose ( "name" "choice" -- )
  parse-name { name length | n }
  length 0= if cr option-count 0 ?do i nth-option show-option loop exit then
  name length find-option to n  n 0< abort" there is no such setting"
  parse-name dup 0= if 2drop cr n nth-option show-option exit then
  n nth-option find-choice n use-option ;

\ ---- Colours of windows

0 value theme-choice  0 value accent-choice
: nth-accent ( n -- colour )
  case
    0 of $3c6e9c endof  1 of $2b7f7a endof  2 of $3f7d45 endof  3 of $6d559e endof
    4 of $a3484a endof  5 of $a8622a endof  $5a6570 swap
  endcase ;
\ The colours between text and background are mixed, so that they fit any accent.
: use-colours { | accent -- }
  accent-choice nth-accent to accent  accent to title-colour
  theme-choice if
    $2a3037 to window-colour  $e4e6e8 to text-colour  $7c868f to edge-colour  $1c2126 to field-colour  $3d464f to button-colour
    accent $ffffff 45 mix-colours to accent-colour
    accent field-colour 45 mix-colours to hover-colour
    accent field-colour 20 mix-colours to pressed-colour
    accent field-colour 40 mix-colours to selection-colour
  else
    $e4e4e0 to window-colour  $202020 to text-colour  $707070 to edge-colour  $ffffff to field-colour  $cfcfca to button-colour
    accent to accent-colour
    accent field-colour 84 mix-colours to hover-colour
    accent field-colour 50 mix-colours to pressed-colour
    accent field-colour 65 mix-colours to selection-colour
  then ;
' theme-choice ' use-colours option: theme light dark
' accent-choice ' use-colours option: accent blue teal green purple red orange grey

\ ---- The mouse

2 value pointer-choice  0 value wheel-choice  0 value turn-choice  1 value click-choice
: use-pointer ( -- )
  pointer-choice case 0 of 40 endof 1 of 65 endof 2 of 100 endof 3 of 160 endof 250 swap endcase to pointer-percent ;
: use-wheel ( -- ) wheel-choice 1+  turn-choice if negate then  to wheel-factor ;
: use-click ( -- ) click-choice case 0 of 900 endof 1 of 500 endof 300 swap endcase to double-click-ms ;
' pointer-choice ' use-pointer option: pointer slowest slow normal fast fastest
' wheel-choice ' use-wheel option: wheel normal double triple
' turn-choice ' use-wheel option: wheel-direction normal reversed
' click-choice ' use-click option: double-click slow normal fast

\ ---- The clock in the menu bar (user/desktop/menu-bar.fs)

0 value clock-choice
: no-change ( -- ) ;
' clock-choice ' no-change option: clock off 24-hours 12-hours

\ Windows show the current choices.
publish theme-choice  publish accent-choice  publish pointer-choice  publish wheel-choice  publish turn-choice  publish click-choice
publish clock-choice  publish settings-state

export choose
