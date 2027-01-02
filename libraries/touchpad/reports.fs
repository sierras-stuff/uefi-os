\ What the reports of a touchpad contain. Microsoft has defined how a "precision touchpad" has to describe itself, and nearly
\ all touchpads follow that. After the start, they act as a mouse, until the system asks for the fingers.

$0d $05 usage-of constant touchpad-device
$0d $0e usage-of constant touchpad-settings
$01 $02 usage-of constant mouse-device
$01 constant desktop-page  $09 constant button-page  $0d constant digitizer-page

\ The fields of each finger that fits into a report. Those that are missing are 0.
structure
  cell: slot-x  cell: slot-y
  cell: slot-touches                     \ whether the finger touches the pad
  cell: slot-sure                        \ 0 if it is more likely a palm
  cell: slot-number                      \ stays the same as long as it touches
end-structure slot-size
5 slot-size table: nth-slot
0 value slot-count
0 value count-field                      \ how many fingers there are
0 value pad-button                       \ of the pad itself
0 value left-button  0 value right-button        \ next to it, which some touchpads have
0 value mode-field                       \ in which form it reports
0 value pad-wide  0 value pad-high  0 value pad-left  0 value pad-top

: pad-input ( page usage -- field | 0 ) >r >r input-field r> r> touchpad-device find-field ;
: in-group { page usage group | n -- field | 0 }
  0 to n
  begin n input-field page usage touchpad-device next-field to n  n 0< 0= while
    n nth-field field-group @ group = if n nth-field exit then  1 +to n
  repeat 0 ;
: add-slot { x-field | slot group -- }
  slot-count ['] nth-slot need-entry to slot  x-field field-group @ to group
  x-field slot slot-x !  desktop-page $31 group in-group slot slot-y !
  digitizer-page $42 group in-group slot slot-touches !  digitizer-page $47 group in-group slot slot-sure !
  digitizer-page $51 group in-group slot slot-number !
  slot slot-y @ 0<> slot slot-touches @ 0<> and if 1 +to slot-count then ;
: find-slots { | n -- }
  0 to slot-count  0 to n
  begin n input-field desktop-page $30 touchpad-device next-field to n  n 0< 0= while
    n nth-field add-slot  1 +to n
  repeat ;
: span ( field -- n ) dup field-most @ swap field-least @ - 1 max ;
\ After PARSE-REPORTS. Returns whether this is a touchpad that reports fingers.
: find-touchpad ( -- flag )
  find-slots  digitizer-page $54 pad-input to count-field
  button-page 1 pad-input to pad-button  button-page 2 pad-input to left-button  button-page 3 pad-input to right-button
  feature-field digitizer-page $52 touchpad-settings find-field to mode-field
  slot-count 0= if false exit then
  0 nth-slot slot-x @ dup span to pad-wide  field-least @ to pad-left
  0 nth-slot slot-y @ dup span to pad-high  field-least @ to pad-top
  true ;

\ The report that turns the fingers on: its number, and its contents without that number.
3 constant report-fingers
64 buffer: mode-report
: make-mode-report { | bytes start -- report text length | 0 0 0 }
  mode-field 0= if 0 0 0 exit then
  feature-field mode-field field-report @ bytes-of-report 64 min to bytes  mode-field field-start @ to start
  mode-report 64 erase
  start 8 / 2 + bytes > start 7 and 0<> and  start 8 / bytes < 0= or if 0 0 0 exit then
  report-fingers start 7 and lshift  dup mode-report start 8 / + c!
  8 rshift ?dup if mode-report start 8 / + 1+ c! then
  mode-field field-report @ mode-report bytes ;

export find-touchpad make-mode-report pad-wide pad-high slot-count
