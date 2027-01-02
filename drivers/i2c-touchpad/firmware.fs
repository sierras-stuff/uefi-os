\ Where the touchpad is, from the programs of the firmware (kernel/system/acpi-programs.fs). A device there is a block with
\ a name. It contains the names of what it is compatible with, and a list of what it uses. For a touchpad, that is its bus with
\ its address, and the pin that says when it has something to report. This finds these parts without running the program. If
\ the program changes them first, they can be wrong, so the driver tries more than one.

: name-char? ( char -- flag )
  dup [char] A [char] Z 1+ within  over [char] 0 [char] 9 1+ within or  swap [char] _ = or ;
: name-at? ( address -- flag ) true 4 0 do over i + c@ name-char? and loop nip ;
\ The length of a block has one to four bytes. The two highest bits of the first one say how many follow.
: block-length { address | more n -- address n } \ and moves past it. N counts from the first byte.
  address c@ 6 rshift to more
  more if address c@ 15 and to n  more 0 do address 1+ i + c@ i 8 * 4 + lshift n or to n loop
  else address c@ 63 and to n then
  address more + 1+ n ;
\ The name can have a path before it. Its last part has four characters.
: last-name { address | -- name | 0 }
  begin address c@ dup [char] \ = swap [char] ^ = or while 1 +to address repeat
  address c@ $2e = if address 5 + else address c@ $2f = if address 1+ c@ 1- 4 * address 2 + + else address then then
  dup name-at? 0= if drop 0 then ;
\ The innermost device around a place
: device-around { text length place | name end at size -- start end name | 0 0 0 }
  0 to name  0 to end  0
  place text ?do
    i c@ $5b = i 1+ c@ $82 = and if
      i 2 + block-length to size to at
      i 2 + size + text length + > 0= if
        i 2 + size + place > if at last-name ?dup if to name  drop at  i 2 + size + to end then then
      then
    then
  loop end name ;

\ ---- The controllers of the buses

structure
  cell: bus-name                         \ four characters, as 32 bits
  cell: bus-place                        \ the address of its registers
end-structure bus-size
4 bus-size table: nth-bus
0 value bus-count
$fedc2000 constant first-controller  4 constant most-controllers   \ They follow each other, 4096 bytes apart.
: controller-place? ( address -- flag ) first-controller - dup 4095 and 0= swap 4096 / 0 most-controllers within and ;
: note-bus { start end name | bus -- } \ The list of what a device uses has an entry for its registers.
  end 12 - start ?do
    i l@ $00ffffff and $00000986 = if
      i 4 + l@ controller-place? if
        bus-count ['] nth-bus need-entry to bus  1 +to bus-count
        name l@ bus bus-name !  i 4 + l@ bus bus-place !  unloop exit
      then
    then
  loop ;

\ ---- The touchpads, which can be several, as touchscreens look the same here

structure
  cell: pad-bus                          \ its name, or 0
  cell: pad-address                      \ on the bus, or 0
  cell: pad-pin                          \ or -1
end-structure pad-size
4 pad-size table: nth-pad
0 value pad-count
: small16 ( address -- n ) dup c@ swap 1+ c@ 8 lshift or ;
\ An entry of this kind has a bus that is not in the processor. The name of its controller is at its end.
: entry-end ( entry -- address ) dup 1+ small16 + 3 + ;
: entry-name { entry from | end -- name | 0 } \ the last four characters
  entry entry-end to end  entry from + to from
  begin from end < while from c@ 0= if from 4 - name-at? if from 4 - l@ else 0 then exit then  1 +to from repeat 0 ;
: note-bus-entry { entry pad -- }
  entry 16 + small16 127 and pad pad-address !  entry 12 entry 10 + small16 + entry-name pad pad-bus ! ;
: note-pin-entry { entry pad -- } entry entry 14 + small16 + small16 pad pad-pin ! ;
: note-pad { start end name | pad -- }
  pad-count ['] nth-pad need-entry to pad  1 +to pad-count
  0 pad pad-bus !  0 pad pad-address !  -1 pad pad-pin !
  end 24 - start ?do
    i c@ $8e = i 5 + c@ 1 = and if i entry-end end > 0= pad pad-address @ 0= and if i pad note-bus-entry then then
    i c@ $8c = i 4 + c@ 0= and if i entry-end end > 0= pad pad-pin @ 0< and if i pad note-pin-entry then then
  loop ;

: each-device { text length name size xt | at found -- } \ xt: start end name --
  text to at
  begin at  text length + at -  name size find-device-name dup to found while
    text length found device-around dup if xt execute else 2drop drop then
    found 1+ to at
  repeat ;
: search-program { text length -- }
  text length s" AMDI0010" ['] note-bus each-device
  text length s" PNP0C50" ['] note-pad each-device
  text length s" ACPI0C50" ['] note-pad each-device ;
: search-firmware { | n -- }
  0 to bus-count  0 to pad-count
  begin n acpi-program dup while search-program 1 +to n repeat 2drop ;

\ The registers of the controller with this name, or 0. Without a list, the last letter says which it is.
: bus-named { name -- address | 0 }
  bus-count 0 ?do i nth-bus bus-name @ name = if i nth-bus bus-place @ unloop exit then loop
  name 24 rshift [char] A - dup 0 most-controllers within if 4096 * first-controller + else drop 0 then ;
