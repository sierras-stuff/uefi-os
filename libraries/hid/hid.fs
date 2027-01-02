\ What an input device says about its reports. A HID device, such as a mouse or a touchpad, sends reports whose bits only
\ it knows. Its report descriptor is a small program that lists them: each part has a place, a size and a meaning, which is
\ the number of a page and that of a usage on this page. The standard of USB defines them, also for devices on other buses.
\
\ PARSE-REPORTS makes a table of these parts, the fields. FIELD-VALUE reads one from a report.

default-words
part hid-words

8 constant input-field  9 constant output-field  11 constant feature-field      \ also the numbers of the items
structure
  cell: field-kind                       \ one of these
  cell: field-report                     \ the number of the report, or 0 if the device has only one kind
  cell: field-page  cell: field-usage
  cell: field-start                      \ its first bit, after the number of the report
  cell: field-bits
  cell: field-least  cell: field-most    \ the limits of its value
  cell: field-relative                   \ whether it is a change since the last report
  cell: field-application                \ what the device is: page and usage in one number, as from USAGE-OF
  cell: field-group                      \ the number of the collection that it is in. Each finger has one.
end-structure field-size
64 field-size table: nth-field
0 value field-count
: usage-of ( page usage -- n ) swap 16 lshift or ;

\ How many bits each kind of report has so far
structure
  cell: size-kind  cell: size-report  cell: size-bits
end-structure size-size
16 size-size table: report-size-entry
0 value size-count
: report-bits { kind report | entry -- address }
  size-count 0 ?do
    i report-size-entry to entry
    entry size-kind @ kind = entry size-report @ report = and if entry size-bits unloop exit then
  loop
  size-count ['] report-size-entry need-entry to entry
  kind entry size-kind !  report entry size-report !  0 entry size-bits !  1 +to size-count  entry size-bits ;

\ ---- The items of the descriptor. Global ones hold until they change, and local ones for the next field or collection.

0 value item-page  0 value item-least  0 value item-most  0 value item-most-unsigned
0 value item-bits  0 value item-number  0 value item-report
0 value item-application  0 value item-group  0 value group-count
\ Usages come one by one or as ranges. Each entry is a range.
16 16 table: usage-range
0 value range-count
: add-usage ( first last -- ) range-count ['] usage-range need-entry { first last range } first range !  last range cell+ !  1 +to range-count ;
: nth-usage { n | range size -- usage } \ The last one counts for all that follow.
  range-count 0= if 0 exit then
  range-count 0 do
    i usage-range to range  range cell+ @ range @ - 1+ 1 max to size
    n size < if range @ n + unloop exit then  size negate +to n
  loop range cell+ @ ;
: full-usage ( n -- usage ) dup 16 rshift if exit then  item-page swap usage-of ;

\ Collections can be inside of others. At the end of each, what was before it counts again.
8 16 table: outer-collection
0 value collection-depth
: begin-collection { kind | outer -- }
  collection-depth ['] outer-collection need-entry to outer
  item-application outer !  item-group outer cell+ !  1 +to collection-depth
  1 +to group-count  group-count to item-group
  kind 1 = if 0 nth-usage full-usage to item-application then ;
: end-collection ( -- )
  collection-depth 0= if exit then
  -1 +to collection-depth  collection-depth outer-collection dup @ to item-application  cell+ @ to item-group ;

\ PUSH and POP keep the global items.
8 64 table: kept-items
0 value kept-count
: push-items ( -- )
  kept-count ['] kept-items need-entry { kept }  1 +to kept-count
  item-page kept !  item-least kept 8 + !  item-most kept 16 + !  item-most-unsigned kept 24 + !
  item-bits kept 32 + !  item-number kept 40 + !  item-report kept 48 + ! ;
: pop-items ( -- )
  kept-count 0= if exit then  -1 +to kept-count  kept-count kept-items { kept }
  kept @ to item-page  kept 8 + @ to item-least  kept 16 + @ to item-most  kept 24 + @ to item-most-unsigned
  kept 32 + @ to item-bits  kept 40 + @ to item-number  kept 48 + @ to item-report ;

65536 constant max-report-bits           \ 8 KiB. A descriptor comes from the device, so it can contain anything.
1 constant constant-part  2 constant one-each  4 constant relative-part          \ bits of the flags
: add-field { kind flags place n | usage field -- }
  n nth-usage full-usage to usage
  field-count ['] nth-field need-entry to field
  kind field field-kind !  item-report field field-report !
  usage 16 rshift field field-page !  usage $ffff and field field-usage !
  place field field-start !  item-bits field field-bits !  item-least field field-least !
  item-least 0< if item-most else item-most-unsigned then field field-most !
  flags relative-part and 0<> field field-relative !
  item-application field field-application !  item-group field field-group !  1 +to field-count ;
\ Parts that are always the same only fill up bytes. Lists, in which each part is the number of a pressed key, are left out.
: add-fields { kind flags | place total -- }
  item-bits max-report-bits >  item-number max-report-bits > or abort" the descriptor of an input device is wrong"
  kind item-report report-bits to total
  total @ to place
  place item-bits item-number * + dup max-report-bits > abort" the descriptor of an input device is wrong"  total !
  flags constant-part and  flags one-each and 0= or  item-bits 0= or  item-bits 32 > or if exit then
  item-number 0 ?do kind flags place i add-field  item-bits +to place loop ;

\ An item has its size in the two lowest bits of its first byte, then its type, and its number in the highest four.
: item-unsigned { address size | n -- n } 0 to n  size 0 ?do address i + c@ i 8 * lshift n or to n loop n ;
: with-sign { n bits -- n } bits 64 < if n  n 1 bits 1- lshift and if 1 bits lshift - then else n then ;
: main-item { tag value -- }
  tag case
    input-field of tag value add-fields endof
    output-field of tag value add-fields endof
    feature-field of tag value add-fields endof
    10 of value begin-collection endof
    12 of end-collection endof
  endcase  0 to range-count ;
: global-item { tag value size | short -- }
  size if value size 8 * with-sign else 0 then to short
  tag case
    0 of value to item-page endof
    1 of short to item-least endof
    2 of short to item-most  value to item-most-unsigned endof
    7 of value to item-bits endof
    8 of value to item-report endof
    9 of value to item-number endof
    10 of push-items endof
    11 of pop-items endof
  endcase ;
0 value range-start
: local-item { tag value -- }
  tag case
    0 of value value add-usage endof
    1 of value to range-start endof
    2 of range-start value add-usage endof
  endcase ;
: begin-parsing ( -- )
  0 to field-count  0 to size-count  0 to range-count  0 to kept-count  0 to collection-depth  0 to group-count
  0 to item-page  0 to item-least  0 to item-most  0 to item-most-unsigned  0 to item-bits  0 to item-number
  0 to item-report  0 to item-application  0 to item-group ;
: parse-reports { text length | at first size value tag -- }
  begin-parsing  0 to at
  begin at length < while
    text at + c@ to first  1 +to at
    first $fe = if                       \ a long item, which no standard uses
      at length < if text at + c@ 2 + +to at then
    else
      first 3 and dup 3 = if drop 4 then to size
      at size + length > if exit then
      size if text at + size item-unsigned else 0 then to value  size +to at
      first 4 rshift to tag
      first 2 rshift 3 and case
        0 of tag value main-item endof
        1 of tag value size global-item endof
        2 of tag value local-item endof
      endcase
    then
  repeat ;

\ ---- Using the fields

\ The report starts after its number. A part that is missing counts as 0.
: field-value { field report length | start bits n -- value }
  field field-start @ to start  field field-bits @ to bits  0 to n
  start bits + length 8 * > if 0 exit then
  start bits + 1- 8 / 1+  start 8 / ?do report i + c@  i start 8 / - 8 * lshift  n or to n loop
  n start 7 and rshift  1 bits lshift 1- and
  field field-least @ 0< if bits with-sign then ;
\ The first field after number N, or from 0 on, with this meaning in such an application
: next-field { n kind page usage application | field -- n | -1 }
  begin n field-count < while
    n nth-field to field
    field field-kind @ kind =  field field-page @ page = and  field field-usage @ usage = and
    field field-application @ application = and if n exit then
    1 +to n
  repeat -1 ;
: find-field ( kind page usage application -- field | 0 ) 0 { kind page usage application from }
  from kind page usage application next-field dup 0< if drop 0 else nth-field then ;
: bytes-of-report ( kind report -- n ) report-bits @ 7 + 8 / ;
: numbered-reports? ( -- flag ) field-count 0 ?do i nth-field field-report @ if true unloop exit then loop false ;

export input-field output-field feature-field parse-reports field-count nth-field field-value next-field find-field
export field-kind field-report field-page field-usage field-start field-bits field-least field-most field-relative
export field-application field-group usage-of bytes-of-report numbered-reports?
