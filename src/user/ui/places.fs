\ Where the windows of applications were last. Each line of the file WINDOWS.TXT on the main disk has the name of an
\ application file, and the place and the size of its window:
\
\   applications/system/clock/clock.app: 200 120 360 400
\
\ If the window filled the screen, the word "maximised" follows, and the numbers are what it had before.
\ The process of an application reads its line when it starts, and writes a new one after its window has been moved
\ or resized (windows.fs). Without the file or the line, the window appears where the program puts it.

: places-file ( -- name length ) s" windows.txt" ;
: main-disk? ( -- flag ) data-drive 0< shared-drive 0< and 0= ;

: place-line? { line length app size -- flag } \ whether it is about this application
  length size > if line size app size text=  line size + c@ [char] : = and else false then ;
\ Sets SAVED-PLACE. Anybody can change the file, so it may contain anything.
: take-place ( text length -- flag )
  window-size 0 do
    next-name text>n 0= if 2drop false unloop exit then  saved-place i + !
  8 +loop  next-name s" maximised" text= to saved-maximised?  2drop true ;
: find-place-line { text length app size | line line-length -- found? }
  begin length while
    text length 10 split to line-length to line  to length to text
    line line-length app size place-line? if line line-length size 1+ /string take-place exit then
  repeat false ;
: read-place { app size | text length found? -- }
  places-file file-exists? 0= if exit then
  places-file read-file to length to text
  text length app size find-place-line to found?  text length free-file
  found? to place-saved? ;

\ The other lines stay as they are, also those that are no places.
memory: place-lines  0 value place-lines-length
: add-to-lines { text length -- }
  place-lines-length length + place-lines need-memory drop
  text  place-lines memory-at @ place-lines-length +  length move  length +to place-lines-length ;
create line-end 10 c,
: end-place-line ( -- ) line-end 1 add-to-lines ;
: keep-other-lines { text length app size | line line-length -- }
  begin length while
    text length 10 split to line-length to line  to length to text
    line line-length app size place-line? 0= if line line-length add-to-lines end-place-line then
  repeat ;
: write-place { app size | text length -- }
  0 to place-lines-length
  places-file file-exists? if
    places-file read-file to length to text  text length app size keep-other-lines  text length free-file
  else s" # Where the windows of applications were last. Without a line, they have their normal place." add-to-lines end-place-line then
  app size add-to-lines  s" :" add-to-lines
  window-size 0 do s"  " add-to-lines  saved-place i + @ n>text add-to-lines 8 +loop
  saved-maximised? if s"  maximised" add-to-lines then  end-place-line
  place-lines memory-at @ place-lines-length places-file write-file ;

\ An error is printed, but the application works without its place.
: recall-place ( app length -- ) \ for the window that is drawn first
  -1 to remembered-window  false to place-saved?
  main-disk? if ['] read-place catch if 2drop then else 2drop then ;
: save-place ( app length -- ) \ if the user has changed it
  place-changed? 0= if 2drop exit then  false to place-changed?
  remembered-window maximised? to saved-maximised?
  remembered-window saved-maximised? if window-normal then  saved-place window-size move
  remembered-window window-cut-width @ saved-place window-width +!  remembered-window window-cut-height @ saved-place window-height +!
  main-disk? if places-file can-change? else false then
  if ['] write-place catch if 2drop then else 2drop then ;
