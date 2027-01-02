\ The page viewer: makes lines of text out of HTML.
\
\ Everything is written to WEB-TEXT, one character after the other. A line is a part of that, so
\ breaking one only means to write down where it ends. For each character, there is a number
\ that says which link it belongs to, and how it looks. Tables are in tables.fs.

memory: text-memory  0 value web-text
memory: marks-memory  0 value web-marks
0 value text-room                        \ how many characters fit
$80000000 constant mark-heading
$40000000 constant mark-code
$20000000 constant mark-strong
$10000000 constant mark-quiet            \ less important than the rest
$08000000 constant mark-example          \ belongs to a link that is not shown as one
$07ffffff constant mark-link
: more-text ( -- ) \ for twice as many characters
  text-room 2* 65536 max  dup text-memory need-memory to web-text
  dup 4 * marks-memory need-memory to web-marks  to text-room ;
: page-memory ( -- ) 0 to text-room more-text ;    \ in the process, which does not have the pages of the kernel

0 value line-count
0 value link-count
0 value columns
create web-title 64 allot

structure                                \ For a text, LINE-START is its place in WEB-TEXT. For a part of an image:
  l: line-start                          \   the number of the place, with IN-IMAGE added
  w: line-length                         \   which part, from 0
  w: line-indent
  cell: line-source                      \ what of the page it comes from, which stays the same if other lines are made
  cell: line-look
end-structure line-size
1 constant look-panel                    \ a background as wide as the page
2 constant look-rule                     \ a thin line below it
4 constant look-goes-on                  \ The next line belongs to it, as there was no more room.
1024 line-size table: web-line
$80000000 constant in-image
: image-line? ( line -- flag ) line-start l@ in-image and 0<> ;
: image-of ( line -- place ) line-start l@ in-image - image-place ;
0 enum: to-page to-fold to-typed to-lines \ another page, a part that is shown or hidden, and two kinds of examples (examples.fs)
structure
  cell: link-text                        \ the address or the example in the page, or the number of the part
  cell: link-length
  cell: link-kind
end-structure link-size
64 link-size table: web-link             \ The first is not used, as 0 means none.
: link-address ( n -- text length ) web-link dup link-text @ swap link-length @ ;

0 value source  0 value source-end       \ what is left of the page
0 value out                              \ how many characters there are
0 value line-begin                       \ where the current line starts
0 value first-line                       \ where the page or a cell of a table begins
0 value indent
0 value hang                             \ how much further to the right the next line of a list entry begins
0 value look
0 value mark                             \ for the next characters
false value gap                          \ a blank comes before the next one
0 value gap-mark                         \ a blank before a link is not part of it
false value as-written                   \ blanks and line ends count
false value in-title

\ ---- Lines

: end-line-at { end next | line -- }
  line-count ['] web-line need-entry to line
  line-begin line line-start l!  end line-begin - line line-length w!  indent line line-indent w!
  source line line-source !  look line line-look !
  1 +to line-count  next to line-begin  hang +to indent  0 to hang ;
false value in-nav                       \ The entries of a menu stay in one piece, with three blanks between them.
: break-here? ( n -- flag ) web-text + dup c@ bl =  swap 1- c@ bl =  in-nav 0= or and ;
: wrap-at ( end next -- ) end-line-at  line-count 1- web-line line-look dup @ look-goes-on or swap ! ;
: wrap ( -- ) \ at the last blank, if there is one
  out 1- begin dup line-begin > while
    dup break-here? if dup 1+ wrap-at exit then 1-
  repeat drop  out 1- dup wrap-at ;
: put ( char -- )
  out text-room >= if more-text then
  out web-text + c!  mark out 4 * web-marks + l!  1 +to out
  in-title 0=  out line-begin - columns indent - > and if wrap then ;

: break-line ( -- ) out dup end-line-at  false to gap ;
\ The text of a list entry can be a paragraph. It still belongs after the star or the number.
-1 value star-end
: only-star? ( -- flag ) out star-end =  out line-begin > and ;
: new-line ( -- ) \ if there is something in this one
  only-star? if true to gap exit then
  false to gap  out line-begin > if break-line then ;
: new-paragraph ( -- ) \ with an empty line before it, but not two
  new-line  only-star? 0= line-count first-line > and if
    line-count 1- web-line dup image-line? swap line-length w@ 0<> or if break-line then then ;

\ ---- Characters. The font only has those of ASCII, so others become something similar.

: solid ( char -- )
  gap if
    false to gap  mark gap-mark to mark  out line-begin > if bl put then  to mark
  then put ;
: solid-text ( text length -- ) bounds ?do i c@ solid loop ;
: no-line-word ( -- ) ;
' no-line-word value line-word           \ runs at the beginning of each line of a text that is shown as written
: put-blank ( char -- )
  as-written 0= if drop  gap 0= if mark to gap-mark then  true to gap exit then
  dup 10 = if drop break-line line-word execute else 13 <> if bl put then then ;

: plain-letters ( -- text ) \ for the codes from 192 on
  s" AAAAAAACEEEEIIIIDNOOOOOxOUUUUYPsaaaaaaaceeeeiiiidnooooo/ouuuuypy" drop ;
\ Characters from one code to another, and the text that stands for them
structure
  cell: similar-first
  cell: similar-last
  8 bytes: similar-text
end-structure similar-size
: shown-as: ( first last "text" -- ) here similar-size allot
  { first last entry }
  first entry similar-first !  last entry similar-last !  parse-name entry similar-text place-text ;
create similar
$2010 $2015 shown-as: -      $2212 $2212 shown-as: -
$2018 $201b shown-as: '
$201c $201f shown-as: "      171 171 shown-as: "      187 187 shown-as: "
$2022 $2022 shown-as: *      183 183 shown-as: *
$2026 $2026 shown-as: ...    169 169 shown-as: (c)
$2190 $2190 shown-as: <-     $2192 $2192 shown-as: ->
$2264 $2264 shown-as: <=     $2265 $2265 shown-as: >=     $2260 $2260 shown-as: <>
$20ac $20ac shown-as: EUR
here constant similar-end
: similar-to ( code -- text length )
  { n }
  similar-end similar do
    n i similar-first @ i similar-last @ 1+ within if i similar-text count exit then
  similar-size +loop s" ?" ;

: put-code ( code -- )
  dup 128 < if dup printable? over bl <> and if solid else put-blank then exit then
  dup 192 256 within if 192 - plain-letters + c@ solid exit then
  case
    160 of bl put-blank endof
    173 of endof                         \ only says where a word can be broken
    $200b of endof  $feff of endof       \ these have no width
    dup similar-to solid-text
  endcase ;

\ A character can have several bytes: the first says how many follow. If these are not there,
\ the page uses the older way of one byte for each.
: more-bytes ( char -- n )
  dup $f0 >= if drop 3 else dup $e0 >= if drop 2 else $c0 >= if 1 else 0 then then then ;
: followed? ( n -- flag )
  source over + source-end > if drop false exit then
  true swap 0 ?do source i + c@ $c0 and $80 = and loop ;
: next-code ( -- code )
  source c@  1 +to source
  dup 128 < if exit then
  dup more-bytes  dup 0= over followed? 0= or if drop exit then       \ char n
  $3f over rshift rot and swap                           \ code n
  0 ?do 6 lshift source c@ $3f and or  1 +to source loop ;

\ Names for characters, such as &lt; for <
names: entities
: entity: ( code "name" -- ) parse-name entities add-name ;
38 entity: amp  60 entity: lt  62 entity: gt  34 entity: quot  39 entity: apos
160 entity: nbsp  169 entity: copy  171 entity: laquo  187 entity: raquo  183 entity: middot
$2013 entity: ndash  $2014 entity: mdash  $2018 entity: lsquo  $2019 entity: rsquo
$201c entity: ldquo  $201d entity: rdquo  $2022 entity: bull  $2026 entity: hellip
$2190 entity: larr  $2192 entity: rarr  $20ac entity: euro  215 entity: times

: digit-value ( char -- n ) \ 99 if it is none
  capital dup [char] 0 [char] : within if [char] 0 - exit then
  dup [char] A [char] G within if [char] A - 10 + else drop 99 then ;
0 value number-base
: numbered ( text length -- code | 0 ) \ "65" or "x41"
  10 to number-base
  2dup s" x" starts? if 1 /string  16 to number-base then
  0 -rot bounds ?do
    i c@ digit-value dup number-base < if swap number-base * + else drop then
  loop ;
: entity-at { name end | limit length found -- code length | 0 0 } \ NAME: after the &
  end name - 12 min to limit
  name limit [char] ; first-of to length
  length limit < 0= if 0 0 exit then
  name length s" #" starts? if name length 1 /string numbered to found else
    name length entities find-name if to found then then
  found dup if length 1+ else 0 then ;
: put-entity ( -- ) \ after the &
  source source-end entity-at dup if +to source put-code else 2drop [char] & solid then ;
\ A text of the page as it is meant, for what is compared or typed. Only ASCII is needed.
: plain-text { text length target room | end count letter size -- count }
  text length + to end
  begin text end <  count room < and while
    text c@ to letter  1 +to text
    letter [char] & = if text end entity-at to size  size if to letter  size +to text else drop then then
    letter 128 < if letter target count + c!  1 +to count then
  repeat count ;

\ ---- Tags

0 value tag  0 value tag-end             \ after the name, up to the >
create tag-name 16 allot
false value closing-tag

: letter? ( char -- flag ) dup capital [char] A [char] [ within  swap [char] 0 [char] : within or ;
: find-tag-end { | place -- } \ a > inside of quotes does not count
  source to place
  begin place source-end < while
    place c@ [char] > = if place to tag-end exit then
    place c@ [char] " = place c@ [char] ' = or  place 1- c@ [char] = = and if
      place 1+  source-end over -  place c@ first-of 1+ +to place        \ the other quote
    then 1 +to place
  repeat source-end to tag-end ;
: read-tag ( -- ) \ after the <
  source c@ [char] / = dup to closing-tag if 1 +to source then
  0 tag-name c!
  begin source source-end < if source c@ letter? else false then while
    tag-name c@ 15 < if source c@ tag-name append-char then  1 +to source
  repeat
  source to tag  find-tag-end  tag-end 1+ source-end min to source ;

: tag-blank? ( char -- flag ) dup bl <= swap [char] / = or ;
0 value place-in-tag
: in-tag? ( -- flag ) place-in-tag tag-end < ;
: here-c@ ( -- char ) in-tag? if place-in-tag c@ else 0 then ;
: skip-in-tag ( n -- ) +to place-in-tag ;
: attribute-value ( -- text length ) \ after the name; empty if there is none
  here-c@ [char] = <> if s" " exit then  1 skip-in-tag
  here-c@ { quote | start length }
  quote [char] " = quote [char] ' = or if
    1 skip-in-tag  place-in-tag to start
    start  tag-end start - 0 max  quote first-of to length
    length 1+ skip-in-tag  start length exit
  then
  place-in-tag to start
  begin here-c@ bl > while 1 skip-in-tag repeat  start place-in-tag start - ;
: attribute { name length | start found -- text length true | false }
  tag to place-in-tag
  begin
    begin in-tag? if here-c@ tag-blank? else false then while 1 skip-in-tag repeat
  in-tag? while
    place-in-tag to start
    begin here-c@ dup bl > swap [char] = <> and while 1 skip-in-tag repeat
    start place-in-tag start -  name length text= to found
    attribute-value  found if true exit then 2drop
  repeat false ;

: skip-comment ( -- ) \ after "<!--"
  begin source source-end < while
    source source-end over - s" -->" starts? if 3 +to source exit then  1 +to source
  repeat ;
: skip-content ( -- ) \ up to the end tag
  begin source source-end over - [char] < scan drop to source  source source-end < while
    source 1+ c@ [char] / =
    source 2 + source-end over - 0 max tag-name count starts? and if exit then
    1 +to source
  repeat ;

: end-title ( -- )
  in-title if
    web-text line-begin + out line-begin - 60 min web-title place-text
    line-begin to out  false to in-title  false to gap
  then ;
: new-link { text length kind | entry -- n }
  1 +to link-count  link-count ['] web-link need-entry to entry
  text entry link-text !  length entry link-length !  kind entry link-kind !  link-count ;
: end-link ( -- ) mark mark-link mark-example or invert and to mark ;
: begin-link ( n -- ) end-link mark or to mark ;
false value quiet-links                  \ In source code, nearly every word is a link, which only shows under the mouse.
: style ( bits -- ) closing-tag if invert mark and else mark or then to mark ;
: class? ( text length -- flag ) s" class" attribute if text= else 2drop false then ;

\ ---- Images

20 constant strip-height                 \ LINE-HEIGHT of the window
: number-of ( name length -- n ) \ the number in this attribute, or 0. Percentages do not count.
  attribute 0= if 0 exit then
  { text length | n -- n }
  length 0 ?do
    text i + c@ [char] 0 - dup 10 u< 0= if drop text i + c@ [char] % = if 0 to n then leave then
    n 10 * + 65535 min to n
  loop n ;
: add-strips { place | line -- } \ lines for the image
  place place-high @ strip-height up-to 0 ?do
    line-count ['] web-line need-entry to line  1 +to line-count
    place-count 1- in-image + line line-start l!  i line line-length w!  indent line line-indent w!  source line line-source !
  loop ;
: image-width ( -- n ) columns indent - text-width 1 max ;    \ what there is room for
: place-web-image { entry asked-wide asked-high | place -- shown? }
  place-count ['] image-place need-entry to place
  entry asked-wide asked-high image-width place size-place
  place place-wide @ 0= if false exit then
  place place-wide @ least-shown > place place-high @ least-shown > and 0= if true exit then
  \ The line before it ends, also if it only has a star.
  false to gap  out line-begin > if break-line then
  1 +to place-count  place-count places-used max to places-used
  mark mark-link and place place-link !  place add-strips  true ;
: show-image ( -- shown? )
  s" src" attribute 0= if false exit then
  s" width" number-of  s" height" number-of  { text length wide high }
  wide 1 least-shown 1+ within  high 1 least-shown 1+ within  or if true exit then     \ It is not even loaded.
  text length find-image wide high place-web-image ;
: do-image ( -- )
  closing-tag in-title or if exit then
  show-image if exit then
  s" alt" attribute 0= if exit then
  dup if [char] [ solid  bounds ?do i c@ dup printable? 0= if drop bl then
    dup bl = if put-blank else solid then loop  [char] ] solid else 2drop then ;
: change-indent ( n -- ) indent + 0 max columns 2/ min to indent ;
: 0style ( -- ) mark mark-link and to mark ;

\ What each tag does. The words run for the end tag as well.

names: tags
: for-tags: ( xt "names" -- ) \ to the end of the line
  { word -- }
  10 parse begin bl split dup while word -rot tags add-name repeat 2drop 2drop ;

: leave-out ( -- ) closing-tag 0= if skip-content then ;
' leave-out for-tags: script style template svg

: title-tag ( -- )
  closing-tag if end-title else out line-begin = if true to in-title then then ;
' title-tag for-tags: title

: skip-link ( -- ) s" number" class? if skip-content then ;    \ the number of a line of source code
: start-link ( -- )
  end-link  s" href" attribute if to-page new-link begin-link then
  quiet-links as-written and if mark mark-example or to mark  skip-link then ;
: main-tag ( -- ) new-line  closing-tag if false else s" source" class? then to quiet-links ;
' main-tag for-tags: main
: link-tag ( -- ) closing-tag if end-link else start-link then ;
' link-tag for-tags: a
' do-image for-tags: img
' break-line for-tags: br

: code-tag ( -- ) as-written 0= if mark-code style then ;
' code-tag for-tags: code samp tt
: strong-tag ( -- ) mark-strong style ;
' strong-tag for-tags: b strong
\ The font has no small digits, so 2<sup>12</sup> becomes 2^12.
: power-tag ( -- ) closing-tag 0= if [char] ^ solid then ;
' power-tag for-tags: sup
: quote-tag ( -- ) [char] " solid ;
' quote-tag for-tags: q

\ Of the many classes of a SPAN, a few have a look of their own. SPAN-LOOKS has four bits for each one that is open.
0 value span-looks
: nth-look ( n -- bits ) case 1 of mark-quiet endof 2 of mark-strong endof 0 swap endcase ;
: span-look ( -- n )
  s" effect" class? s" comment" class? or if 1 exit then  s" defined" class? if 2 else 0 then ;
: span-tag ( -- )
  closing-tag if span-looks 15 and nth-look  span-looks 4 rshift to span-looks else
    span-look dup span-looks 4 lshift or to span-looks nth-look then  style ;
' span-tag for-tags: span

\ ---- Lists. In the menu of a page, which has the tag NAV, the entries are next to each other, or it would fill the window.

structure
  cell: list-indent                      \ of its entries
  cell: list-number                      \ of the last entry, or -1 without numbers
end-structure list-size
8 list-size table: open-list
0 value list-depth
0 value list-floor                       \ how many of them are around the table with this cell
: in-list? ( -- flag ) list-depth list-floor > ;
: this-list ( -- list ) list-depth 1- open-list ;
: back-to-entry ( -- ) 0 to hang  in-list? if this-list list-indent @ to indent then ;
: begin-list ( number -- )
  back-to-entry  3 change-indent
  list-depth ['] open-list need-entry  1 +to list-depth  swap over list-number !  indent swap list-indent ! ;
: end-list ( -- ) in-list? 0= if exit then  back-to-entry  -1 +to list-depth  -3 change-indent ;
: list-of ( number -- ) \ a list inside of another one needs no empty lines
  new-line  in-nav if drop exit then
  in-list? 0= if new-paragraph then
  closing-tag if drop end-list else begin-list then
  in-list? 0= if new-paragraph then ;
: list-tag ( -- ) -1 list-of ;
' list-tag for-tags: ul dl blockquote
: numbered-tag ( -- ) 0 list-of ;
' numbered-tag for-tags: ol

: nav-tag ( -- ) new-paragraph  closing-tag 0= to in-nav ;
' nav-tag for-tags: nav
: nav-entry ( -- ) closing-tag 0=  out line-begin > and if false to gap  3 0 do bl put loop then ;
: put-star ( -- )
  in-list? if this-list list-number @ else -1 then
  dup 0< if drop [char] * solid else 1+ dup this-list list-number !  n>text solid-text [char] . solid then
  out to star-end  true to gap  out line-begin - 1+ to hang ;
: entry-tag ( -- )
  in-nav if nav-entry exit then
  new-line  back-to-entry  closing-tag 0= if put-star then ;
' entry-tag for-tags: li

: heading-tag ( -- ) new-paragraph 0style mark-heading style ;
' heading-tag for-tags: h1 h2 h3 h4 h5 h6

include applications/internet/web/examples.fs

\ A text as it is written. The first line end after the tag does not count.
: written-tag ( -- )
  closing-tag if
    new-line  end-examples  false to as-written  0 to look  0style  new-paragraph exit
  then
  new-paragraph  true to as-written  look-panel to look
  source source-end < if source c@ 10 = if 1 +to source then then
  begin-examples ;
' written-tag for-tags: pre
: key-tag ( -- ) in-session? if example-tag else mark-strong style then ;
' key-tag for-tags: kbd

\ ---- Parts that can be hidden, such as the solution of an exercise. SUMMARY has the text that shows and hides the rest.

memory: folds-memory                     \ for each of them, whether it is open
0 value folds-known  0 value fold-count
: fold ( n -- address ) 8 * folds-memory memory-at @ + ;
: forget-folds ( -- ) 0 to folds-known ;
: need-fold ( n -- )
  dup folds-known < if drop exit then
  1+ dup 8 * folds-memory need-memory drop  dup folds-known do 0 i fold ! loop  to folds-known ;
: fold-tag ( -- )
  new-paragraph  closing-tag if exit then
  1 +to fold-count  fold-count need-fold
  s" open" attribute if 2drop  fold-count fold @ 0= if 1 fold-count fold ! then then ;
' fold-tag for-tags: details
: fold-open? ( n -- flag ) fold @ 1 = ;
: toggle-fold ( n -- ) dup fold-open? if 2 else 1 then swap fold ! ;
: summary-tag ( -- )
  fold-count 0= if exit then
  closing-tag 0= if
    fold-count 0 to-fold new-link begin-link
    fold-count fold-open? if [char] - else [char] + then solid  true to gap exit
  then
  end-link  new-line
  fold-count fold-open? 0= if s" details" tag-name place-text skip-content then ;
' summary-tag for-tags: summary

' new-paragraph for-tags: p form figure
' new-line for-tags: div dt dd section article header footer aside address center caption option

\ ---- The place in a page that an address leads to, as in "page.html#place"

128 constant place-size
create wanted-place place-size 1+ allot  0 wanted-place c!
-1 value place-line                      \ its line, or -1
create this-place place-size allot
: wanted? ( -- flag ) \ whether the current tag has this name
  wanted-place c@ 0<> place-line 0< and 0= if false exit then
  s" id" attribute if this-place place-size plain-text this-place swap wanted-place count text= else false then ;

include applications/internet/web/tables.fs

: do-tag ( -- )
  measuring? if false else wanted? then
  tag-name count tags find-name if execute then
  if row-or-line to place-line then ;

\ ---- The whole page

: start-page ( -- )
  0 to line-count  0 to place-count  0 to link-count  0 to out  0 to line-begin  0 to indent  0 to mark
  false to gap  false to as-written  false to in-title  0 web-title c!
  0 to first-line  0 to hang  0 to look  -1 to star-end  0 to span-looks  0 to list-depth  0 to list-floor  false to in-nav  false to quiet-links  0 to fold-count
  end-examples  -1 to place-line  no-table to table-state ;
: end-page ( -- ) end-title new-line ;
: next-piece ( -- )
  source c@ [char] < = source 1+ source-end < and if
    source 1+ c@ dup capital [char] A [char] [ within over [char] / = or if drop 1 +to source read-tag do-tag exit then
    dup [char] ! = swap [char] ? = or if
      source source-end over - s" <!--" starts? if 4 +to source skip-comment else
        1 +to source read-tag then exit then
  then
  source c@ [char] & = if 1 +to source put-entity exit then
  next-code put-code ;
' next-piece to piece-word
: read-html ( text length -- )
  start-page  bounds to source to source-end
  begin source source-end < while next-piece repeat  end-page ;
: read-plain ( text length -- )
  start-page  true to as-written  bounds to source to source-end
  begin source source-end < while next-code put-code repeat  end-page ;
: read-image ( text length -- ) \ a page that is an image, which is there already
  start-page  bounds to source to source-end
  0 web-image 0 0 place-web-image drop ;
