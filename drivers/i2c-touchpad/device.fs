\ HID over I2C, which Microsoft has defined: how an input device describes itself, takes commands and sends reports. Numbers have
\ 16 bits, and the device has registers with such numbers.

0 value pad                              \ the address of the device on the bus
0 value last-failure                     \ of the last transfer
: pad-transfer ( out length in length -- flag ) pad transfer dup to last-failure 0= ;

\ A description of the device is in one of its registers. Which one only a program of the firmware says, so this tries
\ those that are in use.
create likely-registers $20 , $01 , $00 , $02 , $30 ,
here likely-registers - 8 / constant likely-count
30 constant description-length
description-length buffer: description
: describes ( offset -- n ) description + small16 ;
: report-descriptor-length ( -- n ) 4 describes ;  : report-descriptor ( -- n ) 6 describes ;
: most-input ( -- n ) 10 describes ;  : command-register ( -- n ) 16 describes ;  : data-register ( -- n ) 18 describes ;
: maker ( -- n ) 20 describes ;  : model ( -- n ) 22 describes ;
4 buffer: register-number
: put16 ( n address -- ) 2dup c!  swap 8 rshift swap 1+ c! ;
: read-pad { register to-address length -- flag }
  register register-number put16  register-number 2 to-address length pad-transfer ;
: description? ( -- flag )
  0 describes description-length =  2 describes $100 = and  report-descriptor-length 0<> and  most-input 2 > and ;
: find-description ( -- flag )
  likely-count 0 do
    description description-length erase
    likely-registers i 8 * + @ description description-length read-pad if description? if true unloop exit then
    else last-failure 1 = if false unloop exit then then                 \ There is no device.
  loop false ;

\ ---- Commands

8 constant set-power  1 constant reset-pad  3 constant set-report
128 buffer: command  0 value command-length
: add-byte ( n -- ) command command-length + c!  1 +to command-length ;
: add16 ( n -- ) dup add-byte 8 rshift add-byte ;
: send-command ( -- flag ) command command-length 0 0 pad-transfer ;
: simple-command ( argument command -- flag ) 0 to command-length  command-register add16  swap add-byte add-byte  send-command ;
3 constant feature-kind
: send-feature { report text length -- flag } \ a report for the device, such as one with settings
  0 to command-length  command-register add16
  feature-kind 4 lshift report 15 min or add-byte  set-report add-byte  report 15 < 0= if report add-byte then
  data-register add16  length 2 + report if 1+ then add16  report if report add-byte then
  text length bounds ?do i c@ add-byte loop
  send-command ;

\ ---- Reports

0 value input-room  0 value input
: need-input ( -- ) most-input input-room > if most-input 4095 + 4096 / pages to input  most-input to input-room then ;
\ A report has its length in front, which includes these two bytes. A length of 0 says that a reset is done.
: get-input ( -- text length | 0 0 )
  0 0 input most-input pad-transfer 0= if 0 0 exit then
  input small16 dup 3 < over most-input > or if drop 0 0 else input 2 + swap 2 - then ;

\ The pin is low while there is something to read. So the driver needs the bus only then.
$fed81500 constant pin-registers
0 value pin                              \ or -1
' l@ value read-pin
: pin-says? ( -- flag ) pin-registers pin 4 * + read-pin execute $10000 and 0= ;
: pin-usable? ( n -- flag ) 1 256 within ;

0 value reset-patience  1000 to reset-patience
: await-pin { | start -- flag }
  uptime to start
  begin pin-says? if true exit then  uptime start - reset-patience > 0= while 5 ms repeat false ;
: read-away ( -- ) 20 0 do pin-says? 0= if leave then  get-input 2drop loop ;
\ After the reset, the pin has to become low, and high once the answer has been read. Otherwise it is the wrong one.
: check-pin ( -- )
  pin pin-usable? 0= if -1 to pin then
  pin 0< if 100 ms get-input 2drop exit then
  await-pin if read-away pin-says? else true then if -1 to pin  get-input 2drop then ;

4096 constant longest-descriptor
: get-descriptor { | text -- flag }
  report-descriptor-length longest-descriptor > if false exit then
  1 pages to text  report-descriptor text report-descriptor-length read-pad
  dup if text report-descriptor-length parse-reports then  text 1 free-pages ;
: use-finger-mode ( -- ) make-mode-report dup if send-feature drop else 2drop drop then ;
: start-pad ( -- flag ) \ after FIND-DESCRIPTION
  need-input
  0 set-power simple-command 0= if 0 set-power simple-command drop then  60 ms
  0 reset-pad simple-command 0= if false exit then
  check-pin  get-descriptor 0= if false exit then
  find-touchpad dup if use-finger-mode then ;

\ The reports that have come. Returns whether there were any.
: use-reports { | any? text length -- any? }
  false to any?
  20 0 do
    pin 0< 0= if pin-says? 0= if leave then then
    get-input to length to text  length 0= if leave then
    true to any?
    numbered-reports? if text c@ text 1+ length 1- else 0 text length then  uptime use-report
  loop any? ;
