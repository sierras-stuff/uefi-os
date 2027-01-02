\ Waits for the disk that the system started from (common/files/volumes.fs). Some USB disks take several seconds to start, so they can be
\ missing when their driver has looked for disks. It adds them later.
10000 constant longest-start
: await-system ( -- )
  begin find-system 0<  usb-count 0<> and  uptime longest-start < and while
    250 ms
  repeat ;
await-system show-drives
