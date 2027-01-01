\ The disk that the system started from. The firmware knows which one that is, but has other names for disks. So it is the
\ first one with the kernel and the files of Forth.

create volume-path 64 allot
: on-volume { n name length -- path length } \ as in "1:settings.txt"
  s" 1:" volume-path place-text  name length volume-path append-text
  n [char] 1 + volume-path 1+ c!  volume-path count ;
: system-disk? { n -- flag }
  n s" efi/boot/bootx64.efi" on-volume file-exists?  n s" forth/load.fs" on-volume file-exists? and ;
: system-volume ( -- n )
  find-volumes
  volume-count 0 ?do i ['] system-disk? catch if drop else if i unloop exit then then loop
  true abort" the disk that the system started from was not found" ;

export on-volume system-volume
