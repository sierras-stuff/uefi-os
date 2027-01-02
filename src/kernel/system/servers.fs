\ Servers: processes that work for others. A driver in user mode is one. This file has what the kernel
\ knows about them, starts them, and gives them the devices that they may use. How others talk to them is
\ in messages.fs.
\
\   server: file-server run-files
\     uses-disks
\
\ defines one. RUN-FILES runs in its process, and usually never ends. Only code of the kernel can say
\ what a server may use, and only before it starts. What nobody has named stays closed to it. Drivers get their
\ servers from drivers.fs, as their files say.

structure
  cell: server-main                      \ the word that it runs
  cell: server-driver                    \ for a driver from a file, what is known about that (driver-files.fs), and otherwise 0
  cell: server-process                   \ or 0
  cell: server-irq-count
  irq-count cells bytes: server-irqs
  cell: server-collector                 \ a word of the kernel that runs in its interrupts, or 0
  cell: server-input                     \ whether it can type keys and move the mouse
  cell: server-disks                     \ whether it can use the disks
  cell: server-worked                    \ when it has last used one
  cell: server-event                     \ a word that says whether there is something to do, or 0
  cell: server-wake                      \ when it goes on without an interrupt, or 0
  cell: server-watched                   \ whether the kernel starts it again if it fails
  cell: server-failures  cell: server-retry              \ how often it has, and when to start it
  cell: server-pci                       \ its PCI device, -1 if the computer has none, or 0
  cell: server-messages                  \ whether that device causes interrupts
  cell: server-screen                    \ whether it can write to the screen
  cell: server-change-count              \ memory that it waits for, see device-memory.fs
  memory-size bytes: server-changes
end-structure server-size
32 server-size table: nth-server
0 value server-count

\ The ports of all servers
structure
  cell: ports-of                         \ the server
  cell: ports-first
  cell: ports-length
end-structure ports-size
8 ports-size table: nth-ports
0 value ports-count
\ Registers in memory, of devices that are on no bus
structure
  cell: registers-of                     \ the server
  cell: registers-first                  \ an address
  cell: registers-pages
end-structure registers-size
4 registers-size table: nth-registers
0 value registers-count

\ The name returns the address of its part of the table, which is the same in every process. The kernel
\ checks it before using it.
: new-server { xt | server -- server }
  server-count ['] nth-server need-entry to server  server server-size erase
  xt server server-main !  1 +to server-count  server ;
: server: ( "name" "main" -- ) server-count ['] nth-server need-entry constant  ' new-server drop ;
: check-server { server -- server }
  server ['] nth-server entry-number 0 server-count within 0= abort" that is no server"  server ;

\ Besides messages and interrupts, a server can wait for a change in memory, by its device or by whoever shares the memory.
\ Each item has an address and the last value of the 32 bits there.
: changes? ( items bytes -- flag ) bounds ?do i @ l@ i cell+ l@ <> if true unloop exit then 16 +loop false ;
: server-changes? ( server -- flag ) dup server-changes memory-at @ swap server-change-count @ 16 * changes? ;

\ What the last one may use
: last-server ( -- server )
  server-count 0= abort" there is no server"  server-count 1- nth-server ;
: drop-last-server { | server -- }
  last-server to server
  begin ports-count if ports-count 1- nth-ports ports-of @ server = else false then while -1 +to ports-count repeat
  begin registers-count if registers-count 1- nth-registers registers-of @ server = else false then while -1 +to registers-count repeat
  -1 +to server-count ;
: uses-ports ( first count -- )
  ports-count ['] nth-ports need-entry { first count ports }
  last-server ports ports-of !  first ports ports-first !  count ports ports-length !  1 +to ports-count ;
: has-irq? { irq server -- flag }
  false server server-irq-count @ 0 ?do server server-irqs i cells + @ irq = or loop ;
: uses-interrupt ( irq -- )
  last-server { irq server }
  irq 0 irq-count within 0= abort" there is no such interrupt"
  irq server has-irq? if exit then
  irq server server-irqs server server-irq-count @ cells + !  1 server server-irq-count +! ;
\ This word runs in the kernel, during the interrupt. It must be short, like any that CONNECT-IRQ gets.
: collects ( xt -- ) last-server server-collector ! ;
: uses-input ( -- ) true last-server server-input ! ;
: uses-screen ( -- ) true last-server server-screen ! ;
: uses-disks ( -- ) true last-server server-disks ! ;
\ For a server that does not only wait for messages and interrupts: a word of the kernel, which returns a flag
: wakes-on ( xt -- ) last-server server-event ! ;
' uses-input  s" type and point" driver-rights add-name
' uses-screen s" use the screen" driver-rights add-name
\ The registers must not be in a page with anything else. A device that writes to memory on its own can
\ reach all of it, whatever its driver is allowed to do.
: uses-device ( address bytes -- )
  registers-count ['] nth-registers need-entry { address bytes registers }
  last-server registers registers-of !  address registers registers-first !  bytes 4095 + 4096 / registers registers-pages !
  1 +to registers-count ;

\ A PCI device, such as FIND-DEVICE returns. This gives the server its registers, and lets it have memory for the device.
: uses-pci ( device -- ) last-server server-pci ! ;
\ The device may also interrupt, which wakes a server that waits with WAIT-CHANGES.
: uses-messages ( -- )
  last-server { server }
  server server-pci @ 0> 0= abort" only a PCI device sends its interrupts as messages"
  server server-pci @ connect-device server server-messages ! ;
' uses-messages s" interrupt by message" driver-rights add-name

: alive? ( process | 0 -- flag ) dup if process-state @ state-free <> then ;
: give-devices { server process -- }
  ports-count 0 ?do
    i nth-ports ports-of @ server = if i nth-ports dup ports-first @ swap ports-length @ process allow-ports then
  loop
  registers-count 0 ?do
    i nth-registers registers-of @ server = if
      i nth-registers dup registers-first @ swap registers-pages @ process allow-device
    then
  loop
  server server-screen @ if process allow-screen then
  server server-pci @ dup 0> if process give-device else drop then
  server server-irq-count @ 0 ?do
    server server-collector @  server server-irqs i cells + @  keep-irq
  loop ;

\ It can then continue on any processor that a process was on which asks it (direct.fs).
: use-everywhere { process -- } processor-total 1 ?do i running? if process i processor-tables add-processor-tables then loop ;
\ A server that has ended, for example after an error, is started again when somebody needs it.
: start-server ( server -- )
  alone check-server dup server-process @ alive? if drop exit then
  dup server-process @ ?dup if end-process then
  process { server new }
  server new process-server !  new server server-process !  0 server server-wake !
  server new give-devices  new use-everywhere
  0 0 server server-main @ new start-in-process ;
: stop-server ( server -- )
  check-server  false over server-watched !
  server-process @ ?dup if end-process then ;
: server-ended ( process -- )
  alone
  process-server @ { server }
  server 0= if exit then
  take-lock  0 server server-process !  free-lock        \ Another processor may be about to take it over.
  server server-irq-count @ 0 ?do server server-irqs i cells + @ disconnect-irq loop ;
' server-ended when-process-ends

: caller-server ( -- server )
  caller process-server @ dup 0= abort" this process is not a server" ;

\ ---- Interrupts. These words only work in a server.

: interrupts ( -- n ) true abort" only a server can wait for interrupts" ;
: wait-interrupt ( -- n ) interrupts ;
: wait-interrupt-until ( time -- n ) drop interrupts ;
: interrupted-server ( -- server )
  caller-server dup server-irq-count @ 0= abort" this server has no interrupt" ;
: server-pending { server -- n }
  0 server server-irq-count @ 0 ?do server server-irqs i cells + @ irqs-pending + loop ;
\ Whether a server that is left out has to go on. One that waits only for a message takes its interrupts later.
: server-stirred? { process | server -- flag }
  process process-server @ to server
  server 0= if false exit then
  server server-changes? if true exit then
  process process-quiet @ -1 = if false else server server-pending 0<> then ;
' server-stirred? to changed-for
: until-interrupt ( -- ) whenever caller process-quiet !  not-yet ;
: take-all { server -- n } \ how many have come since the last time
  0 server server-irq-count @ 0 ?do server server-irqs i cells + @ take-irqs + loop ;
: allow-all { server -- }
  server server-irq-count @ 0 ?do server server-irqs i cells + @ allow-irq loop ;
: interrupts-for ( -- n ) interrupted-server dup allow-all take-all ;
: wait-interrupt-for ( -- n )
  interrupted-server dup server-pending if take-all else allow-all until-interrupt then ;
\ The same, but not longer than until this time, as UPTIME counts. Then N is 0.
: wake-due? ( server -- flag ) server-wake @ dup 0<> swap uptime > 0= and ;
: wait-interrupt-until-for { time | server -- n }
  interrupted-server to server
  time 1 max server server-wake !
  server server-pending  server wake-due? or if 0 server server-wake !  server take-all exit then
  server allow-all  server server-wake @ caller process-quiet !  not-yet ;
0 1 ' interrupts-for service-by interrupts
0 1 ' wait-interrupt-for service-by wait-interrupt
1 1 ' wait-interrupt-until-for service-by wait-interrupt-until

export server: uses-ports uses-interrupt collects uses-input uses-screen uses-disks uses-device uses-pci
export wakes-on start-server stop-server interrupts wait-interrupt wait-interrupt-until
