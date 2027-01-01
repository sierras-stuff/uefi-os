\ USB devices: setting them up, hubs, and noticing what was connected or removed. usb.fs has the words that talk
\ to them.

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
\ Keyboards and mice have a special ring (kernel/drivers/usb-input.fs). Until that file is loaded, they are not used.
: make-ring ( endpoint -- ) ep-ring new-ring ;
' make-ring value input-ring
: free-ring ( endpoint -- ) ep-ring ring-memory @ ?dup if 1 old-pages then ;
' free-ring value drop-input-ring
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
  endpoint dup input? if input-ring execute else ep-ring new-ring then  1 device dev-endpoints +! ;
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

\ ---- Turning on a port of a controller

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
: free-device { device -- } \ its memory and its place
  false device dev-used !
  device dev-memory @ ?dup if 1 old-pages then
  device dev-endpoints @ 0 ?do
    i device >endpoint  dup input? if drop-input-ring execute else free-ring then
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
  device forget-device execute  device disable  device free-device ;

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
: look-at-controllers ( -- )
  usb-controllers 0 ?do i usb-controller  dup usb-listens @ if look-at-controller else drop then loop ;
: look-at-hubs ( -- )
  max-devices 0 do
    i usb-device dev-used @  i usb-device dev-hub-ports @ 0<> and if i usb-device look-at-hub then
  loop ;
: look-at-usb ( -- ) look-at-controllers look-at-hubs ;

\ All that a controller had from here. It must have been reset.
: forget-controller { controller -- }
  false controller usb-listens !
  max-devices 0 do
    i usb-device  dup dev-used @ over dev-controller @ controller = and if free-device else drop then
  loop
  controller usb-commands ring-memory @ ?dup if 1 old-pages  0 controller usb-commands ring-memory ! then
  controller usb-contexts @ ?dup if 1 old-pages  0 controller usb-contexts ! then
  controller usb-spare @ ?dup if controller usb-spare-pages @ old-pages  0 controller usb-spare ! then ;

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
