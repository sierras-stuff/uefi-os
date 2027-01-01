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

\ Waits for a change in memory (see CHANGES? in servers.fs), for a message, or until this time. Returns whether there is
\ a message. The memory has to be from DEVICE-PAGES or SHARE-PAGES.
: wait-changes ( items bytes time -- message? ) true abort" only a server can wait for changes" ;
: check-items ( items bytes -- )
  bounds ?do  i @ 3 and  i @ 4 caller has-shared? 0=  or abort" that memory is not shared any more"  16 +loop ;
: wait-changes-for { items bytes time | server -- message? }
  caller-server to server  0 server server-change-count !  0 server server-wake !
  bytes max-changes 16 * u>  bytes 15 and or abort" a server can only wait for 4 changes"
  caller drop-old
  items bytes borrow drop to items  items bytes check-items
  message?-for if true exit then
  items bytes changes?  uptime time < 0= or if false exit then
  need-server-task
  items server server-changes bytes move  bytes 16 / server server-change-count !
  time 1 max server server-wake !  not-yet ;
3 1 ' wait-changes-for service-by wait-changes

\ ---- Showing the devices of drivers, and what the IOMMU has kept away

: .fault ( fault -- )
  dup 8 + @ { fault what }
  ."   blocked: " what $ffff and .device
  what 62 rshift 1 and if ."  reading" else ."  writing" then  ."  address $" fault @ 12 rshift 12 lshift 16 .hex cr ;
: .used { used -- }
  used used-device @ .device  ."  belongs to " used used-by @ process-server @ server-main @ .word
  used used-unit @ if ." , and only reaches its memory" else ." , and can reach all memory" then cr ;
: iommu ( -- )
  alone cr
  unit-count 0= if ." This computer has no IOMMU that the OS knows." cr then
  unit-count 0 ?do
    ." unit " i 0 .r  i nth-unit unit-buses @ if ." : on" else ." : off" then
    i nth-unit unit-works? 0= if ." , cannot be used" then cr
    i nth-unit ['] .fault each-fault
  loop
  max-devices-used 0 do i nth-used used-by @ if i nth-used .used then loop ;

export device-pages device-pages-for-sender wait-changes iommu
