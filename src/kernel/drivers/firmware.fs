\ The firmware may use a device after the system has started, for example a USB keyboard in its menus. Before a driver gets such a
\ device, the kernel asks the firmware to stop. That can need settings of the device that drivers cannot change. So far, this is
\ only known for USB controllers of the kind called xHCI.

$0c0330 constant xhci-class
: wait-for { bits wanted address | start -- ok? } \ until these bits are as wanted
  uptime to start
  begin address l@ bits and wanted <> while uptime start - 1000 > if false exit then repeat true ;

\ This asks it to stop. The registers for that are in a list of additional features, each with its number
\ and the distance to the next one, in steps of 4 bytes.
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

: take-controller { device | base -- }
  device 0 device-area to base  base 0= abort" a USB controller has no registers"
  device take-ports  device enable-device  base $10000 map-device drop
  base take-over
  device 4 pci@ $fffb and  device 4 pci! ;                 \ It no longer uses the memory of the firmware.
: take-from-firmware ( device -- ) dup device-class xhci-class = if take-controller else drop then ;
