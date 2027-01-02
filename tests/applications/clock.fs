\ The clock of the computer, and the application that shows it with hands.
new
include applications/system/clock/clock.fs
default-words
look-inside system-words internals driver-words internals clock-words internals
first-process @ value before

\ All parts are in their range, and the time goes on.
: good-time? { seconds minutes hours day month year -- flag }
  seconds 60 u<  minutes 60 u< and  hours 24 u< and  day 1 32 within and  month 1 13 within and
  year 2025 2100 within and ;
T{ time&date good-time? -> true }T
: seconds-of ( -- n ) time&date 2drop 2drop 60 * + ;
T{ seconds-of 1100 ms seconds-of swap - 3600 mod 1 3 within -> true }T
\ DATE prints the same, with two digits for each part except the year. An error of the command would be noticed here.
date
include applications/system/date/date.fs
9 two-digits 10 two-digits 0 two-digits cr
\ expect: 9 two-digits 10 two-digits 0 two-digits cr 091000
\ Its driver is a server in user mode, which a process can ask as well.
0 6 ' time&date process dup constant other in-process good-time? .
\ expect: 0 6 ' time&date process dup constant other in-process good-time? . -1  ok
other end-process

\ If the driver fails, a file gets the first date that a disk can store. Afterwards, it is started again.
: broken-clock 44 throw ;
clock-driver server-main @ constant right-main
' broken-clock clock-driver server-main !  clock-driver stop-server
T{ time-now -> 0 $21 }T
\ expect: error: the server has ended
\ Ctrl-C while it waits for the driver also stops what wanted to write.
: hanging-clock begin again ;
' hanging-clock clock-driver server-main !  clock-driver stop-server
cr ." asking" cr time-now ." went on" cr
\ until: asking
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ only-servers -> 0 }T
clock-driver stop-server
right-main clock-driver server-main !
T{ time-now nip $21 = time&date good-time? -> false true }T
first-process @ to before

\ Angles start at the top and go to the right.
T{ 100 0 across 100 3600 across 100 10800 across 100 21600 across 100 32400 across -> 0 50 100 0 -100 }T
T{ 100 43200 across 100 46800 across -> 0 50 }T
100 to origin-x 200 to origin-y
T{ 0 50 at-angle 10800 50 at-angle 21600 50 at-angle 32400 50 at-angle -> 230 280 280 330 230 380 180 330 }T
0 to origin-x 0 to origin-y

\ The time between two readings comes from the computer's other clock.
: later ( seconds ms -- n ) uptime swap - to read-at  to time-read  day-seconds ;
T{ 3600 0 later 3600 5000 later 86399 1000 later -> 3600 3605 86400 }T
T{ 5 60001 later 5 <> read-at uptime - abs 50 < -> true true }T
-1 to time-read

\ The window has a process, and its picture is not too large.
true canvas
' draw-clock new-app
begin-hosts ' draw-clock find-host show-host
\ On a slow computer, the first frame can go on without it.
' draw-clock find-host host-process @ wait-for-process  begin-hosts
T{ ' draw-clock find-host host-length @ 10000 50000 within -> true }T
T{ time-read top-so-far clock-frame <> top-so-far 0= or -> -1 true }T
' draw-clock end-own
false canvas
T{ first-process @ before = -> true }T
