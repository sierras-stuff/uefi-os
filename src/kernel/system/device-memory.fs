\ Memory for the device of a driver in user mode, and waiting until the device changes it. The address is the same for the
\ driver and the device. UNSHARE-MEMORY gives it back.

: device-pages ( n -- address ) true abort" only a driver has a device" ;
: new-device-pages { n server | address -- address }
  caller-device drop
  n server caller share to address
  address n caller device-may-use  address ;
: device-pages-for ( n -- address ) 0 new-device-pages ;
1 1 ' device-pages-for service-by device-pages

\ The same, and the server that has sent the current message can use the memory, too.
: device-pages-for-sender ( n -- address ) device-pages ;
: sender-server ( -- server )
  current-message message-from @
  dup process-exists? if process-server @ else drop 0 then
  dup 0= abort" only a server can ask for that" ;
: device-pages-sender-for ( n -- address ) sender-server new-device-pages ;
1 1 ' device-pages-sender-for service-by device-pages-for-sender

\ A server counts as working until this time, and so does one that waits for it. Otherwise it would seem to hang.
: note-busy { time server | message sender -- }
  time server server-worked !
  server server-process @ message-taken oldest-to to message
  message 0= if server server-process @ message-sent oldest-to to message then
  message 0= if exit then
  message message-from @ to sender
  sender process-exists? if sender process-server @ ?dup if time swap server-worked ! then then ;

\ Waits for a change in memory (see CHANGES? in servers.fs), for a message, or until this time. Returns whether there is
\ a message. The memory has to be from DEVICE-PAGES or SHARE-PAGES.
: wait-changes ( items bytes time -- message? ) true abort" only a server can wait for changes" ;
: check-items ( items bytes -- )
  bounds ?do  i @ 3 and  i @ 4 caller has-shared? 0=  or abort" that memory is not shared any more"  16 +loop ;
$7fffffffffffffff constant whenever      \ a time for those that wait without a limit
\ The same for a driver in the middle of something, which waits only for its device. It does not count as one that hangs.
: wait-device ( items bytes time -- ) wait-changes ;
: wait-for-changes { items bytes time messages? | server -- message? }
  caller-server to server  0 server server-change-count !  0 server server-wake !
  bytes 0<  bytes 15 and or abort" each change to wait for needs an address and a number"
  messages? if caller drop-old else caller-device drop  uptime server note-busy then
  items bytes borrow drop to items  items bytes check-items
  messages? if message?-for if true exit then then
  items bytes changes?  uptime time < 0= or if false exit then
  need-server-task
  items  bytes server server-changes need-memory  bytes move  bytes 16 / server server-change-count !
  time 1 max dup server server-wake !  caller process-quiet !  not-yet ;
: wait-changes-for ( items bytes time -- message? ) true wait-for-changes ;
: wait-device-for ( items bytes time -- ) false wait-for-changes drop ;
3 1 ' wait-changes-for service-by wait-changes
3 0 ' wait-device-for service-by wait-device
\ The memory may have come from a process that ends. Those who wait for a change there have to notice that.
: wake-waiting { process | server -- }
  server-count 0 ?do
    i nth-server to server
    server server-change-count @ 0<>  server server-process @ 0<> and if false server server-process @ process-quiet ! then
  loop ;
' wake-waiting when-process-ends

\ ---- Showing the devices of drivers, and what the IOMMU has kept away

: .fault ( address device access -- )
  ."   blocked: " swap .device
  case fault-read of ."  reading" endof  fault-write of ."  writing" endof  ."  reading or writing" endcase
  ."  address $" 16 .hex cr ;
: .server ( server -- )
  dup server-driver @ if ." the driver " server-driver @ driver-name count type else server-main @ .word then ;
: .used { used -- }
  used used-device @ .device  ."  belongs to " used used-by @ process-server @ .server
  used used-unit @ if ." , and only reaches its memory" else ." , and can reach all memory" then cr ;
: iommu ( -- )
  alone cr
  unit-count 0= if ." This computer has no IOMMU that the OS knows." cr then
  unit-count 0 ?do
    ." unit " i 0 .r  i nth-unit unit-table @ if ." : on" else ." : off" then
    i nth-unit usable-unit? 0= if ." , cannot be used" then cr
    i nth-unit ['] .fault each-fault
  loop
  ['] nth-used room-of 0 do i nth-used used-by @ if i nth-used .used then loop ;

export device-pages device-pages-for-sender wait-changes wait-device whenever iommu
