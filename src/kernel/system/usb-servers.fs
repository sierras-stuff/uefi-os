\ What the kernel does for the drivers of USB controllers in user mode (user/drivers/usb.fs).
\
\ A controller notes all events in one ring, also the reports of keyboards and mice. Ctrl-C has to work while a word runs
\ that lets no server go on, so the kernel keeps that ring, and looks at it during the interrupt. It takes the reports
\ (kernel/drivers/usb-input.fs), and keeps the other events until the driver asks for them. It reads nothing else that
\ the driver or the controller has written.

: own-controller? ( controller server -- flag ) swap usb-server @ = ;
: controller-of { server -- controller | 0 }
  server if usb-controllers 0 ?do i usb-controller server own-controller? if i usb-controller unloop exit then loop then  0 ;
: caller-controller ( -- controller )
  caller-device drop  caller-server controller-of dup 0= abort" this server has no USB controller" ;

\ ---- Events. The interrupt writes USB-KEPT-IN, and the service USB-KEPT-OUT.

64 constant most-kept
: kept-event ( n controller -- address ) usb-kept @ swap most-kept mod 16 * + ;
: keep-event { event controller | process -- }
  \ Only the ends of requests and commands. The driver looks at the ports itself.
  event trb-control l@ 10 rshift 63 and  dup 32 = swap 33 = or 0= if exit then
  controller usb-kept-in @ controller usb-kept-out @ - most-kept = if exit then
  event  controller usb-kept-in @ controller kept-event  16 move
  1 controller usb-kept-in +!
  controller usb-server @ server-process @ ?dup if false swap process-quiet ! then ;
' keep-event to event-keeper

\ The driver has reset the controller, and it can begin to use the ring.
: begin-usb-events ( -- ) true abort" only the driver of a USB controller can do that" ;
: begin-usb-events-for { | controller -- }
  caller-controller to controller
  false controller usb-listens !
  controller usb-kept @ 0= if 1 kernel-pages controller usb-kept ! then
  0 controller usb-kept-in !  0 controller usb-kept-out !
  controller start-events
  controller usb-events ring-memory @ 1 caller device-may-use
  controller usb-event-table @ 1 caller device-may-use ;
0 0 ' begin-usb-events-for service-by begin-usb-events

\ Waits for an event, or until this time. KIND is 1 if there is one, and 0 otherwise. If MESSAGES? is true, it also waits for a
\ message, and then KIND is -1. A driver that waits for its device does not count as one that hangs.
10 constant silent-pause                 \ for a controller that cannot interrupt, or has not yet
: next-usb-event ( time messages? -- address rest kind ) begin-usb-events ;
: note-waiting { server -- }
  uptime server server-worked !
  caller message-taken oldest-to ?dup if
    message-from @ dup process-exists? if process-server @ else drop 0 then
    ?dup if uptime swap server-worked ! then
  then ;
: next-usb-event-for { time messages? | controller server -- address rest kind }
  caller-controller to controller  caller-server to server
  server note-waiting  0 server server-change-count !  0 server server-wake !
  messages? if caller drop-old then
  \ An event that comes after this makes it false again.
  time 1 max caller process-quiet !
  interrupts-off controller use-events interrupts-on
  controller usb-kept-in @ controller usb-kept-out @ <> if
    controller usb-kept-out @ controller kept-event  dup @ swap cell+ @  1
    1 controller usb-kept-out +!  exit
  then
  messages? if message?-for if 0 0 -1 exit then then
  uptime time < 0= if 0 0 0 exit then
  controller usb-heard @ 0= if uptime silent-pause + time min to time  time caller process-quiet ! then
  controller usb-kept-in server server-changes !  controller usb-kept-in l@ server server-changes cell+ !
  1 server server-change-count !  time 1 max server server-wake !
  need-server-task  not-yet ;
2 3 ' next-usb-event-for service-by next-usb-event

\ ---- Keyboards, mice and disks

\ Returns the ring for the requests to a keyboard or a mouse. The driver only tells the controller where it is.
: new-usb-input ( packet purpose -- ring ) begin-usb-events ;
: new-usb-input-for { packet purpose | page -- ring }
  purpose for-keyboard =  purpose for-mouse = or 0= abort" that is no keyboard and no mouse"
  packet purpose caller-controller new-input input-page @ to page
  page 1 caller device-may-use  page ;
2 1 ' new-usb-input-for service-by new-usb-input
: drop-inputs { ring controller -- } \ this one, or all if it is 0
  max-inputs 0 do
    i usb-input input-controller @ controller =  ring 0=  i usb-input input-page @ ring = or  and if i usb-input drop-input then
  loop ;
: drop-usb-input ( ring -- ) begin-usb-events ;
: drop-usb-input-for { ring -- }
  ring 0= abort" that is no keyboard and no mouse"  ring caller-controller drop-inputs ;
1 0 ' drop-usb-input-for service-by drop-usb-input

\ A disk was removed. The next driver must not use it either, if this one ends.
: lose-usb-disk ( n -- ) begin-usb-events ;
: lose-usb-disk-for { n -- }
  n drive? 0= abort" there is no such disk"
  n caller-controller usb-disk? 0= abort" that disk belongs to another driver"  n lose-disk ;
1 0 ' lose-usb-disk-for service-by lose-usb-disk

: usb-driver-ended { process | controller -- }
  process process-server @ controller-of to controller
  controller if false controller usb-listens !  0 controller drop-inputs then ;
' usb-driver-ended when-process-ends

\ ---- What is connected

\ The table of devices is in the process of the driver, which sends one at a time.
1 constant usb-show                      \ the code of that message
max-devices device-bytes * constant usb-table-bytes
0 value shown-devices                    \ a copy of the table

: .place { device -- }
  device dev-parent @ ?dup if 0 usb-device - shown-devices + recurse ." ." then  device dev-port @ 0 .r ;
: .speed ( n -- )
  case full-speed of ." full" endof low-speed of ." low" endof high-speed of ." high" endof ." super" endcase
  ."  speed" ;
: .purpose ( n -- )
  case for-disk-in of ."  disk" endof for-keyboard of ."  keyboard" endof for-mouse of ."  mouse" endof endcase ;
: 4-digits ( n -- ) \ in base 16
  16 0 do dup 12 i - rshift 15 and  dup 9 > if 39 + then  [char] 0 + emit 4 +loop drop ;
: .device { device -- }
  ." port " device .place ." : " device dev-name @ dup 4-digits ." :" 16 rshift 4-digits
  ."  " device dev-speed @ .speed
  device dev-slot @ 0= if ."  does not work" then
  device dev-hub-ports @ if ."  hub" then
  device dev-endpoints @ 0 ?do i device >endpoint ep-purpose @ .purpose loop  cr ;
: fetch-devices { server -- }
  max-devices 0 do
    i 1  here 0 usb-show server ask-with drop
    device-bytes min  i device-bytes * shown-devices + swap move
  loop ;
: .devices { controller | device -- }
  max-devices 0 do
    i device-bytes * shown-devices + to device
    device dev-used @  device dev-controller @ controller = and if device .device then
  loop ;
: show-usb ( -- )
  usb-controllers 0 ?do
    i usb-controller usb-server @ ?dup if fetch-devices else 0 usb-device shown-devices usb-table-bytes move then
    i usb-controller .devices
  loop ;
: usb ( -- )
  alone usb-controllers 0= if ." There is no USB controller." cr exit then
  usb-table-bytes text-pages kernel-pages to shown-devices
  ['] show-usb catch  shown-devices usb-table-bytes text-pages free-pages  0 to shown-devices  throw ;

export begin-usb-events next-usb-event new-usb-input drop-usb-input lose-usb-disk
forth-list move-words usb

