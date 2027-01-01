\ PCI devices for drivers in user mode. A server can have one. It reaches the registers, and the device reaches the memory
\ that both got for this (device-memory.fs). If there is an IOMMU, the kernel makes sure of the latter. Without one, the
\ driver has to be right about the addresses that it gives to the device.

24 constant max-devices-used
structure
  cell: used-device                      \ as in pci.fs
  cell: used-by                          \ a process, or 0
  cell: used-unit                        \ the IOMMU, or 0
  cell: used-pages                       \ its table of pages, or 0
end-structure used-size
max-devices-used used-size table: nth-used

: device-of { process -- used | 0 }
  process if max-devices-used 0 do i nth-used used-by @ process = if i nth-used exit then loop then  0 ;

\ ---- Its registers. Each device has up to six areas.

4 constant answers-memory   2 constant answers       \ in the setting at 4, whether it can access memory, and can be accessed
: device-switch { bits device -- } \ only these two
  device 4 pci@ $fff9 and bits or  device 4 pci! ;
: wide-area? ( device n -- flag ) 4 * 16 + pci@ 7 and 4 = ;        \ The address takes the place of two.
\ A device shows how large an area is if it gets ones instead of an address. Meanwhile, it must not answer.
: half-size { device place | before -- n }
  device place pci@ to before
  $ffffffff device place pci!  device place pci@  before device place pci! ;
: area-size { device n | place size -- bytes }
  n 4 * 16 + to place
  0 device device-switch
  device place half-size $fffffff0 and
  device n wide-area? if device place 4 + half-size 32 lshift else $ffffffff00000000 then or to size
  size negate ;
: area-page { device n -- page | 0 } device n device-area 12 rshift ;
\ A small area could be in the same page as one of another device, which the driver would reach as well.
: each-area { xt device | n -- } \ xt: device n --
  begin
    device n device-area if device n xt execute then
    device n wide-area? if 2 else 1 then +to n
  n 6 < 0= until ;
0 value page-wanted  0 value page-users
: count-page ( device n -- ) area-page page-wanted = if 1 +to page-users then ;
: check-page { page -- }
  page to page-wanted  0 to page-users
  -1 begin next-device dup 0< 0= while
    dup 12 pci@ 16 rshift 127 and 0= if ['] count-page over each-area then     \ not for bridges
  repeat drop
  page-users 1 > abort" the registers of that device share a page with others" ;
0 value area-user
: allow-area { device n | size -- }
  device n area-size to size
  size 4096 < if device n area-page check-page then
  device n device-area  size 4095 + 4096 /  area-user allow-device ;

\ ---- Giving a device to a process, and taking it away

: find-unused ( -- used )
  max-devices-used 0 do i nth-used used-by @ 0= if i nth-used unloop exit then loop
  true abort" too many drivers use devices" ;
: used-number ( used -- n ) 0 nth-used - used-size / 2 + ;         \ for the IOMMU, where 1 stands for all others
: give-device { device process | used unit -- }
  max-devices-used 0 do
    i nth-used used-by @ 0<>  i nth-used used-device @ device = and abort" another driver has that device"
  loop
  find-unused to used
  device find-unit to unit
  unit if unit usable-unit? if unit unit-starts? else false then 0= if 0 to unit then then
  0 device device-switch
  used used-size erase  device used used-device !  process used used-by !
  unit if
    unit used used-unit !  new-table used used-pages !
    used used-pages @ used used-number device unit restrict-device
  then
  process to area-user  ['] allow-area device each-area
  answers device device-switch ;
\ It no longer accesses memory after this, even if the driver had an error.
: take-device { process | used -- }
  process device-of to used  used 0= if exit then
  0 used used-device @ device-switch
  used used-unit @ if
    used used-device @ used used-unit @ block-device
    used used-pages @ used used-unit @ unit-levels free-tables
  then
  0 used used-by ! ;
' take-device when-process-ends

\ For a device that the kernel drives itself after all
: take-back-device { device | unit -- }
  device find-unit to unit
  unit if unit unit-table @ if device unit release-device then then
  device enable-device ;

\ The memory that the device of a process reaches. Without an IOMMU, there is nothing to do.
: for-pages { address n process xt | used -- }
  process device-of to used
  used if used used-unit @ 0= if 0 to used then then
  used 0= if exit then
  n 0 ?do address i 4096 * + used used-pages @ used used-unit @ xt execute loop
  used used-number used used-unit @ forget-pages ;
: device-may-use ( address n process -- ) ['] allow-page for-pages ;
: device-loses   ( address n process -- ) ['] forbid-page for-pages ;

\ Whether that is so already. There is nothing to do without an IOMMU.
: device-reaches? { address process | used -- flag }
  process device-of to used
  used if used used-unit @ 0= if 0 to used then then
  used 0= if true exit then
  address used used-pages @ used used-unit @ unit-levels entry-for @ 0<> ;

\ ---- Services for the driver

: own-device ( -- device | -1 ) -1 ;        \ -1 if the computer has no such device
: caller-device ( -- used ) caller device-of dup 0= abort" this process has no device" ;
: own-device-for ( -- device | -1 ) caller device-of ?dup if used-device @ else -1 then ;
0 1 ' own-device-for service-by own-device
: pci@-for { device offset -- n }
  device own-device-for <> abort" that is not the device of this driver"
  offset 0 256 within 0= offset 3 and or abort" a device has no such setting"  device offset pci@ ;
2 1 ' pci@-for service-by pci@
\ A device that was in use may still have addresses from before, so it only accesses memory once the driver has reset it.
: start-access ( -- ) true abort" only a driver has a device" ;
: start-access-for ( -- )
  caller-device drop  answers answers-memory or own-device-for device-switch ;
0 0 ' start-access-for service-by start-access
export own-device start-access
