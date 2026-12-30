\ Interrupts of devices. CONNECT-IRQ makes a word run whenever a device needs something.
\
\ Such a word can interrupt any other, also in the middle of machine code. It has stacks of its own
\ (see run_interrupt_word in task.c), and interrupts are off until it is done. So it must be short,
\ and must not wait, change the dictionary, or cause errors. What it shares with other words has to
\ be right at any moment: usually only one side writes each cell, as with the two ends of a queue.

14 constant irq-count                    \ those of the first PCs, which the drivers here use
irq-count cells buffer: irq-words
0 value current-irq                      \ for a word that several interrupts run
: run-irq ( irq -- ) dup to current-irq  cells irq-words + @ execute ;
' run-irq kernel' interrupt_word !       \ C calls this one for all of them.

\ Where the interrupt controllers have the line of each device, to turn it off and on
0 value line-bits                        \ added to the route, see LINE-OFF
structure
  cell: line-address
  cell: line-register
  cell: line-route
end-structure line-size
irq-count line-size table: irq-line

\ I/O APICs collect the interrupts of devices and send them to the processor. An ACPI table lists
\ them, in entries of different types.

4 offset: list-length
44 constant list-header
structure
  c: entry-type
  c: entry-length
drop
1 constant io-apic-entry
4 offset: io-apic-address  8 offset: io-apic-first       \ the first input that it has
2 constant override-entry
3 offset: override-irq     4 offset: override-input      8 offset: override-flags
: entries ( -- end start ) \ for DO
  s" APIC" drop 0 acpi-table  dup 0= abort" there is no list of interrupt controllers"
  dup list-length l@ over +  swap list-header + ;
: +entry ( entry -- n ) entry-length c@ 2 max ;          \ for +LOOP. Never 0

\ Two addresses lead to all registers: the first chooses one, and the second is that one.
: io-apic@ ( register address -- n ) tuck l!  16 + l@ ;
: io-apic! ( n register address -- ) tuck l!  16 + l! ;
: input-count ( address -- n ) 1 swap io-apic@  16 rshift 255 and 1+ ;
: try-io-apic { entry input route irq | address -- flag } \ whether it is the one with this input
  input entry io-apic-first l@ - to input  input 0< if false exit then
  entry io-apic-address l@ 32 map-device to address
  input address input-count >= if false exit then
  this-cpu 24 lshift  17 input 2* +  address io-apic!    \ who gets it
  address irq irq-line line-address !  16 input 2* + irq irq-line line-register !
  route irq irq-line line-route !
  route line-bits or  16 input 2* +  address io-apic!  true ;

$2000 constant active-low  $8000 constant level-triggered
: override-route ( entry -- bits )
  override-flags w@
  dup 3 and 3 = if active-low else 0 then
  swap 2 rshift 3 and 3 = if level-triggered or then ;
: connect-irq { xt irq | input route -- }
  xt irq cells irq-words + !
  irq to input
  irq (connect-interrupt) to route       \ The lowest bits are the number for the processor.
  \ Most have the input of the same number. The table lists the exceptions.
  entries ?do
    i entry-type c@ override-entry =  i override-irq c@ irq = and if
      i override-input l@ to input  i override-route route or to route
    then
  i +entry +loop
  entries ?do
    i entry-type c@ io-apic-entry = if i input route irq try-io-apic if exit then then
  i +entry +loop
  true abort" no interrupt controller handles a device" ;

\ Does the same as an interrupt of the device, for what may have come before it could interrupt
code interrupts-off ( -- ) cli ret end-code first-only
code interrupts-on ( -- ) sti ret end-code first-only
run-directly
: irq-now ( irq -- ) undisturbed interrupts-off run-irq interrupts-on ;

\ Turning a line off keeps an interrupt from coming again. This can interrupt another word that uses
\ the controller, so it leaves the choice of the register as it was.
$10000 constant line-off
: set-line { bits irq | line address register -- }
  irq irq-line to line  line line-address @ to address  address 0= if exit then
  address l@ to register
  line line-route @ bits or  line line-register @  address io-apic!  register address l! ;
: line-level? ( irq -- flag ) irq-line line-route @ level-triggered and 0<> ;
: ignore-irq ( -- ) ;
: disconnect-irq ( irq -- ) dup line-off swap set-line  ['] ignore-irq swap cells irq-words + ! ;

\ ---- Interrupts for a process (kernel/system/servers.fs). It cannot run in the middle of something else, so
\ they are only counted until it looks. There can also be a word that fetches from the device at once, the
\ collector. A device whose line is level-triggered goes on asking until its driver has done something, so
\ the line stays off until the process waits for the next one.

structure
  cell: irq-arrived                      \ Only the interrupt writes this,
  cell: irq-taken                        \ and only the process this.
  cell: irq-is-off
  cell: irq-collector                    \ that word, or 0
end-structure irq-state-size
irq-count irq-state-size table: irq-state
: count-irq ( -- )
  current-irq irq-state irq-collector @ ?dup if execute then
  1 current-irq irq-state irq-arrived +!
  current-irq line-level? if
    true current-irq irq-state irq-is-off !  line-off current-irq set-line then ;
: irqs-pending ( irq -- n ) irq-state dup irq-arrived @ swap irq-taken @ - ;
: take-irqs ( irq -- n ) dup irqs-pending  dup rot irq-state irq-taken +! ;
: allow-irq ( irq -- ) \ the next one
  dup irq-state irq-is-off @ 0= if drop exit then
  false over irq-state irq-is-off !  0 over set-line
  dup irq-state irq-collector @ if irq-now else drop then ;
\ With a collector, the line stays off until the process first waits, because it may have to talk to the
\ device before that.
: keep-irq { collector irq -- }
  irq irq-state irq-state-size erase
  collector irq irq-state irq-collector !  collector 0<> irq irq-state irq-is-off !
  collector if line-off to line-bits then
  ['] count-irq irq ['] connect-irq catch  0 to line-bits  throw ;

export connect-irq disconnect-irq irq-now interrupts-off interrupts-on
export keep-irq irqs-pending take-irqs allow-irq irq-count
