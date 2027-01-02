\ Windows of processes. A host is what the kernel knows about such a window. All hosts start at the
\ beginning of a frame, each in its process, so other processors can draw them at the same time.
\ Each makes a picture, and SHOW-HOST leaves that for the desktop when it is the turn of the window.
\
\ The desktop does not wait long for a window that takes its time. It shows the last picture and
\ goes on (user/desktop/late.fs), and the window gets what it has missed once it is done.

structure
  cell: host-app                         \ which window it is, or 0 if this place is free
  cell: host-word                        \ draws the window, in the process
  cell: host-process
  cell: host-owned                       \ whether the process ends with the window
  cell: host-shown                       \ whether the last frame had the window
  cell: host-started                     \ whether it is drawing
  cell: host-late                        \ whether a frame had to go on without it
  cell: host-since                       \ when it began to draw
  cell: host-error                       \ what it has thrown, until SHOW-HOST throws it
  cell: host-top                         \ TOP-SO-FAR, CLOSED and CURRENT-WINDOW after it was drawn
  cell: host-closed
  cell: host-window
  cell: host-pressed                     \ What the mouse has done there since it began to draw
  cell: host-released
  cell: host-wheel
  cell: host-picture                     \ the last one
  cell: host-picture-pages               \ the size of its memory
  cell: host-length
  cell: host-outdated                    \ whether the size of the screen has changed since it began to draw
  changeable-count cells bytes: host-given       \ what it got, to see what it has changed
  cell: host-key
  cell: host-copies                      \ of what it shares with the commands (shared.fs), or 0
end-structure host-size
24 host-size table: nth-host  stays-in-kernel

12 value frame-patience-ms               \ how long a frame waits, counted from its beginning
1000 constant alarm-ms                   \ when the user should know about it

: find-host { app -- host | 0 }
  ['] nth-host room-of 0 do i nth-host host-app @ app = if i nth-host exit then loop 0 ;
: host-alive? ( host -- flag ) host-process @ process-exists? ;
: host-done?  ( host -- flag ) host-process @ process-finished @ ;
: unresponsive? { host -- flag }
  host host-started @ host host-late @ and  uptime host host-since @ - alarm-ms > and ;

: drop-picture { host -- }
  host host-picture @ 0= if exit then
  host host-picture @ left-picture = if no-picture then
  host host-picture @ host host-picture-pages @ free-pages  0 host host-picture !  0 host host-picture-pages ! ;
: room-for-picture { bytes host | wanted new -- }
  bytes host host-picture-pages @ 4096 * > 0= if exit then
  bytes 4095 + 4096 / to wanted
  wanted pages to new  new 0= abort" there is not enough memory"
  host drop-picture  new host host-picture !  wanted host host-picture-pages ! ;
: drop-host { host -- } \ keeps the process
  host drop-picture
  host host-copies @ free-copies
  host host-size erase ;
: end-host { host | process -- }
  host host-process @ to process  host drop-host
  process process-exists? if process end-process then ;
: new-host { app word process | host -- host }
  0 find-host to host  host 0= if ['] nth-host another-entry to host then
  process give-picture
  picture-bytes host room-for-picture
  app host host-app !  word host host-word !  process host host-process !
  host host host-window !  host ;        \ until it says which one it is

\ ---- Beginning to draw

: start-host { host | process -- }
  host host-process @ to process
  process process-state @ if exit then   \ It has other work, and keeps its last picture.
  process share-values  host host-copies @ process give-shared
  changeable-count 0 do i shared-value @ host host-given i cells + ! loop
  ui-key host host-key !
  0 ['] top-so-far >body process send-value
  mouse-pressed host host-pressed @ or ['] mouse-pressed >body process send-value
  mouse-released host host-released @ or ['] mouse-released >body process send-value
  wheel host host-wheel @ + ['] wheel >body process send-value
  0 host host-pressed !  0 host host-released !  0 host host-wheel !
  uptime host host-since !  false host host-outdated !  false host host-late !  true host host-started !
  host host-word @ 1 0 ['] draw-picture-of process start-in-process ;

\ Which window has the field that gets the keys. FOCUS is an address, which could mean something in every process.
0 value focus-host  0 value focus-there  \ the last window that has chosen one, and which
: gives-focus ( focus host -- ) to focus-host  dup to focus-there  to focus ;
\ A new window only chooses one when it has loaded its program, at the end of its first frame.
0 value loading-host                     \ or 0
5000 constant loading-ms
: still-loads? ( -- flag )
  loading-host 0= if false exit then
  loading-host host-app @ if
    loading-host host-started @ 0= if true exit then
    uptime loading-host host-since @ - loading-ms <
  else false then  dup 0= if 0 to loading-host then ;
\ Keys wait while the window that gets them is still drawing, or they would be lost. If it does not respond at all,
\ they do not wait.
: keys-wait? ( -- flag )
  still-loads? if true exit then
  focus-host 0=  focus focus-there <> or if false exit then
  focus-host host-app @ 0= if false exit then
  focus-host host-started @  focus-host unresponsive? 0= and ;

\ ---- Taking the results. A window that was late must not undo what has happened since. So a value
\ only changes if it is still the one that the window got.

: take-values { host process | before after -- }
  changeable-count 0 do
    i shared-value process get-value to after
    host host-given i cells + @ to before
    after before <>  i shared-value @ before = and if after i shared-value ! then
  loop
  ['] focus >body process get-value to after
  after host host-given @ <>  focus after = and if after host gives-focus then
  ['] top-so-far >body process get-value host host-top !
  ['] closed >body process get-value host host-closed !
  ['] current-window >body process get-value host host-window !
  host host-late @ 0=  ui-key host host-key @ = and if
    ['] ui-key >body process get-value to ui-key
  then ;
: take-picture { host process | start length -- }
  picture-ends process get-value to length  process get-value to start  start negate +to length
  0 host host-length !
  host host-outdated @ if exit then
  length 0 most-picture-bytes 1+ within 0= abort" a window has made no valid picture"
  length host room-for-picture
  start host host-picture @ length process copy-from-process
  host host-picture @ length valid-picture? 0= abort" a window has made no valid picture"
  length host host-length ! ;
: take-results { host | process -- }
  host host-process @ to process
  host host-copies @ process take-shared                 \ also after an error
  process finish-process  host process take-values  host process take-picture ;
: collect-host { host -- }
  false host host-started !  host loading-host = if 0 to loading-host then
  host ['] take-results catch dup if nip then host host-error ! ;

\ ---- The frames of the desktop

: note-missed { host -- } \ what the mouse has done while the window was drawing
  press-window host host-window @ = if
    mouse-pressed if true host host-pressed ! then
    mouse-released if true host host-released ! then
  then
  top-window host host-window @ = if wheel host host-wheel +! then ;
: begin-host { host -- }
  host host-shown @ 0= if exit then      \ The window may be gone.
  false host host-shown !
  host host-alive? 0= if exit then
  host host-started @ if
    host host-done? 0= if host note-missed exit then
    host collect-host
  then
  host host-error @ 0= if host start-host then ;
: begin-hosts ( -- )
  ['] nth-host room-of 0 do i nth-host dup host-app @ if begin-host else drop then loop  schedule ;

\ Whether one that was late is done. Then it is time for another frame.
: host-waits? ( -- flag )
  ['] nth-host room-of 0 do
    i nth-host dup host-app @ if
      dup host-late @ over host-started @ and if
        dup host-alive? if dup host-done? if drop true unloop exit then then
      then
    then drop
  loop false ;
\ Between frames, the desktop keeps all processes going.
: run-processes ( -- )
  alone  processor-count 1 = if schedule-here else schedule then
  host-waits? if frame-soon then ;

: hosts-work? ( -- flag ) \ whether a window is still drawing
  ['] nth-host room-of 0 do
    i nth-host dup host-app @ if
      dup host-started @ if dup host-alive? if dup host-done? 0= if drop true unloop exit then then then
    then drop
  loop false ;
\ At the beginning and the end of the desktop. A window may have a key that it will pass on to the command.
200 constant last-patience-ms
: finish-frames ( -- )
  uptime { since }  begin hosts-work?  uptime since - last-patience-ms < and while schedule-here pause repeat
  ['] nth-host room-of 0 do
    i nth-host dup host-app @ if
      dup host-started @ if dup host-alive? if dup host-done? if dup collect-host then then then
    then drop
  loop ;

\ Whether a frame still waits for it
: host-deadline ( host -- time ) host-since @ frame-patience-ms + ;
: host-pending? { host -- flag }
  host host-started @ 0=  host host-late @ or if false exit then
  host host-alive? 0= if false exit then
  host host-done? 0=  uptime host host-deadline < and ;
: await-host ( host -- ) begin dup host-pending? while schedule-here repeat drop ;
: show-host { host | late -- }
  host host-alive? 0= abort" the process of this window has ended"
  true host host-shown !
  \ It can be new, if it was opened after the beginning of this frame.
  host host-started @ host host-error @ or 0= if host start-host then
  host host-started @ if
    host host-late @ to late
    host await-host
    host host-done? if
      host collect-host  late if frame-soon then    \ for what it has missed
    else true to late then
    late host host-late !
  then
  host host-error @ ?dup if 0 host host-error !  throw then
  host host-window @ to current-window
  host host-picture @ host host-length @ host host-process @ leave-picture
  late if host unresponsive? if hung else delayed then to picture-state
  else host host-top @ ?dup if to top-so-far then then
  host host-closed @ if false host host-closed !  true to closed then ;
