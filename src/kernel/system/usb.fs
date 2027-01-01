\ USB, through an xHCI controller, which computers have had since about 2012. This file starts the controllers
\ and talks to devices. usb-devices.fs finds what is connected, also behind hubs. usb-disk.fs uses the disks, and
\ kernel/drivers/usb-input.fs keyboards and mice.
\
\ The driver and a controller share rings in memory: pages with requests of 16 bytes. The driver adds requests and
\ rings a bell, which is a register. The controller answers with events in a ring of its own. There is a ring
\ for commands to each controller, and one for each endpoint of a device, which is a channel for data in
\ one direction. Endpoint 1 is for control, in both directions, and every device has it.
\
\ The system starts from a USB disk before it can handle interrupts, so whoever waits looks for events itself. Later
\ the interrupts do that, too, and USB-POLLER keeps the two apart. All that waits is UNDISTURBED.

: busy-ms { n | start -- } uptime to start  begin uptime start - n > until ;
' busy-ms value pauser
: pause-ms ( n -- ) pauser execute ;
: kernel-pages ( n -- address ) pages dup 0= abort" there is no memory for USB" ;
' kernel-pages value page-source         \ where the memory for a controller comes from
' free-pages value page-return           \ and where it goes
: new-pages ( n -- address ) page-source execute ;
: old-pages ( address n -- ) page-return execute ;
\ Some controllers only keep the lower half until the upper half is written.
: usb-address! ( n address -- ) 2dup l!  swap 32 rshift swap 4 + l! ;
: from-big ( address n -- n ) 0 -rot bounds ?do 8 lshift i c@ or loop ;     \ devices have the highest byte first

\ ---- Rings. A request has an address, a cell of 32 bits, and one with its type and flags. Its lowest bit tells
\ the controller whether the request is new. What that is changes each time the ring starts again. The last request is a
\ link to the start.

256 constant ring-length
structure
  cell: ring-memory
  cell: ring-index                       \ where the next request goes
  cell: ring-cycle                       \ what is new
end-structure ring-bytes
0 offset: trb-address  8 offset: trb-status  12 offset: trb-control
: trb ( n memory -- address ) swap 16 * + ;
: >type ( n -- bits ) 10 lshift ;
$20 constant tell-me                     \ in the flags: cause an event at the end

: start-ring { ring -- }
  ring ring-memory @ 4096 erase  0 ring ring-index !  1 ring ring-cycle ! ;
: new-ring ( ring -- ) 1 new-pages over ring-memory !  start-ring ;
: ring-place ( ring -- address ) dup ring-index @ swap ring-memory @ trb ;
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

\ ---- What is known about each controller, device and endpoint

8 constant max-controllers
structure
  cell: usb-pci                          \ its number as a PCI device
  cell: usb-base                         \ registers that say what it can do
  cell: usb-registers                    \ the main ones
  cell: usb-interrupter                  \ those for events
  cell: usb-bells
  cell: usb-ports                        \ how many
  cell: context-bytes                    \ 32 or 64
  cell: usb-contexts                     \ a table with the memory of each device
  cell: usb-spare                        \ memory for its own use, and how many pages these are
  cell: usb-spare-pages
  ring-bytes bytes: usb-commands
  ring-bytes bytes: usb-events
  cell: usb-event-table                  \ tells the controller where that ring is
  cell: usb-listens                      \ whether anybody looks at that ring
  cell: usb-messages                     \ whether it can interrupt
  cell: usb-heard                        \ whether it has
  cell: usb-server                       \ the server that drives it (kernel/system/usb-servers.fs), or 0 for the kernel
  cell: usb-kept                         \ a page with events for that server
  cell: usb-kept-in  cell: usb-kept-out  \ how many have come and gone
  cell: usb-asked                        \ the last command
  cell: usb-answer                       \ its result, or -1
  cell: usb-answer-slot
end-structure controller-bytes
max-controllers controller-bytes table: usb-controller
0 value usb-controllers

6 constant max-endpoints
structure
  ring-bytes bytes: ep-ring
  cell: ep-device
  cell: ep-number                        \ 1 for control, others have twice their number, + 1 if they send
  cell: ep-purpose                       \ see below
  cell: ep-type                          \ for the controller: 4 for control, and FOR-DISK-IN and so on
  cell: ep-packet                        \ the largest size
  cell: ep-burst
  cell: ep-interval
  cell: ep-interface                     \ which part of the device it belongs to
  cell: ep-code                          \ how the last request ended, or -1
  cell: ep-left                          \ how many bytes it has not used
  cell: ep-failures                      \ for keyboards and mice, whose requests nobody waits for
end-structure endpoint-bytes
0 enum: for-control for-disk-in for-disk-out for-keyboard for-mouse
: input? ( endpoint -- flag ) ep-purpose @ for-keyboard < 0= ;

48 constant max-devices
structure
  cell: dev-used
  cell: dev-controller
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
  cell: dev-disk                         \ the number of the disk, + 1, or 0
  cell: dev-endpoints
  max-endpoints endpoint-bytes * bytes: dev-table
end-structure device-bytes
max-devices device-bytes table: usb-device
1 enum: full-speed low-speed high-speed super-speed

: >endpoint ( n device -- endpoint ) dev-table swap endpoint-bytes * + ;
: find-purpose { purpose device -- endpoint | 0 }
  device dev-endpoints @ 0 ?do
    i device >endpoint ep-purpose @ purpose = if i device >endpoint exit then
  loop 0 ;

0 value usb-memory                       \ for what goes to devices and comes from them, and is short
0 value input-context                    \ for what the controller has to know about a device

\ ---- Events

: find-endpoint { number slot controller | device -- endpoint | 0 }
  max-devices 0 do
    i usb-device to device
    device dev-used @  device dev-slot @ slot = and  device dev-controller @ controller = and if
      device dev-endpoints @ 0 ?do
        i device >endpoint ep-number @ number = if i device >endpoint exit then
      loop
    then
  loop 0 ;
: use-event { event controller | control endpoint -- }
  event trb-control l@ to control
  control 10 rshift 63 and case
    32 of                                \ the end of a request to a device
      control 16 rshift 31 and  control 24 rshift  controller  find-endpoint to endpoint
      endpoint if
        event trb-status l@ $ffffff and endpoint ep-left !
        event trb-status l@ 24 rshift endpoint ep-code !
        endpoint input? if 1 endpoint ep-failures +! then
      then
    endof
    33 of                                \ the end of a command. An old one no longer matters.
      event trb-address @ controller usb-asked @ = if
        control 24 rshift controller usb-answer-slot !
        event trb-status l@ 24 rshift controller usb-answer !
      then
    endof
  endcase ;
' use-event value event-user             \ event controller --: usb-input.fs changes this
: new-event? ( controller -- flag )
  usb-events dup ring-place trb-control l@ 1 and  swap ring-cycle @ = ;
\ Tells the controller how far this is. Bit 3 allows the next interrupt.
: events-seen ( controller -- )
  dup usb-events ring-place 8 or  swap usb-interrupter @ 24 + usb-address! ;
: use-events { controller | events any -- }
  controller usb-events to events
  begin controller new-event? while
    events ring-place controller event-user execute  true to any
    1 events ring-index +!
    events ring-index @ ring-length = if
      0 events ring-index !  events ring-cycle @ 1 xor events ring-cycle !
    then
  repeat
  any if controller events-seen then ;
: poll-usb ( -- ) usb-controllers 0 ?do i usb-controller  dup usb-listens @ if use-events else drop then loop ;
' poll-usb value usb-poller

\ ---- Commands to the controller

  1 constant succeeded  6 constant stalled  13 constant was-short    \ results. 0 means that none came.
 9 >type constant enable-slot     10 >type constant disable-slot  11 >type constant address-device
12 >type constant set-endpoints   13 >type constant change-device
14 >type constant reset-endpoint  15 >type constant stop-endpoint  16 >type constant move-ring

1000 constant command-patience
: usb-command { address control controller | start -- result }
  -1 controller usb-answer !
  controller usb-commands ring-place controller usb-asked !
  address 0 control controller usb-commands put-request
  0 controller usb-bells @ l!
  uptime to start
  begin controller usb-answer @ 0< while
    usb-poller execute
    uptime start - command-patience > if 0 controller usb-asked !  0 exit then
  repeat controller usb-answer @ ;
: device-command ( address command device -- result )
  tuck dev-slot @ 24 lshift or  swap dev-controller @ usb-command ;

\ What a controller wants to know: which parts change, then the device, then each endpoint
: context ( n controller -- address ) context-bytes @ * input-context + ;
: fill-device { device | last context0 -- }
  input-context 4096 erase
  1 input-context 4 + l!
  1 device dev-endpoints @ 0 ?do i device >endpoint ep-number @ max loop to last
  1 device dev-controller @ context to context0
  device dev-route @  device dev-speed @ 20 lshift or
  device dev-hub-ports @ if $4000000 or then  last 27 lshift or  context0 l!
  device dev-root @ 16 lshift  device dev-hub-ports @ 24 lshift or  context0 4 + l!
  device dev-translator @  device dev-think-time @ 16 lshift or  context0 8 + l! ;
: fill-endpoint { endpoint | place payload -- }
  1 endpoint ep-number @ lshift  input-context 4 + dup l@ rot or swap l!
  endpoint ep-number @ 1+  endpoint ep-device @ dev-controller @  context to place
  endpoint ep-packet @ endpoint ep-burst @ 1+ * to payload
  endpoint ep-interval @ 16 lshift place l!
  6  endpoint ep-type @ 3 lshift or  endpoint ep-burst @ 8 lshift or  endpoint ep-packet @ 16 lshift or  place 4 + l!
  endpoint ep-ring ring-place  endpoint ep-ring ring-cycle @ or  place 8 + !
  endpoint ep-type @ case
    4 of 8 endof
    7 of payload payload 16 lshift or endof
    1024 swap
  endcase place 16 + l! ;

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
  endpoint ep-number @
  endpoint ep-device @ dup dev-slot @ 4 *  swap dev-controller @ usb-bells @ +  l! ;
: await-end { endpoint patience | start -- result }
  uptime to start
  begin endpoint ep-code @ 0< while
    usb-poller execute
    uptime start - patience > if 0 exit then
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

\ ---- The ports of a controller

: root-port ( port controller -- address ) usb-registers @ swap 1- 16 * + $400 + ;
$e00c200 constant port-settings          \ Writing 1 to most other bits changes something.
$20000 constant port-changed  $200000 constant port-was-reset  $10 constant port-reset  $200 constant port-power
: port-write ( bits address -- ) dup l@ port-settings and rot or swap l! ;

\ ---- Starting a controller

: wait-for { bits wanted address | start -- ok? } \ until these bits are as wanted
  uptime to start
  begin address l@ bits and wanted <> while uptime start - 1000 > if false exit then repeat true ;

\ The firmware may use the controller, for keyboards in its menus. This asks it to stop. It is in a list of
\ additional features, each with its number and the distance to the next one, in steps of 4 bytes.
: take-over { base | item -- }
  base 16 + l@ 16 rshift 4 * base + to item
  item base = if exit then
  begin
    item c@ 1 = if
      1 item 3 + c!
      $10000 0 item wait-for 0= if 0 item 2 + c! then
      item 4 + dup l@ $e1fee and $e0000000 or swap l!      \ nor may it interrupt any more
    then
    item 1+ c@
  while item 1+ c@ 4 * +to item repeat ;
\ In some of the first computers with USB 3, an older controller has the ports until this.
: take-ports { device -- }
  device 0 pci@ dup $1e318086 = over $8c318086 = or swap $9c318086 = or if
    device $dc pci@ device $d8 pci!  device $d4 pci@ device $d0 pci!
  then ;


: give-memory { controller | sizes n table -- } \ what the controller needs for itself
  1 new-pages dup controller usb-contexts !  controller usb-registers @ $30 + usb-address!
  controller usb-base @ 8 + l@ to sizes
  sizes 21 rshift 31 and 5 lshift  sizes 27 rshift 31 and or to n
  0 controller usb-spare !
  n 0= if exit then
  n 511 + 512 / n + to sizes             \ the pages, and before them a table with their addresses
  sizes new-pages to table  table controller usb-spare !  sizes controller usb-spare-pages !
  n 0 do table sizes n - i + 4096 * +  table i cells + ! loop
  table controller usb-contexts @ ! ;
\ The ring for events is always in memory of the kernel, which reads it during interrupts. It stays there when the
\ controller starts again.
: start-events { controller | events table -- }
  controller usb-events to events  false controller usb-listens !
  events ring-memory @ if events start-ring else
    events new-ring  1 new-pages controller usb-event-table !
  then
  controller usb-event-table @ to table  events ring-memory @ table !  ring-length table 8 + l!
  200 controller usb-interrupter @ 4 + l!                  \ at most one interrupt in 50 microseconds
  1 controller usb-interrupter @ 8 + l!
  controller events-seen
  table controller usb-interrupter @ 16 + usb-address!
  controller usb-messages @ if 2 controller usb-interrupter @ bits-on then
  true controller usb-listens ! ;
' start-events value give-events

\ Bits of the command and the status
1 constant usb-run  2 constant usb-reset  4 constant usb-may-interrupt
1 constant usb-stopped  $800 constant usb-not-ready
: find-registers { device controller | base registers -- }
  controller controller-bytes erase  device controller usb-pci !
  device 0 device-area to base  base 0= abort" a USB controller has no registers"
  device take-ports  device enable-device  base $10000 map-device drop
  base controller usb-base !
  base c@ base + to registers  registers controller usb-registers !
  base $18 + l@ -32 and base + 32 + controller usb-interrupter !
  base $14 + l@ -4 and base + controller usb-bells !
  base 4 + l@ 24 rshift controller usb-ports !
  base 16 + l@ 4 and if 64 else 32 then controller context-bytes !
  base take-over ;
\ After this, it has forgotten all memory and all devices.
: reset-controller { controller | registers -- }
  controller usb-registers @ to registers
  registers l@ usb-run invert and registers l!
  usb-stopped usb-stopped registers 4 + wait-for 0= abort" a USB controller does not stop"
  registers l@ usb-reset or registers l!  2 pause-ms
  usb-reset 0 registers wait-for  usb-not-ready 0 registers 4 + wait-for  and
  0= abort" a USB controller does not start" ;
: far-memory? ( controller -- flag ) usb-base @ 16 + l@ 1 and 0<> ;        \ Does it reach more than 4 GiB?
: run-controller { controller | registers -- }
  controller usb-registers @ to registers
  registers 8 + l@ 1 and 0= abort" a USB controller needs larger pages"
  usb-memory 0= if 1 new-pages to usb-memory  1 new-pages to input-context then
  input-context beyond-32-bits?  controller far-memory? 0= and abort" a USB controller cannot reach the memory"
  controller usb-base @ 4 + l@ 255 and max-devices min  registers $38 + l!
  controller give-memory
  controller usb-commands new-ring
  controller usb-commands ring-memory @ 1 or  registers $18 + usb-address!
  controller give-events execute
  registers l@ usb-run or  controller usb-messages @ if usb-may-interrupt or then  registers l!
  usb-stopped 0 registers 4 + wait-for 0= abort" a USB controller does not start"
  controller usb-ports @ 1+ 1 ?do port-power i controller root-port port-write loop ;
: start-controller ( device controller -- ) tuck find-registers  dup reset-controller run-controller ;
: start-usb { | device -- }
  -1 to device
  begin device next-device to device  device 0< 0=  usb-controllers max-controllers < and while
    device device-class $0c0330 = if
      device usb-controllers usb-controller ['] start-controller catch
      if 2drop else 1 +to usb-controllers then
    then
  repeat ;
