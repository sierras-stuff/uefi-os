\ The disk that the system started from. The firmware knows which one that is, but has other names for disks. So it is the
\ first one with the kernel and the files of Forth.

create volume-path 64 allot
: on-volume { n name length -- path length } \ as in "1:settings.txt"
  s" 1:" volume-path place-text  name length volume-path append-text
  n [char] 1 + volume-path 1+ c!  volume-path count ;
: system-disk? { n -- flag }
  n s" efi/boot/bootx64.efi" on-volume file-exists?  n s" forth/load.fs" on-volume file-exists? and ;
: find-system ( -- n | -1 )
  find-volumes
  volume-count 0 ?do i ['] system-disk? catch if drop else if i unloop exit then then loop -1 ;
: system-volume ( -- n )
  find-system dup 0< abort" the disk that the system started from was not found" ;

\ Some USB disks take several seconds to start, so they can be missing when their driver has looked for disks. The server for
\ files has copies of both lists, and gets new ones when it starts.
10000 constant longest-start
: await-system ( -- )
  begin find-system 0<  usb-controllers 0<> and  uptime longest-start < and while
    250 ms  find-disks  file-server stop-server  forget-volumes
  repeat ;
await-system show-drives

export on-volume system-volume
