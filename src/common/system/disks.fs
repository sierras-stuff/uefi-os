\ Commands for the drivers of disks (libraries/disk-driver/disk-driver.fs), from the kernel and from the server for files.
\
\ A message has five numbers: the command, its sector, how many sectors, the disk, and the address of a buffer that the
\ sender shares with the driver. The data goes directly from the disk to that buffer. The kernel checks each command
\ (kernel/system/disks.fs). The answer is 0, or a code such as FAILED-CODE.

32 8 table: nth-buffer                   \ what each driver shares with this process, or 0
: served-buffer ( server -- address ) ['] nth-server entry-number  ['] nth-buffer need-entry ;
: forget-buffers ( -- ) ['] nth-buffer room-of 0 do 0 i nth-buffer ! loop ;
: share-buffer { server | new old -- }
  buffer-bytes 4096 / server share-pages to new
  \ All data is in this buffer from now on. If there are several drivers, the data of all but one is copied.
  drive-buffer new buffer-bytes move  new to drive-buffer
  server served-buffer @ to old  new server served-buffer !
  old if old unshare-memory then ;
: copy-data ( from to bytes -- ) >r 2dup = if 2drop r> drop else r> move then ;
: ask-driver { command sector count n server | buffer -- status }
  server served-buffer @ to buffer
  command disk-write = if drive-buffer buffer count sector-bytes * copy-data then
  command sector count n buffer 5  here 0 0 server ask-with nip nip ;
: ask-disk { command sector count n | server status -- ok? }
  n server-of to server
  server served-buffer @ 0= if server share-buffer then
  command sector count n server ['] ask-driver catch if 2drop 2drop drop unshared-code then to status
  \ If the driver has ended, this starts it again. Doing the same twice does no harm.
  status unshared-code = if
    server share-buffer  command sector count n server ask-driver to status
  then
  status changed-code = if changed-code throw then
  status 0=  command disk-read = and if server served-buffer @ drive-buffer count sector-bytes * copy-data then
  status 0= ;
' ask-disk to commands-by

\ In the server for files, which uses these words itself
: begin-disks ( -- )
  forget-buffers  buffer-bytes 4096 / pages to drive-buffer
  ['] drive-read runs-itself  ['] drive-write runs-itself  ['] drive-flush runs-itself
  ['] drive-size runs-itself ;
