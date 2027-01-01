\ The servers for NVMe disks (disks.fs). A server can only have one PCI device, so there is one for each controller.

: nvme-disk-of? { n controller -- flag }
  n drive drive-runner @ ['] run-nvme =  n drive drive-port @ controller = and ;
: own-controller { | device -- controller | 0 }
  own-device to device
  nvme-controllers 0 ?do i nvme-controller nvme-device @ device = if i nvme-controller exit then loop 0 ;
: run-nvme-driver { | controller -- }
  own-controller to controller  controller 0= if exit then
  controller stop-nvme  start-access     \ It forgets the memory of the kernel.
  nvme-pages device-pages controller nvme-memory !
  controller start-nvme
  ['] disk-reply serve-messages ;
server: nvme-driver run-nvme-driver
server: nvme-driver-2 run-nvme-driver
server: nvme-driver-3 run-nvme-driver
server: nvme-driver-4 run-nvme-driver
create nvme-drivers  nvme-driver , nvme-driver-2 , nvme-driver-3 , nvme-driver-4 ,       \ MAX-NVME of them
: nvme-server ( n -- server ) cells nvme-drivers + @ ;

: keep-nvme { n -- }
  ." The driver for NVMe disks stays in the kernel." cr
  n nvme-server take-disks
  n nvme-controller ['] start-nvme catch if drop then ;
: serve-nvme { n | server -- }
  n nvme-server to server  n nvme-controller nvme-device @ server server-pci !
  drives 0 ?do i n nvme-controller nvme-disk-of? if server i drive drive-server ! then loop
  server driver-fails? if n keep-nvme then ;
: serve-all-nvme ( -- ) nvme-controllers 0 ?do i serve-nvme loop ;
serve-all-nvme
