\ A clock with hands. It is a small example of an application in a process of its own.

default-words ui-words internals gui-words internals
part clock-words

\ Angles are counted in seconds of half a day, so the hour hand needs no conversion.
43200 constant full-turn
full-turn 2/ constant half-turn

\ How far a line of this length goes to the side. 0 is straight up. For the angle x in a half turn h,
\ this is 16p / (5hh - 4p) with p = x(h - x), which is wrong by less than 2 of 1000.
: across { length angle | part -- n }
  angle full-turn mod to angle
  angle half-turn mod  dup half-turn swap - *  to part
  length 16 * part *  half-turn half-turn * 5 *  part 4 * -  /
  angle half-turn < 0= if negate then ;

960 60 260 292 window: clock-frame
110 constant face-radius
: centre ( -- x y ) origin-x 130 +  origin-y 130 + ;
: at-angle { angle length -- x y } \ a place on the screen
  centre  length angle full-turn 4 / + across -  swap length angle across +  swap ;

: disc { colour radius | half -- } \ around the centre, in rows
  radius to half
  radius 1+ 0 do
    begin half half * i i * +  radius radius * > while -1 +to half repeat
    colour  centre i - swap half - swap  half 2* 1+ 1 box
    colour  centre i + swap half - swap  half 2* 1+ 1 box
  loop ;
: spoke { colour angle inside outside width -- } \ part of a line from the centre
  outside inside do
    colour  angle i at-angle  width 2/ - swap width 2/ - swap  width width box
  loop ;

: draw-marks ( -- )
  60 0 do
    text-colour  i full-turn 60 / *
    i 5 mod if face-radius 5 - face-radius 2 - 1 else face-radius 10 - face-radius 3 - 3 then spoke
  loop ;
: draw-hour { hour | text length -- }
  hour n>text to length to text
  text length text-colour  hour 3600 * face-radius 29 - at-angle
  char-size 2/ - swap  length text-width 2/ - swap  draw-text ;
: draw-hours ( -- ) 13 1 do i draw-hour loop ;

\ Reading the clock needs the kernel, so the time in between comes from UPTIME.
-1 value time-read                       \ in seconds of the day
0 value read-at
: day-seconds ( -- n )
  time-read 0<  uptime read-at - 60000 > or if
    time&date 2drop drop  60 * + 60 * + to time-read  uptime to read-at
  then
  uptime read-at - 1000 / time-read + ;

$b03030 constant second-colour
: draw-hands { seconds -- }
  text-colour    seconds       0 58 7 spoke
  text-colour    seconds 12 *  0 88 5 spoke
  second-colour  seconds 720 * 0 96 1 spoke
  second-colour  5 disc ;

: draw-clock ( -- )
  s" Clock" clock-frame window
  edge-colour face-radius disc  field-colour face-radius 2 - disc
  draw-marks draw-hours  day-seconds draw-hands ;
: show-clock ( -- ) ['] draw-clock open-app ;
' draw-clock ' open-app s" Clock" register

export show-clock
