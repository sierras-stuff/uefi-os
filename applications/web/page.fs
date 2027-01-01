\ The page viewer: makes lines of text out of HTML.
\
\ Everything is written to WEB-TEXT, one character after the other. A line is a part of that, so
\ breaking one only means to write down where it ends. For each character, there is a number
\ that says which link it belongs to, and whether it is part of a heading.

memory: text-memory  0 value web-text
memory: marks-memory  0 value web-marks
0 value text-room                        \ how many characters fit
$80000000 constant mark-heading
$7fffffff constant mark-link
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
end-structure line-size
1024 line-size table: web-line
$80000000 constant in-image
: image-line? ( line -- flag ) line-start l@ in-image and 0<> ;
: image-of ( line -- place ) line-start l@ in-image - image-place ;
structure
  cell: link-text
  cell: link-length
end-structure link-size
64 link-size table: web-link             \ The first is not used, as 0 means none.
: link-address ( n -- text length ) web-link dup link-text @ swap link-length @ ;

0 value source  0 value source-end       \ what is left of the page
0 value out                              \ how many characters there are
0 value line-begin                       \ where the current line starts
0 value indent
0 value mark                             \ for the next characters
false value gap                          \ a blank comes before the next one
0 value gap-mark                         \ a blank before a link is not part of it
false value as-written                   \ blanks and line ends count
false value in-title

\ ---- Lines

: end-line-at { end next | line -- }
  line-count ['] web-line need-entry to line
  line-begin line line-start l!  end line-begin - line line-length w!  indent line line-indent w!
  source line line-source !
  1 +to line-count  next to line-begin ;
: wrap ( -- ) \ at the last blank, if there is one
  out 1- begin dup line-begin > while
    dup web-text + c@ bl = if dup 1+ end-line-at exit then 1-
  repeat drop  out 1- dup end-line-at ;
: put ( char -- )
  out text-room >= if more-text then
  out web-text + c!  mark out 4 * web-marks + l!  1 +to out
  in-title 0=  out line-begin - columns indent - > and if wrap then ;

: break-line ( -- ) out dup end-line-at  false to gap ;
\ The text of a list entry can be a paragraph. It still belongs after the star.
: only-star? ( -- flag ) out line-begin - 1 =  web-text line-begin + c@ [char] * = and ;
: new-line ( -- ) \ if there is something in this one
  only-star? if true to gap exit then
  false to gap  out line-begin > if break-line then ;
: new-paragraph ( -- ) \ with an empty line before it, but not two
  new-line  only-star? 0= line-count 0<> and if
    line-count 1- web-line dup image-line? swap line-length w@ 0<> or if break-line then then ;

\ ---- Characters. The font only has those of ASCII, so others become something similar.

: solid ( char -- )
  gap if
    false to gap  mark gap-mark to mark  out line-begin > if bl put then  to mark
  then put ;
: solid-text ( text length -- ) bounds ?do i c@ solid loop ;
: put-blank ( char -- )
  as-written 0= if drop  gap 0= if mark to gap-mark then  true to gap exit then
  dup 10 = if drop break-line else 13 <> if bl put then then ;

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
: put-entity { | name limit length found -- } \ after the &
  source to name  source-end source - 12 min to limit
  name limit [char] ; first-of to length
  length limit < if
    name length s" #" starts? if name length 1 /string numbered to found else
      name length entities find-name if to found then then
  then
  found 0= if [char] & solid exit then
  length 1+ +to source  found put-code ;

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
: start-link ( -- )
  0 to mark  s" href" attribute 0= if exit then
  1 +to link-count  link-count ['] web-link need-entry { entry }
  entry link-length !  entry link-text !
  link-count to mark ;
: end-link ( -- ) mark mark-heading and to mark ;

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

: link-tag ( -- )
  closing-tag if end-link else mark mark-heading and start-link mark or to mark then ;
' link-tag for-tags: a
' do-image for-tags: img
' break-line for-tags: br

: cell-tag ( -- ) \ cells of a table stand next to each other
  closing-tag 0= out line-begin > and if false to gap bl put bl put then ;
' cell-tag for-tags: td th

: list-tag ( -- ) \ a list inside of another one needs no empty lines
  new-line  indent 0= if new-paragraph then
  closing-tag if -3 else 3 then change-indent
  indent 0= if new-paragraph then ;
' list-tag for-tags: ul ol dl blockquote

: entry-tag ( -- ) new-line closing-tag 0= if [char] * solid true to gap then ;
' entry-tag for-tags: li

: heading-tag ( -- ) new-paragraph  closing-tag if 0 else mark-heading then to mark ;
' heading-tag for-tags: h1 h2 h3 h4 h5 h6

: written-tag ( -- ) new-paragraph closing-tag 0= to as-written ;
' written-tag for-tags: pre

: rule-tag ( -- ) new-paragraph columns indent - 0 do [char] - put loop new-paragraph ;
' rule-tag for-tags: hr
' new-paragraph for-tags: p table form figure
' new-line for-tags: div tr dt dd section article header footer nav main aside address center caption option

: do-tag ( -- ) tag-name count tags find-name if execute then ;

\ ---- The whole page

: start-page ( -- )
  0 to line-count  0 to place-count  0 to link-count  0 to out  0 to line-begin  0 to indent  0 to mark
  false to gap  false to as-written  false to in-title  0 web-title c! ;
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
: read-html ( text length -- )
  start-page  bounds to source to source-end
  begin source source-end < while next-piece repeat  end-page ;
: read-plain ( text length -- )
  start-page  true to as-written  bounds to source to source-end
  begin source source-end < while next-code put-code repeat  end-page ;
: read-image ( text length -- ) \ a page that is an image, which is there already
  start-page  bounds to source to source-end
  0 web-image 0 0 place-web-image drop ;
