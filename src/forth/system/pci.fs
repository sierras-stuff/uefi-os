\ PCI devices. The number of a device consists of 8 bits for the bus, 5 for the slot and 3 for
\ the function, as a card can be several devices. Its settings are read and written through
\ two ports: the first one says which.

: pci-select ( device offset -- ) swap 8 lshift or $80000000 or $cf8 port-l! ;
: pci@ ( device offset -- n ) alone pci-select $cfc port-l@ ;
: pci! ( n device offset -- ) alone pci-select $cfc port-l! ;

: device-class ( device -- n ) 8 pci@ 8 rshift ;         \ $ccssii: class, subclass, interface
: present? ( device -- flag ) 0 pci@ $ffffffff <> ;
: first-function? ( device -- flag ) 7 and 0= ;
\ Most devices have only function 0, and may answer for all eight.
: only-function? ( device -- flag )
  dup first-function? if 12 pci@ $800000 and 0= else drop false then ;

\ Goes to the next device that exists. -1 stands for the start and the end.
: next-device ( device -- device )
  dup 0< 0= if dup only-function? if 7 + then then
  begin 1+ dup $10000 < while
    dup present? if exit then
    dup first-function? if 7 + then      \ without it, the slot is empty
  repeat drop -1 ;
: find-device ( class -- device | -1 )
  -1 begin next-device dup 0< 0= while
    2dup device-class = if nip exit then
  repeat nip ;

\ The address of one of its six areas of registers, or 0 if that consists of ports
: device-area ( device n -- address | 0 )
  4 * 16 + 2dup pci@                     \ device offset low-half
  dup 1 and if 2drop drop 0 exit then
  dup 4 and if -rot 4 + pci@ 32 lshift swap else nip nip 0 swap then
  -16 and or ;
\ The upper half of this setting has the status, which does not change if zeros are written.
: enable-device ( device -- ) \ lets it answer and access memory
  dup 4 pci@ $ffff and 6 or  swap 4 pci! ;
