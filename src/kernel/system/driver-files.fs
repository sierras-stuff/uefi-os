\ Drivers are programs in the folder drivers/, and none of them is a part of the kernel. Each has a file that says which
\ hardware it is for, such as drivers/sata/sata.driver. When the system starts, it reads all of these files and compares them
\ with the hardware of the computer. Each match gets a server, whose process loads the driver. So a driver for
\ hardware that the computer does not have only takes up room on the disk.
\
\   for:        the hardware: "pci class $010601", "pci device $1af4 $1041" with the numbers of the
\               manufacturer and the device, "acpi device AMDI0010" with the name of a device in the programs of the
\               firmware (acpi-programs.fs), or a name from KNOWN-HARDWARE
\   uses:       a library that the driver needs, and
\   load:       a file with the driver (common/system/program-files.fs)
\   start:      the word that the process runs then
\   does:       a job, from DRIVER-JOBS. Others find the driver by what it does.
\   ports:      the first port that it may use, and how many
\   registers:  the address of registers in memory that it may use, and how many bytes. Both are multiples of 4096
\   interrupt:  the number of an interrupt that it may wait for
\   may:        something else that it may do, from DRIVER-RIGHTS
\   starts:     "at once" if nobody asks the driver for anything. Others start when they are needed first.
\   order:      from 0 to 9, which decides the numbers of disks. Without this line, it is 0.
\   category:   the heading that DRIVERS shows the driver under, such as Disks
\   disk:       what a disk of this driver is called, such as "a SATA disk"
\
\ There can be several lines with FOR:, USES:, LOAD:, DOES:, PORTS:, REGISTERS:, INTERRUPT: and MAY:.

\ ---- The names that these files can use. Other files of the kernel add to the lists.

names: known-hardware                    \ that is not on the PCI bus. Each word says whether the computer has it: -- flag
names: driver-rights                     \ words that give the last server a right: --
names: driver-jobs                       \ words that get a server for this job: server --

\ ---- The files

structure
  cell: driver-text  cell: driver-length
  cell: driver-order
  32 bytes: driver-name                  \ such as "sata"
  64 bytes: driver-file                  \ and its file, "drivers/sata/sata.driver"
end-structure driver-bytes
16 driver-bytes table: nth-driver
0 value driver-count

: after-slash ( text length -- text length )
  begin 2dup [char] / scan dup while 1 /string 2swap 2drop repeat 2drop ;
: driver-file? ( name length -- flag ) dup 7 > if dup 7 - /string s" .driver" text= else 2drop false then ;
: driver-line ( driver key length -- value length )
  rot dup driver-text @ swap driver-length @ 2swap value-of-key ;
: driver-number ( value length -- n ) text>n 0= abort" a line for a driver needs a number" ;
: note-driver { name length | driver -- }
  driver-count ['] nth-driver need-entry to driver
  name length read-part driver driver-length ! driver driver-text !
  length 64 < 0= abort" the name of a file for a driver is too long"
  name length driver driver-file place-text  name length 7 - after-slash 31 min driver driver-name place-text
  driver s" order:" driver-line dup if driver-number else nip then  driver driver-order !
  1 +to driver-count ;
: read-drivers { | file -- }
  0 to driver-count  first-file to file
  begin file while
    file file-text file file-name-length @ 2dup driver-file? if
      \ The error has been printed.
      ['] note-driver catch if 2drop  file file-text file file-name-length @ type ."  cannot be used." cr then
    else 2drop then
    file file-link @ to file
  repeat ;

: driver-category ( driver -- text length ) s" category:" driver-line dup 0= if 2drop s" Others" then ;
: driver-disk ( driver -- text length ) s" disk:" driver-line ;    \ what a disk of it is called
