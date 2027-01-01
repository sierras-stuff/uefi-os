\ What the kernel does for USB: it finds the controllers, takes them from the firmware, and lets them interrupt. All else is the
\ work of a server for each controller (user/drivers/usb.fs). They are of the kind called xHCI, which computers have had since
\ about 2012.

8 constant max-controllers
structure
  cell: usb-pci                          \ its number as a PCI device
  cell: usb-base                         \ registers that say what it can do
  cell: usb-registers                    \ the main ones
  cell: usb-messages                     \ whether it can interrupt
  cell: usb-server                       \ its driver
end-structure controller-bytes
max-controllers controller-bytes table: usb-controller
0 value usb-controllers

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

: find-registers { device controller | base registers -- }
  controller controller-bytes erase  device controller usb-pci !
  device 0 device-area to base  base 0= abort" a USB controller has no registers"
  device take-ports  device enable-device  base $10000 map-device drop
  base controller usb-base !
  base c@ base + to registers  registers controller usb-registers !
  base take-over
  device 4 pci@ $fffb and  device 4 pci! ;                 \ It no longer uses the memory of the firmware.
: find-controllers { | device -- }
  -1 to device
  begin device next-device to device  device 0< 0=  usb-controllers max-controllers < and while
    device device-class $0c0330 = if
      device usb-controllers usb-controller ['] find-registers catch
      if 2drop else 1 +to usb-controllers then
    then
  repeat ;

\ ---- Interrupts. PCI cards send them as messages: they write to an address of the interrupt controller. What to write is in
\ their settings, or for the newer variant in a table in their memory. Only the kernel can set this, as such a message can
\ have the number of any interrupt.
\
\ The interrupt itself has nothing to do. It ends the pause of the processor, so that SCHEDULE looks at once whether the
\ driver can go on. Without it, that happens at the next one of the timer.

13 constant usb-irq
5 constant message-kind  $11 constant message-table-kind
: find-ability { kind device | place -- place | 0 } \ in a list that starts at $34
  device 4 pci@ $100000 and 0= if 0 exit then
  device $34 pci@ 252 and to place
  48 0 do
    place 0= if 0 exit then
    device place pci@ 255 and kind = if place exit then
    device place pci@ 8 rshift 252 and to place
  loop 0 ;
: message-address ( -- n ) this-cpu 12 lshift $fee00000 or ;
: use-message { vector device place | control -- }
  device place pci@ to control
  message-address device place 4 + pci!
  control $800000 and if                 \ The address has 64 bits.
    0 device place 8 + pci!  vector device place 12 + pci!
  else vector device place 8 + pci! then
  control $700000 invert and $10000 or  device place pci! ;
: use-message-table { vector device place | entry -- }
  device place 4 + pci@ to entry
  device entry 7 and device-area entry -8 and +  16 map-device to entry
  device place pci@ $c0000000 or  device place pci!        \ on, but nothing is sent yet
  message-address entry l!  0 entry 4 + l!  vector entry 8 + l!  0 entry 12 + l!
  device place pci@ $40000000 invert and  device place pci! ;
: connect-message { vector device | place -- ok? }
  message-kind device find-ability to place
  place if vector device place use-message else
    message-table-kind device find-ability to place
    place 0= if false exit then  vector device place use-message-table
  then
  device 4 pci@ $ffff and $400 or  device 4 pci!  true ;   \ not over a wire as well

: connect-messages ( -- )
  ['] ignore-irq usb-irq cells irq-words + !  usb-irq (connect-interrupt) { vector }
  usb-controllers 0 ?do
    vector i usb-controller usb-pci @ connect-message i usb-controller usb-messages !
  loop ;
: start-messages ( -- ) usb-controllers if connect-messages then ;

find-controllers start-messages
export usb-controllers
