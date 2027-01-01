\ The drivers of USB controllers, a server for each. Besides messages, they wait for events of their controller.

\ ---- Starting. If the driver has started again, the kernel knows some disks already, and the process has a copy of that list.

8 8 table: expected-place                \ of these disks, and otherwise 0
: note-expected { | server -- }
  own-server to server
  drives 0 ?do
    i drive drive-server @ server =  i gone? 0= and if i drive drive-place @ else 0 then  i ['] expected-place need-entry !
  loop ;
: disks-expected? ( -- flag ) false ['] expected-place room-of 0 do i expected-place @ or loop 0<> ;
: disks-missing? ( -- flag )
  ['] expected-place room-of 0 do i expected-place @ ?dup if own-disk 0< if true unloop exit then then loop false ;
\ A disk that takes longer is not used. The time has to be shorter than the one that whoever asks for a file waits.
4000 constant disk-search
: await-expected { | start -- }
  uptime to start
  begin look-at-usb  disks-missing?  uptime start - disk-search < and while 20 pause-ms repeat ;
\ The kernel ignores those that it knows.
: tell-disks ( -- ) false to disks-untold  drives 0 ?do i drive drive-place @ ?dup if tell-disk then loop ;
\ What has changed while there was no driver. The kernel knows the other disks. DISKS-LISTED is that of the kernel when this process started.
: tell-changes ( -- )
  disks-listed 0= if exit then
  ['] expected-place room-of 0 do i expected-place @ ?dup if dup own-disk 0< if lose-disk else drop then then loop
  tell-disks ;
: begin-usb ( -- )
  note-expected  start-controller  ['] run-usb-disk begin-own-disks
  disks-expected? if await-expected else settle-usb then
  tell-changes  false to disks-untold ;

\ ---- At work: looking for new devices, and for keyboards and mice whose requests have failed

250 constant port-interval  1000 constant hub-interval
0 value ports-seen  0 value hubs-seen
: repair-input { device -- }
  device dev-endpoints @ 0 ?do
    i device >endpoint  dup input? if dup ep-failures @ else 0 then
    if dup recover  0 over ep-failures !  dup ring-bell then drop
  loop ;
: repair-inputs ( -- )
  ['] usb-device room-of 0 do i usb-device dup dev-slot @ if repair-input else drop then loop ;
: tend-usb ( -- )
  uptime ports-seen - port-interval > if look-at-controller repair-inputs  uptime to ports-seen then
  uptime hubs-seen - hub-interval > if look-at-hubs  uptime to hubs-seen then
  \ A disk can have moved to another port. The kernel has to know first that it was removed from the old one, so this looks at all ports again.
  disks-untold if look-at-usb tell-disks then ;

\ ---- What the command USB shows

200 buffer: shown
: add-shown ( text length -- ) shown append-text ;
: show-place { device -- }
  device dev-parent @ ?dup if recurse s" ." add-shown then  device dev-port @ n>text add-shown ;
: show-digits ( n -- ) base @ swap hex  $10000 + n>text 1 /string add-shown  base ! ;
: speed-name ( n -- text length )
  case full-speed of s" full" endof low-speed of s" low" endof high-speed of s" high" endof >r s" super" r> endcase ;
: purpose-name ( n -- text length )
  case for-disk-in of s"  disk" endof for-keyboard of s"  keyboard" endof for-mouse of s"  mouse" endof >r s" " r> endcase ;
: show-device { device -- text length }
  s" " shown place-text
  device dev-used @ 0= if shown count exit then
  s" port " add-shown  device show-place  s" : " add-shown
  device dev-name @ $ffff and show-digits  s" :" add-shown  device dev-name @ 16 rshift show-digits
  s"  " add-shown  device dev-speed @ speed-name add-shown  s"  speed" add-shown
  device dev-slot @ 0= if s"  does not work" add-shown then
  device dev-hub-ports @ if s"  hub" add-shown then
  device dev-endpoints @ 0 ?do i device >endpoint ep-purpose @ purpose-name add-shown loop
  shown count ;

: usb-reply ( text length code -- text length status )
  dup usb-show = if
    drop begin-request  0 number dup 0 ['] usb-device room-of within if usb-device show-device 0 else drop -1 no-text then exit
  then disk-reply ;
: attend-usb { xt -- } \ which answers messages
  begin
    uptime port-interval + true use-next-event if xt serve-message then
    ['] tend-usb catch drop
  again ;
: run-usb-driver ( -- ) begin-usb ['] usb-reply attend-usb ;

export run-usb-driver
