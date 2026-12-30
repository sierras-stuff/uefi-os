\ Interrupts of devices. CONNECT-IRQ makes a word run whenever a device needs something.
\
\ Such a word can interrupt any other, also in the middle of machine code. It has stacks of its own
\ (see run_interrupt_word in task.c), and interrupts are off until it is done. So it must be short,
\ and must not wait, change the dictionary, or cause errors. What it shares with other words has to
\ be right at any moment: usually only one side writes each cell, as with the two ends of a queue.

default-words system-words internals
part driver-words

14 constant irq-count                    \ those of the first PCs, which the drivers here use
irq-count cells buffer: irq-words
: run-irq ( irq -- ) cells irq-words + @ execute ;
' run-irq kernel' interrupt_word !       \ C calls this one for all of them.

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
: try-io-apic { entry input route | address -- flag }    \ whether it is the one with this input
  input entry io-apic-first l@ - to input  input 0< if false exit then
  entry io-apic-address l@ 32 map-device to address
  input address input-count >= if false exit then
  this-cpu 24 lshift  17 input 2* +  address io-apic!    \ who gets it
  route  16 input 2* +  address io-apic!  true ;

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
    i entry-type c@ io-apic-entry = if i input route try-io-apic if exit then then
  i +entry +loop
  true abort" no interrupt controller handles a device" ;

run-directly
