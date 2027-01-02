\ Starting the drivers whose hardware the computer has. driver-files.fs has what their files can say.

\ ---- The hardware that is not on the PCI bus, and two of the jobs

: keyboard-controller? ( -- flag ) $64 port-c@ $ff <> ;  \ Otherwise nothing answers at this port.
' screen               s" screen"              known-hardware add-name
' serial?              s" serial port"         known-hardware add-name
' true                 s" clock"               known-hardware add-name   \ in every computer
' keyboard-controller? s" keyboard controller" known-hardware add-name

\ If there are two drivers for the same job, the first one gets it. Without a driver, these are 0.
0 value clock-driver  0 value card-driver  0 value graphics-driver
: take-clock ( server -- ) clock-driver if drop else to clock-driver then ;
: take-network ( server -- ) card-driver if drop else to card-driver then ;
' take-clock   s" clock"   driver-jobs add-name
' take-network s" network" driver-jobs add-name

\ ---- In the process of a driver

\ A process can read the files of the system, to load its program. It gets a copy, which stays until it ends. Applications do
\ this, too.
: read-part-for ( name length -- text length ) borrow read-part lend ;
2 2 ' read-part-for service-by read-part
: system-file-for? ( name length -- flag ) borrow system-file? ;
2 1 ' system-file-for? service-by system-file?

: own-server ( -- server ) caller-server ;
0 1 ' caller-server service-by own-server
: run-driver ( -- )
  true to from-system
  own-server server-driver @ driver-file count read-part  ['] words-for-drivers load-described
  s" start:" run-key ;

\ ---- A server for each match

0 value new-driver                       \ the driver that gets a server now
: give-ports ( value length -- ) next-name driver-number -rot  next-name driver-number nip nip  uses-ports ;
: give-interrupt ( value length -- ) driver-number uses-interrupt ;
: named { name length list -- xt }
  name length list find-name 0= if name length s" is unknown in the file of a driver" error-about then ;
: give-registers ( value length -- ) next-name driver-number -rot  next-name driver-number nip nip  uses-device ;
: give-right ( value length -- ) driver-rights named execute ;
: each-line ( key length xt -- ) >r new-driver driver-text @ new-driver driver-length @ 2swap r> each-value ;
: check-job ( value length -- ) driver-jobs named drop ;
: give-job ( value length -- ) driver-jobs named last-server swap execute ;
\ An error here leaves no server behind. Giving it a job comes later, as others may then know it.
: prepare-server ( device -- )
  new-driver last-server server-driver !  dup last-server server-pci !
  ?dup if take-from-firmware then
  s" does:" ['] check-job each-line
  s" ports:" ['] give-ports each-line  s" interrupt:" ['] give-interrupt each-line
  s" registers:" ['] give-registers each-line
  s" may:" ['] give-right each-line ;
: add-driver { device -- } \ DEVICE is 0 if the hardware is no PCI device
  ['] run-driver new-server drop
  device ['] prepare-server catch ?dup if nip  drop-last-server throw then
  s" does:" ['] give-job each-line
  new-driver s" starts:" driver-line s" at once" text= if last-server watch-server then ;

: has-driver? { device -- flag }
  server-count 0 ?do i nth-server server-pci @ device = if true unloop exit then loop false ;
: add-for-pci { number xt | device -- } \ xt: device -- number
  -1 to device
  begin device next-device to device  device 0< 0= while
    device xt execute number = if device has-driver? 0= if device add-driver then then
  repeat ;
: device-name ( device -- n ) 0 pci@ ;
: match-pci { text length -- } \ what follows "pci"
  text length next-name  s" class" text= if next-name driver-number ['] device-class add-for-pci  2drop exit then
  2drop  text length next-name  s" device" text= 0= abort" a driver needs the class or the numbers of a PCI device"
  next-name driver-number -rot next-name driver-number nip nip  16 lshift or ['] device-name add-for-pci ;
: match-acpi ( text length -- ) \ what follows "acpi"
  next-name s" device" text= 0= abort" a driver needs the name of an ACPI device"
  next-name acpi-device? if 0 add-driver then  2drop ;
: match-hardware { text length -- } \ for a line with FOR:
  text length next-name s" pci" text= if match-pci exit then  2drop
  text length next-name s" acpi" text= if match-acpi exit then  2drop
  text length known-hardware named execute if 0 add-driver then ;
: match-driver ( driver -- ) to new-driver  s" for:" ['] match-hardware each-line ;
: .not-used ( driver -- ) ." The driver " driver-name count type ."  is not used." cr ;
\ A file with a mistake must not keep the others from starting. The error has been printed.
: start-drivers ( -- )
  alone read-drivers
  10 0 do  driver-count 0 ?do
    i nth-driver driver-order @ j = if
      i nth-driver ['] match-driver catch if drop i nth-driver .not-used then
    then
  loop loop ;

\ ---- For the prompt

: of-driver? { server name length -- flag }
  server server-driver @ dup if driver-name count name length text= then ;
: find-driver { name length -- server }
  server-count 0 ?do i nth-server name length of-driver? if i nth-server unloop exit then loop
  name length s" is not a driver in use" error-about ;
: driver ( "name" -- server ) \ the first one, if there are several devices
  parse-name find-driver ;
: .driver-line { server -- }
  2 spaces  server server-driver @ driver-name count tuck type 14 swap - 1 max spaces
  server server-pci @ ?dup if .device else ."        " then
  server server-process @ alive? if ."  runs" else ."  does not run" then cr ;
: in-category? { n text length -- flag } \ whether the driver of the nth server is in this category
  n nth-server server-driver @ dup if driver-category text length text= then ;
: first-in-category? { n text length -- flag } n 0 ?do i text length in-category? if false exit then loop true ;
: .category { text length -- }
  text length type cr  server-count 0 ?do i text length in-category? if i nth-server .driver-line then loop ;
: drivers ( -- )
  cr server-count 0 ?do
    i nth-server server-driver @ ?dup if
      driver-category  2dup i -rot first-in-category? if .category else 2drop then
    then
  loop ;

export clock-driver card-driver graphics-driver find-driver
forth-list move-words driver drivers
