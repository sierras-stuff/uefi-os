\ Interrupts of PCI devices, which are messages: the device writes to an address of the interrupt controller. What to write is in
\ its settings, or for the newer variant in a table in its memory. Only the kernel can set this, as such a message can
\ have the number of any interrupt.
\
\ The interrupt itself has nothing to do. It ends the pause of the processor, so that SCHEDULE looks at once whether the
\ driver can go on. Without it, that happens at the next one of the timer.

13 constant message-irq                  \ All devices share this one.
5 constant message-kind  $11 constant message-table-kind
: find-ability { kind device | place -- place | 0 } \ in a list that starts at $34
  device 4 pci@ $100000 and 0= if 0 exit then
  device $34 pci@ 252 and to place
  48 0 do
    place 0= if 0 exit then
    device place pci@ 255 and kind = if place exit then
    device place pci@ 8 rshift 252 and to place
  loop 0 ;
: message-address ( -- n ) this-cpu 12 lshift $fee00000 or ;
: use-message { vector device place | control -- }
  device place pci@ to control
  message-address device place 4 + pci!
  control $800000 and if                 \ The address has 64 bits.
    0 device place 8 + pci!  vector device place 12 + pci!
  else vector device place 8 + pci! then
  control $700000 invert and $10000 or  device place pci! ;
: use-message-table { vector device place | entry -- }
  device place 4 + pci@ to entry
  device entry 7 and device-area entry -8 and +  16 map-device to entry
  device place pci@ $c0000000 or  device place pci!        \ on, but nothing is sent yet
  message-address entry l!  0 entry 4 + l!  vector entry 8 + l!  0 entry 12 + l!
  device place pci@ $40000000 invert and  device place pci! ;
: connect-message { vector device | place -- ok? }
  message-kind device find-ability to place
  place if vector device place use-message else
    message-table-kind device find-ability to place
    place 0= if false exit then  vector device place use-message-table
  then
  device 4 pci@ $ffff and $400 or  device 4 pci!  true ;   \ not over a wire as well

0 value message-vector                   \ 0 before the first device needs it
: need-vector ( -- vector )
  message-vector 0= if
    ['] ignore-irq message-irq cells irq-words + !  message-irq (connect-interrupt) to message-vector
  then message-vector ;
: connect-device ( device -- ok? ) need-vector swap connect-message ;
