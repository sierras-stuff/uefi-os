\ USB, through an xHCI controller, which computers have had since about 2012. This file starts the controllers
\ and finds what is connected to them, also behind hubs. usb-disk.fs uses the disks, and
\ kernel/drivers/usb-input.fs keyboards and mice.
\
\ The kernel and a controller share rings in memory: pages with requests of 16 bytes. The kernel adds requests and
\ rings a bell, which is a register. The controller answers with events in a ring of its own. There is a ring
\ for commands to each controller, and one for each endpoint of a device, which is a channel for data in
\ one direction. Endpoint 1 is for control, in both directions, and every device has it.
\
\ The system starts from a USB disk before it can handle interrupts, so whoever waits looks for events itself. Later
\ the interrupts do that, too, and USB-POLLER keeps the two apart. All that waits is UNDISTURBED.

: pause-ms { n | start -- } uptime to start  begin uptime start - n > until ;
: new-pages { n | address -- address } \ all 0
  n pages to address  address 0= abort" there is no memory for USB"
  address n 4096 * erase  address ;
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
  cell: usb-registers                    \ the main ones
  cell: usb-interrupter                  \ those for events
  cell: usb-bells
  cell: usb-ports                        \ how many
  cell: context-bytes                    \ 32 or 64
  cell: usb-contexts                     \ a table with the memory of each device
  ring-bytes bytes: usb-commands
  ring-bytes bytes: usb-events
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
  cell: ep-handler                       \ a word that runs at the end of a request, or 0
  cell: ep-buffer                        \ for that word
  cell: ep-failures
end-structure endpoint-bytes
0 enum: for-control for-disk-in for-disk-out for-keyboard for-mouse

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
        endpoint ep-handler @ ?dup if endpoint swap execute then
      then
    endof
    33 of                                \ the end of a command. An old one no longer matters.
      event trb-address @ controller usb-asked @ = if
        control 24 rshift controller usb-answer-slot !
        event trb-status l@ 24 rshift controller usb-answer !
      then
    endof
  endcase ;
: new-event? ( controller -- flag )
  usb-events dup ring-place trb-control l@ 1 and  swap ring-cycle @ = ;
\ Tells the controller how far this is. Bit 3 allows the next interrupt.
: events-seen ( controller -- )
  dup usb-events ring-place 8 or  swap usb-interrupter @ 24 + usb-address! ;
: use-events { controller | events any -- }
  controller usb-events to events
  begin controller new-event? while
    events ring-place controller use-event  true to any
    1 events ring-index +!
    events ring-index @ ring-length = if
      0 events ring-index !  events ring-cycle @ 1 xor events ring-cycle !
    then
  repeat
  any if controller events-seen then ;
: poll-usb ( -- ) usb-controllers 0 ?do i usb-controller use-events loop ;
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
  endpoint ep-ring start-ring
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

\ ---- Setting up a device. Its configuration is a list of descriptions, each with its length and type. One for an
\ interface says what the next endpoints are good for.

0 value purpose-here                     \ of the current interface: disk, keyboard, mouse, or 0
0 value interface-here
: note-interface { text -- }
  text 2 + c@ to interface-here  0 to purpose-here
  text 3 + c@ if exit then               \ another variant of the same one
  text 5 + 3 from-big case
    $080650 of for-disk-in endof         \ the usual commands, sent in the simple way
    $030101 of for-keyboard endof        \ those that work without a description of their messages
    $030102 of for-mouse endof
    0 swap
  endcase to purpose-here ;
: exponent ( n -- n ) 0 begin over 1 > while 1+ swap 2/ swap repeat nip ;
: interval { n device -- n } \ as a power of 2, in eighths of a millisecond
  device dev-speed @ high-speed < if n 8 * exponent 3 max 10 min else n 1- 0 max 15 min then ;
: note-endpoint { text device | in kind endpoint purpose -- }
  text 2 + c@ $80 and to in  text 3 + c@ 3 and to kind  purpose-here to purpose
  purpose 0= if exit then
  purpose for-disk-in = if
    kind 2 <> if exit then  in 0= if for-disk-out to purpose then
  else kind 3 <> in 0= or if exit then then
  device dev-endpoints @ max-endpoints = if exit then
  device dev-endpoints @ device >endpoint to endpoint  endpoint endpoint-bytes erase
  device endpoint ep-device !  purpose endpoint ep-purpose !  interface-here endpoint ep-interface !
  text 2 + c@ 15 and 2* in if 1+ then endpoint ep-number !
  kind in if 4 + then endpoint ep-type !
  text 4 + w@ $7ff and endpoint ep-packet !
  kind 3 = if text 6 + c@ device interval endpoint ep-interval ! then
  endpoint ep-ring new-ring  1 device dev-endpoints +! ;
: note-burst { text device -- } \ a device with USB 3 has this after an endpoint
  purpose-here 0<>  device dev-endpoints @ 1 > and if
    text 2 + c@  device dev-endpoints @ 1- device >endpoint ep-burst !
  then ;
: read-configuration { device | text length end -- number }
  2 9 device read-description 0= abort" a USB device does not describe itself"
  usb-memory 2 + w@ 2048 min to length
  2 length device read-description 0= abort" a USB device does not describe itself"
  usb-memory to text  text length + to end  0 to purpose-here
  begin text 2 + end < while
    text c@ 2 <  text dup c@ + end > or if end to text else
      text 1+ c@ case
        4 of text note-interface endof
        5 of text device note-endpoint endof
        $30 of text device note-burst endof
      endcase
      text c@ +to text
    then
  repeat usb-memory 5 + c@ ;
: configure { device | number -- }
  device read-configuration to number
  device dev-endpoints @ 1 > if
    device fill-device
    device dev-endpoints @ 1 ?do i device >endpoint fill-endpoint loop
    input-context set-endpoints device device-command succeeded <> abort" a USB device cannot be set up"
  then
  0 9 number 0 0 device control 0= abort" a USB device cannot be turned on" ;

: first-packet ( speed -- n ) case low-speed of 8 endof full-speed of 8 endof high-speed of 64 endof 512 swap endcase ;
: start-device { device | endpoint controller packet -- }
  device dev-controller @ to controller
  0 enable-slot controller usb-command succeeded <> abort" the USB controller accepts no more devices"
  controller usb-answer-slot @ device dev-slot !
  1 new-pages device dev-memory !
  device dev-memory @  device dev-slot @ cells controller usb-contexts @ +  !
  0 device >endpoint to endpoint  endpoint endpoint-bytes erase
  device endpoint ep-device !  1 endpoint ep-number !  4 endpoint ep-type !
  device dev-speed @ first-packet endpoint ep-packet !
  endpoint ep-ring new-ring  1 device dev-endpoints !
  device fill-device  endpoint fill-endpoint
  input-context address-device device device-command succeeded <> abort" a USB device does not answer"
  10 pause-ms
  \ The first eight bytes tell how large a packet can be, and the rest may not fit before that is known.
  1 8 device read-description 0= abort" a USB device does not describe itself"
  usb-memory 7 + c@ to packet
  device dev-speed @ full-speed =  packet 8 <> and  packet 8 65 within and if
    packet endpoint ep-packet !
    device fill-device  endpoint fill-endpoint  input-context change-device device device-command drop
  then
  1 18 device read-description 0= abort" a USB device does not describe itself"
  usb-memory 8 + l@ device dev-name ! ;

\ ---- Hubs. They answer to requests about each port.

9 constant hub-class
: hub-request ( request feature port device -- ok? ) >r >r >r >r $23 r> r> r> 0 r> control ;
: set-feature   { feature port device -- } 3 feature port device hub-request drop ;
: clear-feature { feature port device -- } 1 feature port device hub-request drop ;
 1 constant port-connected  2 constant port-enabled     \ in the status
 4 constant feature-reset  8 constant feature-power  16 constant feature-changed  20 constant feature-was-reset
: hub-port { port device -- status }
  $a3 0 0 port 4 device control if usb-memory l@ else 0 then ;
: start-hub { device | type power-time -- }
  device dev-speed @ super-speed < if $29 else $2a then to type
  $a0 6 type 8 lshift 0 8 device control 0= abort" a USB hub does not describe itself"
  usb-memory 2 + c@ 15 min  device dev-hub-ports !
  usb-memory 3 + w@ 5 rshift 3 and
  device dev-speed @ high-speed = if device dev-think-time ! else drop then
  usb-memory 5 + c@ 2* 100 + to power-time
  device fill-device
  input-context set-endpoints device device-command succeeded <> abort" a USB hub cannot be set up"
  device dev-speed @ super-speed < 0= if $20 12 device dev-depth @ 0 0 device control drop then
  device dev-hub-ports @ 0 ?do feature-power i 1+ device set-feature loop
  power-time pause-ms ;
\ A plug makes bad contact at first, so the standard asks for this time before a device is used.
100 constant plug-time
\ Resetting a port turns it on. Returns the speed of what is there, or 0.
: reset-hub-port { port device | start status -- speed }
  plug-time pause-ms
  feature-reset port device set-feature  uptime to start
  begin
    10 pause-ms  port device hub-port to status
    status 1 feature-was-reset lshift and 0=
  while uptime start - 800 > if 0 exit then repeat
  feature-was-reset port device clear-feature  feature-changed port device clear-feature  20 pause-ms
  port device hub-port to status
  status port-enabled and 0= if 0 exit then
  device dev-speed @ super-speed < 0= if device dev-speed @ exit then
  status $200 and if low-speed exit then  status $400 and if high-speed else full-speed then ;

\ ---- The ports of a controller

: root-port ( port controller -- address ) usb-registers @ swap 1- 16 * + $400 + ;
$e00c200 constant port-settings          \ Writing 1 to most other bits changes something.
$20000 constant port-changed  $200000 constant port-was-reset  $10 constant port-reset  $200 constant port-power
: port-write ( bits address -- ) dup l@ port-settings and rot or swap l! ;
: port-speed ( address -- n ) l@ 10 rshift 15 and ;
: reset-root-port { address | start -- speed }
  \ Those with USB 3 turn themselves on.
  address l@ port-enabled and if address port-speed exit then
  plug-time pause-ms  address l@ port-connected and 0= if 0 exit then
  port-reset address port-write  uptime to start
  begin address l@ port-was-reset and 0= while uptime start - 800 > if 0 exit then repeat
  \ The reset itself can look like a new connection.
  port-was-reset port-changed or address port-write  20 pause-ms
  address l@ port-enabled and if address port-speed else 0 then ;

\ ---- Adding and removing devices

: do-nothing ( device -- ) drop ;
' do-nothing value use-device            \ usb-disk.fs and usb-input.fs change these, which get each device
' do-nothing value forget-device
: prepare { device | hub -- } \ all that can go wrong
  device start-device
  usb-memory 4 + c@ hub-class = to hub
  device configure
  hub if device start-hub else device use-device execute then ;
: disable { device | slot -- }
  device dev-slot @ to slot
  slot if
    0 disable-slot device device-command drop
    0 device dev-controller @ usb-contexts @ slot cells + !
  then  0 device dev-slot ! ;
: free-device { device -- }
  device disable  false device dev-used !
  device dev-memory @ ?dup if 1 free-pages then
  device dev-endpoints @ 0 ?do
    i device >endpoint ep-ring ring-memory @ ?dup if 1 free-pages then
    i device >endpoint ep-buffer @ ?dup if 1 free-pages then
  loop ;

: known-device { port parent controller | device -- device | 0 }
  max-devices 0 do
    i usb-device to device
    device dev-used @  device dev-port @ port = and  device dev-parent @ parent = and
    device dev-controller @ controller = and if device exit then
  loop 0 ;
: unused-device ( -- device | 0 )
  max-devices 0 do i usb-device dev-used @ 0= if i usb-device unloop exit then loop 0 ;
\ A slow device behind a fast hub needs that hub to translate.
: translator { speed port parent -- n }
  parent 0=  speed high-speed < 0= or if 0 exit then
  parent dev-speed @ high-speed = if parent dev-slot @ port 8 lshift or else parent dev-translator @ then ;
: hub-route { port parent -- route }
  parent 0= if 0 exit then
  port 15 min  parent dev-depth @ 4 * lshift  parent dev-route @ or ;
\ One that does not work stays in the table, so that it is not tried again before it is connected anew.
: add-device { speed port parent controller | device -- }
  unused-device to device  device 0= if exit then
  device device-bytes erase
  controller device dev-controller !  parent device dev-parent !  port device dev-port !
  speed device dev-speed !
  parent if parent dev-root @ parent dev-depth @ 1+ else port 0 then  device dev-depth !  device dev-root !
  port parent hub-route device dev-route !
  speed port parent translator device dev-translator !
  true device dev-used !
  speed if device ['] prepare catch if drop device disable then then ;
: remove-device { device -- }
  max-devices 0 do                       \ first what is connected to it
    i usb-device dev-used @  i usb-device dev-parent @ device = and if i usb-device recurse then
  loop
  device forget-device execute  device free-device ;

\ These look for what has changed. After a hub was added, it is looked at in the same round if it is further
\ behind in the table, and otherwise in the next one.
0 value usb-changes                      \ counts, so that a word can wait until all is quiet
: look-at { status changed? port parent controller | device -- status needs-reset? }
  port parent controller known-device to device
  status port-connected and 0= changed? or  device 0<> and if
    device remove-device  1 +to usb-changes  0 to device
  then
  status  status port-connected and 0<> device 0= and  dup if 1 +to usb-changes then ;
: look-at-root { port controller | address changed? -- }
  port controller root-port to address  address l@ port-changed and 0<> to changed?
  changed? if port-changed address port-write then
  address l@ changed? port 0 controller look-at nip if
    address reset-root-port port 0 controller add-device
  then ;
: look-at-hub ( device -- )
  undisturbed { device | status changed? -- }
  device dev-hub-ports @ 1+ 1 ?do
    i device hub-port to status  status 1 feature-changed lshift and 0<> to changed?
    changed? if feature-changed i device clear-feature then
    status changed? i device device dev-controller @ look-at nip if
      i device reset-hub-port i device device dev-controller @ add-device
    then
  loop ;
: look-at-controller ( controller -- )
  undisturbed { controller -- }
  controller usb-ports @ 1+ 1 ?do i controller look-at-root loop ;
: look-at-controllers ( -- ) usb-controllers 0 ?do i usb-controller look-at-controller loop ;
: look-at-hubs ( -- )
  max-devices 0 do
    i usb-device dev-used @  i usb-device dev-hub-ports @ 0<> and if i usb-device look-at-hub then
  loop ;
: look-at-usb ( -- ) look-at-controllers look-at-hubs ;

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

: give-memory { controller base | sizes n table -- } \ what the controller needs for itself
  1 new-pages dup controller usb-contexts !  controller usb-registers @ $30 + usb-address!
  base 8 + l@ to sizes  sizes 21 rshift 31 and 5 lshift  sizes 27 rshift 31 and or to n
  n 0= if exit then
  n 511 + 512 / new-pages to table
  n 0 do 1 new-pages table i cells + ! loop
  table controller usb-contexts @ ! ;
: give-rings { controller | events table -- }
  controller usb-commands new-ring
  controller usb-commands ring-memory @ 1 or  controller usb-registers @ $18 + usb-address!
  controller usb-events new-ring  controller usb-events ring-memory @ to events
  1 new-pages to table  events table !  ring-length table 8 + l!
  1 controller usb-interrupter @ 8 + l!
  controller events-seen
  table controller usb-interrupter @ 16 + usb-address! ;

\ Bits of the command and the status
1 constant usb-run  2 constant usb-reset  1 constant usb-stopped  $800 constant usb-not-ready
: start-controller { device controller | base registers -- }
  device controller usb-pci !
  device 0 device-area to base  base 0= abort" a USB controller has no registers"
  device take-ports  device enable-device  base $10000 map-device drop
  base c@ base + to registers  registers controller usb-registers !
  base $18 + l@ -32 and base + 32 + controller usb-interrupter !
  base $14 + l@ -4 and base + controller usb-bells !
  base 4 + l@ 24 rshift controller usb-ports !
  base 16 + l@ 4 and if 64 else 32 then controller context-bytes !
  base take-over
  registers l@ usb-run invert and registers l!
  usb-stopped usb-stopped registers 4 + wait-for 0= abort" a USB controller does not stop"
  registers l@ usb-reset or registers l!  2 pause-ms
  usb-reset 0 registers wait-for  usb-not-ready 0 registers 4 + wait-for  and
  0= abort" a USB controller does not start"
  registers 8 + l@ 1 and 0= abort" a USB controller needs larger pages"
  usb-memory 0= if 1 new-pages to usb-memory  1 new-pages to input-context then
  input-context beyond-32-bits?  base 16 + l@ 1 and 0= and abort" a USB controller cannot reach the memory"
  base 4 + l@ 255 and max-devices min  registers $38 + l!
  controller base give-memory  controller give-rings
  registers l@ usb-run or registers l!
  usb-stopped 0 registers 4 + wait-for 0= abort" a USB controller does not start"
  controller usb-ports @ 1+ 1 ?do port-power i controller root-port port-write loop ;
: start-usb { | device -- }
  -1 to device
  begin device next-device to device  device 0< 0=  usb-controllers max-controllers < and while
    device device-class $0c0330 = if
      device usb-controllers usb-controller ['] start-controller catch
      if 2drop else 1 +to usb-controllers then
    then
  repeat ;

\ Devices take a while to appear, and those behind a hub even longer. This waits until nothing has changed for
\ some time.
300 constant quiet-time
: settle-usb { | seen start -- }
  usb-controllers 0= if exit then
  uptime to start
  begin
    usb-changes to seen  look-at-usb
    usb-changes seen <> if uptime to start then
    uptime start - quiet-time <
  while 20 pause-ms repeat ;
