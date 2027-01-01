\ Disks that go away, and what is connected to the USB controllers.

\ A disk was removed. If it is connected again, or another one at its place, that must not get the commands for the first.
: lose-disk ( place -- ) refuse-disk ;
: lose-disk-for { place -- }
  caller-device drop
  drives 0 ?do
    i drive drive-server @ caller-server =  i drive drive-place @ place = and if 0 i drive drive-place ! then
  loop ;
1 0 ' lose-disk-for service-by lose-disk

\ The table of devices is in the process of the driver. It answers to USB-SHOW and a number with a line about the device
\ of this number in its table, which is empty if there is none, and to a number after the last one with -1.
8 constant max-usb
max-usb cells buffer: usb-list
0 value usb-count
: add-usb ( server -- ) usb-count max-usb = if drop exit then  usb-count cells usb-list + !  1 +to usb-count ;
' add-usb s" usb devices" driver-jobs add-name

: show-devices { server | n -- }
  begin n 1  here 0 usb-show server ask-with 0< 0= while  dup if type cr else 2drop then  1 +to n repeat 2drop ;
: usb ( -- )
  alone usb-count 0= if ." There is no USB controller." cr exit then
  usb-count 0 ?do i cells usb-list + @ show-devices loop ;

export lose-disk usb-count
forth-list move-words usb
