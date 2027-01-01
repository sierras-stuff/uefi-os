\ The driver of a USB controller: starting it, and talking to devices. devices.fs finds what is connected, also behind hubs,
\ disk.fs uses the disks, and usb.fs is the server. Each controller has one, so everything here is about a single controller.
\
\ The driver and the controller share rings in memory. The driver adds requests and rings a bell, which is a register. The
\ controller answers with events, which are all in one ring. There is a ring for commands to the controller, and one for
\ each endpoint of a device, which is a channel for data in one direction. Endpoint 1 is for control, in both directions, and
\ every device has it.

\ ---- Memory for the controller. It takes 32 pages at a time, as most requests are for a single one. Free pages form a list.

32 constant pages-at-once
0 value spare-page
: keep-page ( address -- ) spare-page over ! to spare-page ;
: take-page ( -- address )
  spare-page 0= if pages-at-once device-pages pages-at-once 0 do dup i 4096 * + keep-page loop drop then
  spare-page dup @ to spare-page  dup 4096 erase ;
: take-pages ( n -- address ) dup 1 = if drop take-page else device-pages then ;

\ Some controllers only keep the lower half until the upper half is written.
: usb-address! ( n address -- ) 2dup l!  swap 32 rshift swap 4 + l! ;

\ ---- Rings: pages with requests of 16 bytes, or with events. Each has an address, 32 bits with its state, and 32 bits with its type
\ and flags. Its lowest bit tells whether it is new. What that is changes each time the ring starts again.

256 constant ring-length
structure
  cell: ring-memory
  cell: ring-index                       \ where the next one goes, or comes from
  cell: ring-cycle                       \ what is new
end-structure ring-bytes
0 offset: trb-address  8 offset: trb-status  12 offset: trb-control
: trb ( n memory -- address ) swap 16 * + ;
: >type ( n -- bits ) 10 lshift ;
: trb-type ( address -- n ) trb-control l@ 10 rshift 63 and ;
: trb-result ( address -- n ) trb-status l@ 24 rshift ;
$20 constant tell-me                     \ in the flags: cause an event at the end
32 constant request-ended  33 constant command-ended     \ types of events
1 constant succeeded  6 constant stalled  13 constant was-short    \ results. 0 means that none came.

: start-ring { ring -- }
  ring ring-memory @ 4096 erase  0 ring ring-index !  1 ring ring-cycle ! ;
: ring-place ( ring -- address ) dup ring-index @ swap ring-memory @ trb ;

\ In a ring for requests, the last one is a link to the start.
: new-ring ( ring -- ) take-page over ring-memory !  start-ring ;
: put-request { address status control ring | place -- }
  ring ring-place to place
  address place trb-address !  status place trb-status l!
  control ring ring-cycle @ or  place trb-control l!       \ last, as it makes the request valid
  1 ring ring-index +!
  ring ring-index @ ring-length 1- = if
    ring ring-place to place
    ring ring-memory @ place trb-address !
    6 >type 2 or ring ring-cycle @ or  place trb-control l!
    0 ring ring-index !  ring ring-cycle @ 1 xor ring ring-cycle !
  then ;

\ ---- What is known about the controller, and about each device and its endpoints

0 value base-registers                   \ what it can do
0 value main-registers
0 value bells
0 value root-ports                       \ how many it has
0 value context-bytes                    \ 32 or 64
0 value interrupt-bit                    \ USB-MAY-INTERRUPT if it can
0 value contexts                         \ a table with the memory of each device
create commands ring-bytes allot
0 value asked-command                    \ the last one
0 value command-result                   \ or -1
0 value command-slot

0 enum: for-control for-disk-in for-disk-out for-keyboard for-mouse    \ what an endpoint is good for
31 constant max-endpoints                \ that a device can have
structure
  ring-bytes bytes: ep-ring
  cell: ep-device
  cell: ep-number                        \ 1 for control, others have twice their number, + 1 if they send
  cell: ep-purpose                       \ see FOR-CONTROL
  cell: ep-type                          \ for the controller: 4 for control, and FOR-DISK-IN and so on
  cell: ep-packet                        \ the largest size
  cell: ep-burst
  cell: ep-interval
  cell: ep-interface                     \ which part of the device it belongs to
  cell: ep-code                          \ how the last request ended, or -1
  cell: ep-left                          \ how many bytes it has not used
  cell: ep-failures                      \ for keyboards and mice, whose requests nobody waits for
  report-size bytes: ep-held             \ the last report of a keyboard
end-structure endpoint-bytes
structure
  cell: dev-used
  cell: dev-slot                         \ its number for the controller. 0 if it does not work
  cell: dev-parent                       \ the hub, or 0
  cell: dev-port                         \ of the hub, or of the controller
  cell: dev-root                         \ the port of the controller that leads there
  cell: dev-depth                        \ how many hubs are in between
  cell: dev-route                        \ the ports of these hubs, with 4 bits each
  cell: dev-speed
  cell: dev-translator                   \ the hub that translates for a slow device
  cell: dev-hub-ports                    \ 0 if this is no hub
  cell: dev-think-time                   \ of a hub that translates
  cell: dev-name                         \ numbers of the maker and the model
  cell: dev-memory                       \ what the controller notes about it
  cell: dev-disk                         \ the number by which the kernel knows the disk, or 0
  cell: dev-endpoints
  max-endpoints endpoint-bytes * bytes: dev-table
end-structure device-bytes
1 enum: full-speed low-speed high-speed super-speed
: >endpoint ( n device -- endpoint ) dev-table swap endpoint-bytes * + ;

: input? ( endpoint -- flag ) ep-purpose @ for-keyboard < 0= ;

8 device-bytes table: usb-device
: from-big ( address n -- n ) 0 -rot bounds ?do 8 lshift i c@ or loop ;     \ Devices have the highest byte first.
: find-purpose { purpose device -- endpoint | 0 }
  device dev-endpoints @ 0 ?do
    i device >endpoint ep-purpose @ purpose = if i device >endpoint exit then
  loop 0 ;

0 value usb-memory                       \ for what goes to devices and comes from them, and is short
0 value input-context                    \ for what the controller has to know about a device

\ ---- Keyboards and mice. The requests in their rings never end, as the last one leads back to the first and all of them
\ stay valid. So the device can always send its next report, even while this driver is busy. The ring and the reports share a page.

1024 constant reports-start
: report-count ( endpoint -- n ) 4096 reports-start - swap ep-packet @ 1 max / 31 min ;
: report-place ( n endpoint -- address ) tuck ep-packet @ *  reports-start +  swap ep-ring ring-memory @ + ;
: start-input-ring { endpoint | memory place -- }
  endpoint ep-ring new-ring  endpoint ep-ring ring-memory @ to memory
  endpoint report-count 0 do
    i memory trb to place
    i endpoint report-place place trb-address !  endpoint ep-packet @ place trb-status l!
    1 >type tell-me or 4 or 1 or place trb-control l!
  loop
  endpoint report-count memory trb to place
  memory place trb-address !  6 >type 1 or place trb-control l! ;
: use-report { event endpoint | n length -- }
  event trb-address @ endpoint ep-ring ring-memory @ - 16 / to n
  n endpoint report-count u< 0= if exit then
  endpoint ep-packet @ endpoint ep-left @ - to length
  n endpoint report-place
  endpoint ep-purpose @ for-mouse = if length use-movement exit then
  length report-size < if drop else endpoint ep-held use-keys then ;

\ ---- Events

: find-endpoint { number slot | device -- endpoint | 0 }
  ['] usb-device room-of 0 do
    i usb-device to device
    device dev-used @  device dev-slot @ slot = and if
      device dev-endpoints @ 0 ?do
        i device >endpoint ep-number @ number = if i device >endpoint exit then
      loop
    then
  loop 0 ;
: note-request { event | control endpoint -- }
  event trb-control l@ to control
  control 16 rshift 31 and  control 24 rshift  find-endpoint to endpoint
  endpoint 0= if exit then
  event trb-status l@ $ffffff and endpoint ep-left !  event trb-result endpoint ep-code !
  endpoint input? 0= if exit then
  endpoint ep-code @ dup succeeded = swap was-short = or if event endpoint use-report else 1 endpoint ep-failures +! then ;
: note-command { event -- } \ An old one no longer matters.
  event trb-address @ asked-command <> if exit then
  event trb-control l@ 24 rshift to command-slot  event trb-result to command-result ;

create events ring-bytes allot
0 value interrupter                      \ the registers for events
: new-event? ( -- flag ) events ring-place trb-control l@ 1 and  events ring-cycle @ = ;
\ Tells the controller how far this is. Bit 3 allows the next interrupt.
: events-seen ( -- ) events ring-place 8 or  interrupter 24 + usb-address! ;
: start-events { | table -- }
  base-registers $18 + l@ -32 and base-registers + 32 + to interrupter
  events new-ring  take-page to table    \ It tells the controller where the ring is.
  events ring-memory @ table !  ring-length table 8 + l!
  200 interrupter 4 + l!                 \ at most one interrupt in 50 microseconds
  1 interrupter 8 + l!
  events-seen  table interrupter 16 + usb-address!
  interrupt-bit if 2 interrupter bits-on then ;

create new-event 16 allot
: take-event ( -- )
  events ring-place new-event 16 move  1 events ring-index +!
  events ring-index @ ring-length = if 0 events ring-index !  events ring-cycle @ 1 xor events ring-cycle ! then ;
: use-events ( -- )
  new-event? 0= if exit then
  8 main-registers 4 + l!  interrupt-bit if 3 interrupter l! then    \ This interrupt has been noticed.
  begin new-event? while
    take-event  new-event trb-type case
      request-ended of new-event note-request endof
      command-ended of new-event note-command endof
    endcase                              \ The driver looks at the ports itself.
  repeat events-seen ;
\ Waits for an event, or until this time. If MESSAGES? is true, a message ends this, too. A change in the place of the next
\ event means that it is there.
create next-place 16 allot
: use-next-event { time messages? -- message? }
  repeat-key  new-event? if use-events false exit then
  events ring-place trb-control  dup next-place !  l@ next-place cell+ !
  new-event? if use-events false exit then                 \ It came before its place was looked at.
  repeated-key if repeat-time time min to time then
  next-place 16 time messages? if wait-changes else wait-device false then
  use-events ;
: wait-event-briefly ( -- ) uptime 10 + false use-next-event drop ;
\ With MS, nothing would wake a server that nobody waits for.
: pause-ms ( n -- ) uptime + begin dup uptime > while dup false use-next-event drop repeat drop ;

\ ---- Commands to the controller

 9 >type constant enable-slot     10 >type constant disable-slot  11 >type constant address-device
12 >type constant set-endpoints   13 >type constant change-device
14 >type constant reset-endpoint  15 >type constant stop-endpoint  16 >type constant move-ring

1000 constant command-patience
: usb-command { address control | start -- result }
  -1 to command-result  commands ring-place to asked-command
  address 0 control commands put-request  0 bells l!
  uptime to start
  begin command-result 0< while
    wait-event-briefly
    uptime start - command-patience > if 0 to asked-command  0 exit then
  repeat command-result ;
: device-command ( address command device -- result ) dev-slot @ 24 lshift or usb-command ;

\ What a controller wants to know: which parts change, then the device, then each endpoint
: context ( n -- address ) context-bytes * input-context + ;
: fill-device { device | last context0 -- }
  input-context 4096 erase
  1 input-context 4 + l!
  1 device dev-endpoints @ 0 ?do i device >endpoint ep-number @ max loop to last
  1 context to context0
  device dev-route @  device dev-speed @ 20 lshift or
  device dev-hub-ports @ if $4000000 or then  last 27 lshift or  context0 l!
  device dev-root @ 16 lshift  device dev-hub-ports @ 24 lshift or  context0 4 + l!
  device dev-translator @  device dev-think-time @ 16 lshift or  context0 8 + l! ;
: fill-endpoint { endpoint | place payload -- }
  1 endpoint ep-number @ lshift  input-context 4 + dup l@ rot or swap l!
  endpoint ep-number @ 1+ context to place
  endpoint ep-packet @ endpoint ep-burst @ 1+ * to payload
  endpoint ep-interval @ 16 lshift place l!
  6  endpoint ep-type @ 3 lshift or  endpoint ep-burst @ 8 lshift or  endpoint ep-packet @ 16 lshift or  place 4 + l!
  endpoint ep-ring ring-place  endpoint ep-ring ring-cycle @ or  place 8 + !
  endpoint ep-type @ case
    4 of 8 endof
    7 of payload payload 16 lshift or endof
    1024 swap
  endcase place 16 + l! ;

\ ---- The ports of the controller

: root-port ( port -- address ) 1- 16 * main-registers + $400 + ;
$e00c200 constant port-settings          \ Writing 1 to most other bits changes something.
$20000 constant port-changed  $200000 constant port-was-reset  $10 constant port-reset  $200 constant port-power
: port-write ( bits address -- ) dup l@ port-settings and rot or swap l! ;
\ Whether the port has had a connection since the device was found. Behind a hub, this only says something about the hub.
: still-there? ( device -- flag ) dev-root @ root-port l@ port-changed 1 or and 1 = ;

\ ---- Requests to a device

\ After a failure, an endpoint accepts nothing until this. If no answer came, it may still be at work.
: revive { endpoint | device number -- }
  endpoint ep-device @ to device  endpoint ep-number @ 16 lshift to number
  0 number  endpoint ep-code @ 0> if reset-endpoint else stop-endpoint then or  device device-command drop
  endpoint input? 0= if endpoint ep-ring start-ring then   \ That of a keyboard never changes.
  endpoint ep-number @ 1 = if
    endpoint ep-ring ring-place 1 or  number move-ring or  device device-command drop
  else
    \ Setting it up again also makes both sides count packets from 0.
    device fill-device  1 endpoint ep-number @ lshift input-context l!  endpoint fill-endpoint
    input-context set-endpoints device device-command drop
  then ;
: ring-bell { endpoint -- }
  endpoint ep-number @  endpoint ep-device @ dev-slot @ 4 * bells +  l! ;
\ Not every controller reports an error for a device that was pulled out, so this looks at the port, too.
: await-end { endpoint patience | start -- result }
  uptime to start
  begin endpoint ep-code @ 0< while
    wait-event-briefly
    uptime start - patience >  endpoint ep-device @ still-there? 0= or if 0 exit then
  repeat endpoint ep-code @ ;

: send-setup { setup length device | endpoint in -- result }
  0 device >endpoint to endpoint  setup $80 and to in
  -1 endpoint ep-code !
  setup 8  2 >type $40 or  length if in if $30000 else $20000 then or then  endpoint ep-ring put-request
  length if usb-memory length  3 >type in if $10000 or then  endpoint ep-ring put-request then
  0 0  4 >type tell-me or  length 0<> in 0<> and 0= if $10000 or then  endpoint ep-ring put-request
  endpoint ring-bell
  endpoint 1000 await-end
  dup succeeded = if exit then
  dup 0= if -1 endpoint ep-code ! then  endpoint revive ;
\ The kind says who is meant, and with $80 that the device sends. The data is in USB-MEMORY.
: control { kind request value index length device -- ok? }
  kind request 8 lshift or  value 16 lshift or  index 32 lshift or  length 48 lshift or
  length device send-setup succeeded = ;
: read-description { type length device -- ok? } \ or a part of it
  usb-memory length erase  $80 6 type 8 lshift 0 length device control ;

\ The same for a channel for data, where the device has to begin again, too
: recover { endpoint | number -- }
  endpoint revive
  endpoint ep-number @ to number
  2 1 0  number 2/  number 1 and if $80 or then  0 endpoint ep-device @ control drop ;

\ ---- Starting the controller

: give-memory { | sizes n table -- } \ what the controller needs for itself
  take-page to contexts  contexts main-registers $30 + usb-address!
  base-registers 8 + l@ to sizes
  sizes 21 rshift 31 and 5 lshift  sizes 27 rshift 31 and or to n
  n 0= if exit then
  n 511 + 512 / n + to sizes             \ the pages, and before them a table with their addresses
  sizes take-pages to table
  n 0 do table sizes n - i + 4096 * +  table i cells + ! loop
  table contexts ! ;

\ Bits of the command and the status
1 constant usb-run  2 constant usb-reset  4 constant usb-may-interrupt
1 constant usb-stopped  $800 constant usb-not-ready
\ After this, it has forgotten all memory and all devices.
: reset-controller ( -- )
  main-registers l@ usb-run invert and main-registers l!
  usb-stopped usb-stopped main-registers 4 + wait-for 0= abort" a USB controller does not stop"
  main-registers l@ usb-reset or main-registers l!  2 busy-ms
  usb-reset 0 main-registers wait-for  usb-not-ready 0 main-registers 4 + wait-for  and
  0= abort" a USB controller does not start" ;
: run-controller ( -- )
  main-registers 8 + l@ 1 and 0= abort" a USB controller needs larger pages"
  take-page to usb-memory  take-page to input-context
  input-context reaches? 0= abort" a USB controller cannot reach the memory"
  base-registers 4 + l@ 255 and  main-registers $38 + l!
  give-memory
  commands new-ring  commands ring-memory @ 1 or  main-registers $18 + usb-address!
  start-events
  main-registers l@ usb-run or interrupt-bit or  main-registers l!
  usb-stopped 0 main-registers 4 + wait-for 0= abort" a USB controller does not start"
  root-ports 1+ 1 ?do port-power i root-port port-write loop ;
: start-controller ( -- )
  own-device 0 device-area dup 0= abort" a USB controller has no registers" to base-registers
  base-registers c@ base-registers + to main-registers
  base-registers $14 + l@ -4 and base-registers + to bells
  base-registers 4 + l@ 24 rshift to root-ports
  base-registers 16 + l@ 4 and if 64 else 32 then to context-bytes
  own-server server-messages @ usb-may-interrupt and to interrupt-bit
  base-registers 16 + l@ 1 and 0<> to far-memory?
  reset-controller  start-access  run-controller ;
