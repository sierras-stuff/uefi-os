\ The driver of SATA disks, once the system has started. It is a server with the controller as its PCI device, and runs the
\ words of kernel/system/sata.fs, which the kernel uses before that.
\
\ A message has five numbers: the command, its sector, how many sectors, the disk, and the address of a buffer that the
\ sender shares with this server. The data goes directly from the disk to that buffer. The kernel checks each command
\ (kernel/system/disks.fs). The answer is 0, or a code such as FAILED-CODE.

: disk-reply ( text length code -- text length status )
  drop begin-request
  0 number 1 number 2 number 3 number 4 number begin-command { sector n status }
  status if status no-text exit then
  4 number to drive-buffer
  0 number sector 2 number n run-sata  end-command
  if 0 else failed-code then no-text ;

: sata-disk? ( n -- flag ) drive drive-runner @ served-runner = ;
: run-sata-driver ( -- )
  own-device 0< if exit then
  stop-ports drop  start-access          \ The controller forgets the memory of the kernel.
  drives 0 ?do i sata-disk? if 1 device-pages i drive drive-memory !  i drive start-port then loop
  ['] disk-reply serve-messages ;
server: sata-driver run-sata-driver
  sata-device uses-pci

\ ---- Sending commands there, from the kernel and from the server for files

0 value served-buffer                    \ shared with the driver
: share-buffer { | new -- }
  buffer-bytes 4096 / sata-driver share-pages to new
  \ The server for files has its data there from the start. The kernel copies it, as other drivers need its own buffer.
  commands-by if drive-buffer new buffer-bytes move  new to drive-buffer then
  served-buffer if served-buffer unshare-memory then  new to served-buffer ;
: copy-data ( from to bytes -- ) >r 2dup = if 2drop r> drop else r> move then ;
: ask-sata { command sector count n -- status }
  command disk-write = if drive-buffer served-buffer count sector-bytes * copy-data then
  command sector count n served-buffer 5  here 0 0 sata-driver ask-with nip nip ;
: run-served { command sector count n | status -- ok? }
  served-buffer 0= if share-buffer then
  command sector count n ['] ask-sata catch if 2drop 2drop unshared-code then to status
  \ If the driver has ended, this starts it again. Doing the same twice does no harm.
  status unshared-code = if
    share-buffer  command sector count n ask-sata to status
  then
  status changed-code = if changed-code throw then
  status 0=  command disk-read = and if served-buffer drive-buffer count sector-bytes * copy-data then
  status 0= ;

\ In the server for files
: ask-disk { command sector count n -- ok? }
  0 n on-whole-disk nip sata-disk? if command sector count n run-served exit then
  command sector count n drive-buffer drive-command
  dup changed-code = if throw then 0= ;
: begin-disks ( -- )
  0 to served-buffer  ['] ask-disk to commands-by
  buffer-bytes 4096 / pages to drive-buffer
  ['] drive-read runs-itself  ['] drive-write runs-itself  ['] drive-flush runs-itself ;

\ ---- From here on, the kernel does not touch the controller. If the driver does not work on this computer, the kernel keeps it.

: change-runner { old new | n -- n } \ of all disks, and returns for how many
  drives 0 ?do i drive drive-runner @ old = if new i drive drive-runner !  1 +to n then loop n ;
: sata-works? ( -- flag )
  drives 0 ?do i sata-disk? if disk-read 0 1 i run-command 0= if false unloop exit then then loop true ;
: keep-sata ( -- )
  ." The driver for SATA disks stays in the kernel." cr
  sata-driver stop-server  sata-device take-back-device  stop-ports drop
  served-runner ['] run-sata change-runner drop
  drives 0 ?do i drive drive-runner @ ['] run-sata = if i drive start-port then loop ;
: serve-sata ( -- )
  sata-device 0< if exit then
  \ Memory for a process can be anywhere.
  sata-controller ahci-abilities l@ $80000000 and 0= if exit then
  ['] run-served to served-runner
  ['] run-sata served-runner change-runner 0= if exit then
  ['] sata-works? catch if false then 0= if keep-sata then ;
serve-sata
