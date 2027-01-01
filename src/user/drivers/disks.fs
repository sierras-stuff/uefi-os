\ What the drivers of SATA and NVMe disks have in common, once the system has started. Each controller then has a server of
\ its own, which runs the same words as the kernel did before that (kernel/system/sata.fs, nvme.fs).
\
\ A message has five numbers: the command, its sector, how many sectors, the disk, and the address of a buffer that the
\ sender shares with the driver. The data goes directly from the disk to that buffer. The kernel checks each command
\ (kernel/system/disks.fs). The answer is 0, or a code such as FAILED-CODE.

: disk-reply ( text length code -- text length status )
  drop begin-request
  0 number 1 number 2 number 3 number 4 number begin-command { sector n status }
  status if status no-text exit then
  4 number to drive-buffer
  0 number sector 2 number n  dup drive drive-runner @ execute  end-command
  if 0 else failed-code then no-text ;

\ ---- Sending commands there, from the kernel and from the server for files

create served-buffers max-servers cells allot            \ what each driver shares with this process, or 0
: served-buffer ( server -- address ) 0 nth-server - server-size / cells served-buffers + ;
: forget-buffers ( -- ) served-buffers max-servers cells erase ;
forget-buffers
false value moves-buffer                 \ whether DRIVE-BUFFER can be the one that is shared
: share-buffer { server | new old -- }
  buffer-bytes 4096 / server share-pages to new
  \ The server for files has its data there from the start. The kernel copies it, as other drivers need its own buffer. If
  \ there are several drivers, the data of all but one is copied.
  moves-buffer if drive-buffer new buffer-bytes move  new to drive-buffer then
  server served-buffer @ to old  new server served-buffer !
  old if old unshare-memory then ;
: copy-data ( from to bytes -- ) >r 2dup = if 2drop r> drop else r> move then ;
: ask-driver { command sector count n server | buffer -- status }
  server served-buffer @ to buffer
  command disk-write = if drive-buffer buffer count sector-bytes * copy-data then
  command sector count n buffer 5  here 0 0 server ask-with nip nip ;
: run-served { command sector count n server | status -- ok? }
  server served-buffer @ 0= if server share-buffer then
  command sector count n server ['] ask-driver catch if 2drop 2drop drop unshared-code then to status
  \ If the driver has ended, this starts it again. Doing the same twice does no harm.
  status unshared-code = if
    server share-buffer  command sector count n server ask-driver to status
  then
  status changed-code = if changed-code throw then
  status 0=  command disk-read = and if server served-buffer @ drive-buffer count sector-bytes * copy-data then
  status 0= ;

\ In the kernel. A part of a disk passes its commands on to the whole disk, which has the server.
: kernel-command { command sector count n -- ok? }
  command sector count n  n drive drive-server @ ?dup if run-served else n drive drive-runner @ execute then ;
' kernel-command to commands-by

\ In the server for files
: ask-disk { command sector count n | server -- ok? }
  n server-of to server
  server if command sector count n server run-served exit then
  command sector count n drive-buffer drive-command
  dup changed-code = if throw then 0= ;
: begin-disks ( -- )
  forget-buffers  true to moves-buffer  ['] ask-disk to commands-by
  buffer-bytes 4096 / pages to drive-buffer
  ['] drive-read runs-itself  ['] drive-write runs-itself  ['] drive-flush runs-itself ;

\ ---- Giving disks to a server. From then on, the kernel does not touch the controller, except to let it rest before the
\ power goes off. If the driver does not work on this computer, the kernel drives the disks again.

: serves? ( server n -- flag ) drive drive-server @ = ;
: server-works? { server -- flag }
  drives 0 ?do server i serves? if disk-read 0 1 i run-command 0= if false exit then then loop true ;
: take-disks { server -- } \ back to the kernel
  drives 0 ?do server i serves? if 0 i drive drive-server ! then loop
  server stop-server  server server-pci @ take-back-device ;
: driver-fails? ( server -- flag ) ['] server-works? catch if drop false then 0= ;
