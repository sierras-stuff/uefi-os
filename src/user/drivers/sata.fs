\ The server for SATA disks (disks.fs). It has the controller as its PCI device.

: sata-disk? ( n -- flag ) drive drive-runner @ ['] run-sata = ;
: run-sata-driver ( -- )
  own-device 0< if exit then
  stop-ports drop  start-access          \ The controller forgets the memory of the kernel.
  drives 0 ?do i sata-disk? if 1 device-pages i drive drive-memory !  i drive start-port then loop
  ['] disk-reply serve-messages ;
server: sata-driver run-sata-driver
  sata-device uses-pci

: keep-sata ( -- )
  ." The driver for SATA disks stays in the kernel." cr
  sata-driver take-disks  stop-ports drop
  drives 0 ?do i sata-disk? if i drive start-port then loop ;
: serve-sata ( -- )
  sata-device 0< if exit then
  \ Memory for a process can be anywhere.
  sata-controller ahci-abilities l@ $80000000 and 0= if exit then
  drives 0 ?do i sata-disk? if sata-driver i drive drive-server ! then loop
  sata-driver driver-fails? if keep-sata then ;
serve-sata
