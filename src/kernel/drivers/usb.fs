\ What the kernel does for USB. All else is in user mode: a server for each controller (user/drivers/usb.fs).
\ The controllers are of the kind called xHCI, which computers have had since about 2012.
\
\ A controller notes all that happens in one ring in memory, also the reports of keyboards and mice. Ctrl-C has to work while a
\ word runs that lets no server go on. So that ring belongs to the kernel, which looks at it during the interrupt (usb-input.fs).

\ Some controllers only keep the lower half until the upper half is written.
: usb-address! ( n address -- ) 2dup l!  swap 32 rshift swap 4 + l! ;

\ ---- Rings: pages with requests of 16 bytes, or with events. Each has an address, 32 bits with its state, and 32 bits with its type
\ and flags. Its lowest bit tells whether it is new. What that is changes each time the ring starts again.

256 constant ring-length
structure
  cell: ring-memory
  cell: ring-index                       \ where the next one goes, or comes from
  cell: ring-cycle                       \ what is new
end-structure ring-bytes
0 offset: trb-address  8 offset: trb-status  12 offset: trb-control
: trb ( n memory -- address ) swap 16 * + ;
: >type ( n -- bits ) 10 lshift ;
: trb-type ( address -- n ) trb-control l@ 10 rshift 63 and ;
: trb-result ( address -- n ) trb-status l@ 24 rshift ;
$20 constant tell-me                     \ in the flags: cause an event at the end
32 constant request-ended  33 constant command-ended     \ types of events
1 constant succeeded  6 constant stalled  13 constant was-short    \ results. 0 means that none came.

: start-ring { ring -- }
  ring ring-memory @ 4096 erase  0 ring ring-index !  1 ring ring-cycle ! ;
: ring-place ( ring -- address ) dup ring-index @ swap ring-memory @ trb ;

\ ---- The controllers

8 constant max-controllers
structure
  cell: usb-pci                          \ its number as a PCI device
  cell: usb-base                         \ registers that say what it can do
  cell: usb-registers                    \ the main ones
  cell: usb-interrupter                  \ those for events
  ring-bytes bytes: usb-events
  cell: usb-event-table                  \ tells the controller where that ring is
  cell: usb-listens                      \ whether the driver has started it
  cell: usb-messages                     \ whether it can interrupt
  cell: usb-heard                        \ whether it has
  cell: usb-server                       \ its driver
  cell: usb-kept                         \ a page with events for the driver
  cell: usb-kept-in  cell: usb-kept-out  \ how many have come and gone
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
  base $18 + l@ -32 and base + 32 + controller usb-interrupter !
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

\ ---- The ring for events

: new-event? ( controller -- flag )
  usb-events dup ring-place trb-control l@ 1 and  swap ring-cycle @ = ;
\ Tells the controller how far this is. Bit 3 allows the next interrupt.
: events-seen ( controller -- )
  dup usb-events ring-place 8 or  swap usb-interrupter @ 24 + usb-address! ;
\ The memory of this ring is never freed, and stays the same when the controller starts again.
2 constant event-pages
: event-memory { controller -- address }
  controller usb-events ring-memory @ 0= if
    event-pages pages dup 0= abort" there is no memory for USB"
    dup controller usb-events ring-memory !  4096 + controller usb-event-table !
  then controller usb-events ring-memory @ ;
\ The controller looks at this memory at once.
: start-events { controller | events table -- }
  controller usb-events to events  events start-ring
  controller usb-event-table @ to table  events ring-memory @ table !  ring-length table 8 + l!
  200 controller usb-interrupter @ 4 + l!                  \ at most one interrupt in 50 microseconds
  1 controller usb-interrupter @ 8 + l!
  controller events-seen
  table controller usb-interrupter @ 16 + usb-address!
  controller usb-messages @ if 2 controller usb-interrupter @ bits-on then
  true controller usb-listens ! ;

find-controllers
export usb-controllers
