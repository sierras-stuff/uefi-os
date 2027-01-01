\ The drivers of USB controllers in user mode, a server for each. They run the same words as the kernel does when the system
\ starts (kernel/system/usb.fs, usb-devices.fs, usb-disk.fs), with other words for what only the kernel can do
\ (kernel/system/usb-servers.fs). A server starts its controller again, and finds all devices again.

\ ---- Memory for the controller. It takes 32 pages at a time, as most requests are for a single one. Free pages form a list.

32 constant pages-at-once
0 value spare-page
: keep-page ( address -- ) spare-page over ! to spare-page ;
: take-page ( -- address )
  spare-page 0= if pages-at-once device-pages pages-at-once 0 do dup i 4096 * + keep-page loop drop then
  spare-page dup @ to spare-page  dup 4096 erase ;
: take-pages ( n -- address ) dup 1 = if drop take-page else device-pages then ;
: return-pages ( address n -- ) 1 = if keep-page else unshare-memory then ;

\ ---- Instead of the words that the kernel uses

0 value my-controller
create my-event 16 allot
: use-next-event ( time messages? -- message? )
  next-usb-event { address rest kind }
  kind 1 = if address my-event !  rest my-event cell+ !  my-event my-controller use-event then  kind 0< ;
: wait-event-briefly ( -- ) uptime 10 + false use-next-event drop ;
\ With MS, nothing would wake a server that nobody waits for.
: wait-ms ( n -- ) uptime + begin dup uptime > while dup false use-next-event drop repeat drop ;
: take-input-ring { endpoint -- }
  endpoint ep-packet @ endpoint ep-purpose @ new-usb-input endpoint ep-ring ring-memory !
  0 endpoint ep-ring ring-index !  1 endpoint ep-ring ring-cycle ! ;
: return-input-ring ( endpoint -- ) ep-ring ring-memory @ ?dup if drop-usb-input then ;
: begin-events ( controller -- ) drop begin-usb-events ;

: use-own-words ( -- )
  ['] take-pages to page-source  ['] return-pages to page-return  ['] wait-ms to pauser
  ['] begin-events to give-events  ['] wait-event-briefly to usb-poller
  ['] take-input-ring to input-ring  ['] return-input-ring to drop-input-ring
  ['] use-any-device to use-device  ['] lose-usb-disk to disk-lost ;

\ ---- Starting

: own-usb-controller { | device -- controller | 0 }
  own-device to device
  usb-controllers 0 ?do i usb-controller usb-pci @ device = if i usb-controller unloop exit then loop 0 ;
: disks-missing? ( -- flag )
  drives 0 ?do
    i my-controller usb-disk?  i drive drive-memory @ 0<> and  if i disk-device 0= if true unloop exit then then
  loop false ;
\ A disk that takes longer is not used. The time has to be shorter than the one that whoever asks for a file waits.
4000 constant disk-search
: find-own-disks { | start -- }
  false to adds-disks  true to accepts-disks  uptime to start
  begin look-at-usb  disks-missing?  uptime start - disk-search < and while 20 pause-ms repeat
  false to accepts-disks ;
: begin-usb-driver ( -- )
  own-usb-controller dup 0= abort" this server has no USB controller" to my-controller
  use-own-words
  0 usb-device usb-table-bytes erase  0 to usb-memory
  usb-controllers 0 ?do false i usb-controller usb-listens ! loop  true my-controller usb-listens !
  my-controller reset-controller  start-access  my-controller run-controller
  find-own-disks ;

\ ---- At work

: usb-reply ( text length code -- text length status )
  dup usb-show = if
    drop begin-request  0 number dup 0 max-devices within 0= abort" there is no such USB device"
    usb-device device-bytes 0 exit
  then disk-reply ;
: attend-usb { xt -- } \ which answers messages
  begin
    uptime port-interval + true use-next-event if xt serve-message then
    ['] tend-usb catch drop
  again ;
: run-usb-driver ( -- ) begin-usb-driver ['] usb-reply attend-usb ;

server: usb-driver   run-usb-driver
server: usb-driver-2 run-usb-driver
server: usb-driver-3 run-usb-driver
server: usb-driver-4 run-usb-driver
server: usb-driver-5 run-usb-driver
server: usb-driver-6 run-usb-driver
server: usb-driver-7 run-usb-driver
server: usb-driver-8 run-usb-driver
create usb-drivers  usb-driver , usb-driver-2 , usb-driver-3 , usb-driver-4 ,
  usb-driver-5 , usb-driver-6 , usb-driver-7 , usb-driver-8 ,      \ MAX-CONTROLLERS of them
: nth-usb-driver ( n -- server ) cells usb-drivers + @ ;

\ ---- Giving the controllers to the servers, and taking one back if its server does not work

\ The controller may still know memory that others have now. So it only reaches memory again after it was reset.
: release-usb ( controller -- )
  undisturbed answers over usb-pci @ device-switch  dup reset-controller forget-controller ;
: keep-usb { n | controller server -- }
  ." The driver for USB stays in the kernel." cr
  n usb-controller to controller  n nth-usb-driver to server
  server stop-server
  controller ['] release-usb catch if drop then
  server take-disks
  controller ['] drive-usb catch if drop then ;
: serve-usb { n | controller server -- }
  n usb-controller to controller  n nth-usb-driver to server
  controller usb-pci @ server server-pci !
  controller ['] release-usb catch if drop n keep-usb exit then
  \ Memory for a process can be anywhere.
  controller far-memory? 0= if n keep-usb exit then
  server controller usb-server !
  drives 0 ?do i controller usb-disk? if server i drive drive-server ! then loop
  server watch-server ;
: usb-works? { server -- flag } 0 1 here 0 usb-show server ask-with 2drop drop  server server-works? ;
: check-usb { n | server -- }
  n nth-usb-driver to server
  n usb-controller usb-server @ 0= if exit then
  server ['] usb-works? catch if drop false then 0= if n keep-usb then ;

: has-disks? ( n -- flag ) false swap nth-usb-driver drives 0 ?do dup i serves? if nip true swap then loop drop ;
: check-others ( -- ) usb-controllers 0 ?do i has-disks? 0= if i check-usb then loop ;
\ All start at the same time. The system only waits for those with disks.
: serve-all-usb ( -- )
  usb-controllers 0= if exit then
  usb-controllers 0 ?do i serve-usb loop
  usb-controllers 0 ?do i has-disks? if i check-usb then loop
  ['] check-others start-task drop ;
serve-all-usb

export usb-driver
