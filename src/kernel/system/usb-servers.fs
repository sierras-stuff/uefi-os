\ Services for the drivers of USB controllers (user/drivers/usb.fs).
\
\ The kernel keeps the ring with the events of a controller (kernel/drivers/usb.fs). It takes the reports of keyboards and
\ mice, and keeps the other events until the driver asks for them. It reads nothing else that the driver or the controller
\ has written.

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
  event trb-type  dup request-ended = swap command-ended = or 0= if exit then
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
  controller usb-kept @ 0= if 1 pages dup 0= abort" there is no memory for USB" controller usb-kept ! then
  0 controller usb-kept-in !  0 controller usb-kept-out !
  controller event-memory event-pages caller device-may-use
  controller start-events ;
0 0 ' begin-usb-events-for service-by begin-usb-events

\ Waits for an event, or until this time. KIND is 1 if there is one, and 0 otherwise. If MESSAGES? is true, it also waits for a
\ message, and then KIND is -1. A driver that waits for its device does not count as one that hangs.
10 constant silent-pause                 \ for a controller that cannot interrupt, or has not yet
: next-usb-event ( time messages? -- address rest kind ) begin-usb-events ;
: next-usb-event-for { time messages? | controller server -- address rest kind }
  caller-controller to controller  caller-server to server
  uptime server note-busy  0 server server-change-count !  0 server server-wake !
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

\ A disk was removed. If it is connected again, or another one at its place, that must not get the commands for the first.
: lose-disk ( place -- ) begin-usb-events ;
: lose-disk-for { place -- }
  caller-controller drop
  drives 0 ?do
    i drive drive-server @ caller-server =  i drive drive-place @ place = and if 0 i drive drive-place ! then
  loop ;
1 0 ' lose-disk-for service-by lose-disk

: usb-driver-ended { process | controller -- }
  process process-server @ controller-of to controller
  controller if false controller usb-listens !  0 controller drop-inputs then ;
' usb-driver-ended when-process-ends

\ ---- What is connected

\ The table of devices is in the process of the driver. It answers to USB-SHOW and a number with a line about the device
\ of this number in its table, which is empty if there is none, and to a number after the last one with -1.
: show-devices { server | n -- }
  begin n 1  here 0 usb-show server ask-with 0< 0= while  dup if type cr else 2drop then  1 +to n repeat 2drop ;
: usb ( -- )
  alone usb-controllers 0= if ." There is no USB controller." cr exit then
  usb-controllers 0 ?do i usb-controller usb-server @ show-devices loop ;

export begin-usb-events next-usb-event new-usb-input drop-usb-input lose-disk
forth-list move-words usb

