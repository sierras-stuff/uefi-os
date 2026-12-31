\ Attributes of files, and finding files by them. Settings such as "kind=text year=2026" and queries such as
\ "kind=text year>2020" have the same form, so one word reads both.
\
\ All terms of a query have to be true. OR divides it into groups, and then all terms of one group have to be
\ true. SORT:YEAR and REVERSE:YEAR, anywhere in a query, say in which order the files come. A name cannot
\ have a colon, so these are never a part of one.

0 enum: op-is op-not op-below op-above op-most op-least op-has
structure
  cell: term-operator
  cell: term-name     cell: term-name-length        \ These are in the message with the request.
  cell: term-value    cell: term-value-length
  cell: term-entry                       \ a place in the index, or -1 if that has no use for the term
  cell: term-after-or                    \ whether it begins another group
end-structure term-size
32 constant max-terms
max-terms term-size table: nth-term
0 value term-count
: name-of  ( term -- text length ) dup term-name @ swap term-name-length @ ;
: value-of ( term -- text length ) dup term-value @ swap term-value-length @ ;

\ The attributes to sort by, the most important one first
structure
  cell: key-name  cell: key-name-length
  cell: key-reverse                      \ whether the largest value comes first
end-structure key-size
8 constant max-keys
max-keys key-size table: nth-key
0 value key-count

\ ---- Reading them

0 value terms  0 value terms-length      \ what is left to read
: next-char ( -- char ) terms-length if terms c@ else 0 then ;
: skip-char ( -- ) terms terms-length 1 /string to terms-length to terms ;
: next-char? ( char -- flag ) next-char = dup if skip-char then ;
: attribute-char? ( char -- flag )
  dup capital [char] A [char] Z 1+ within  over [char] 0 [char] 9 1+ within or
  over [char] - = or  over [char] _ = or  swap [char] . = or ;
: read-name ( -- text length )
  terms begin next-char attribute-char? while skip-char repeat  terms over - ;
: read-value ( -- text length ) \ One with blanks is in quotes.
  [char] " next-char? if
    terms terms-length [char] " scan nip 0= abort" a value has no quote at its end"
    terms terms-length [char] " split 2swap to terms-length to terms exit
  then
  terms begin next-char bl > while skip-char repeat  terms over - ;
: read-operator ( -- operator | -1 )
  [char] = next-char? if op-is exit then
  [char] ~ next-char? if op-has exit then
  [char] < next-char? if
    [char] = next-char? if op-most else [char] > next-char? if op-not else op-below then then exit
  then
  [char] > next-char? if [char] = next-char? if op-least else op-above then else -1 then ;

: read-term { term | start length operator -- }
  terms to start  terms-length to length
  read-name term term-name-length ! term term-name !
  term term-name-length @ if read-operator else -1 then to operator
  operator 0< if                         \ A word alone is a part of the name of a file.
    start to terms  length to terms-length  op-has to operator
    s" name" term term-name-length ! term term-name !
  then
  operator term term-operator !
  term name-of nip max-attribute-name > abort" the name of an attribute is too long"
  read-value term term-value-length ! term term-value !
  term value-of nip max-attribute-value > abort" the value of an attribute is too long"
  next-char bl > abort" a blank is missing between two attributes" ;
: next-word? { text length -- flag } \ skips it if it comes next
  terms terms-length length min text length text= dup if
    terms terms-length length /string to terms-length to terms
  then ;
: next-or? ( -- flag )
  terms-length 2 > if terms 2 + c@ bl > if false exit then then  s" or" next-word? ;
: read-key { reverse | key -- }
  key-count max-keys = abort" these are too many attributes to sort by"
  key-count nth-key to key  reverse key key-reverse !
  read-name key key-name-length ! key key-name !
  key key-name-length @ 0= next-char bl > or abort" the attribute to sort by is missing, as in sort:year"
  1 +to key-count ;
false value after-or                     \ Then a term has to follow.
: read-or ( -- )
  term-count 0= after-or or abort" there has to be a term on both sides of or"  true to after-or ;
: read-one ( -- )
  next-or? if read-or exit then
  s" sort:" next-word? if false read-key exit then
  s" reverse:" next-word? if true read-key exit then
  term-count max-terms = abort" these are too many attributes at once"
  term-count nth-term read-term  after-or term-count nth-term term-after-or !
  false to after-or  1 +to term-count ;
: read-terms ( text length -- )
  to terms-length to terms  0 to term-count  0 to key-count  false to after-or
  begin
    begin next-char 1 bl 1+ within while skip-char repeat
  terms-length while read-one repeat
  after-or abort" there has to be a term on both sides of or" ;

\ ---- What a file has

: pair-of { name length record | pair -- pair | 0 }
  record pairs-of to pair
  record record-pairs w@ 0 ?do
    pair pair-name name length text= if pair exit then  pair next-pair to pair
  loop 0 ;
\ These are not in the list of the record, but can be used in queries as well.
: size-of ( record -- n ) record-size @ ;
: date-of ( record -- n ) record-date l@ ;
: time-of ( record -- n ) record-time l@ ;
names: known-attributes
' size-of s" size" known-attributes add-name
' date-of s" date" known-attributes add-name
' time-of s" time" known-attributes add-name

\ ---- Whether a term is true for a file

: compare-texts { text length other size -- n } \ below 0 if the first one comes first
  length size min 0 ?do
    text i + c@ capital other i + c@ capital - ?dup if exit then
  loop length size - ;
: compare-values ( text length text length -- n ) \ as numbers if both are
  2over whole-number if >r 2dup whole-number if >r 2drop 2drop r> r> swap - exit then r> drop then
  compare-texts ;
: has-text? { text length part size -- flag }
  length size - 1+ 0 max 0 ?do text i + size part size text= if true exit then loop false ;
: value-fits? ( text length term -- flag )
  { text length term }
  term term-operator @ op-has = if text length term value-of has-text? exit then
  text length term value-of compare-values
  term term-operator @ case
    op-is    of 0= endof
    op-not   of 0<> endof
    op-below of 0< endof
    op-above of 0> endof
    op-most  of 1 < endof
    op-least of -1 > endof
  endcase ;
\ A file without the attribute is like one with an empty value, except that this is not below others.
: missing-fits? ( term -- flag )
  dup term-value-length @ 0= swap term-operator @ case
    op-is  of endof
    op-not of 0= endof
    nip false swap
  endcase ;
: term-fits? { term record | pair -- flag }
  term name-of record pair-of to pair
  pair if pair pair-value term value-fits? exit then
  term name-of known-attributes find-name if record swap execute n>text term value-fits? exit then
  term missing-fits? ;
: file-fits? { file | fits? -- flag }
  true to fits?                          \ for the terms of this group so far
  term-count 0 ?do
    i nth-term term-after-or @ if fits? if true exit then  true to fits? then
    fits? if i nth-term file record-of term-fits? to fits? then
  loop fits? ;

\ ---- Finding files. If one term of each group is like "kind=text", the index leads to the few files with that.

false value by-index?                    \ Then CANDIDATES has a 1 for each file that can fit.
: in-index? { term -- flag }
  term name-of known-attributes find-name if drop false exit then
  term term-operator @ op-is =  term term-value-length @ 0<> and ;
: prepare-term ( term -- )
  dup in-index? if dup name-of 2 pick value-of chain-of @ else -1 then swap term-entry ! ;
: group-end ( n -- n ) \ of the group that begins with this term
  begin 1+ dup term-count < if dup nth-term term-after-or @ 0= else false then while repeat ;
\ Goes along the chains of all terms of a group at once. The one that ends first leads to the fewest files.
: rarest-term { from end | some? entry -- term | 0 }
  end from do i nth-term prepare-term loop
  begin
    false to some?
    end from do
      i nth-term term-entry @ to entry
      entry 0= if i nth-term unloop exit then
      entry -1 <> if true to some?  entry entry-next @ i nth-term term-entry ! then
    loop
  some? 0= until 0 ;
: mark-candidates { term | entry -- }
  term name-of term value-of chain-of @ to entry
  begin entry while
    entry entry-pair @ term name-of term value-of pair-is? if 1 candidates entry entry-file @ + c! then
    entry entry-next @ to entry
  repeat ;

: mark-groups { | n term -- } \ A group without such a term can fit any file.
  false to by-index?  term-count 0= if exit then
  candidates max-files erase
  begin n term-count < while
    n n group-end rarest-term to term  term 0= if exit then
    term mark-candidates  n group-end to n
  repeat true to by-index? ;
: next-match { file -- file } \ from this one on, or MAX-FILES if no more of them fit
  begin
    by-index? if candidates file + max-files file - 1 scan drop candidates - to file then
    file max-files < while
    file record-of if file file-fits? if file exit then then
    1 +to file
  repeat max-files ;

\ ---- Sorting them. Numbers come first, then texts, and files without the attribute are always at the end.

0 enum: sort-number sort-text sort-last
structure
  cell: match-file
  cell: match-kind                       \ one of these three
  cell: match-value                      \ a number, or the address of a text
  cell: match-length
end-structure match-size
0 value match-count
: nth-match ( n -- match ) cells match-order + @ ;
: set-match { match key | record pair -- } \ to what the file has for this key
  match match-file @ record-of to record  sort-number match match-kind !
  key key-name @ key key-name-length @ known-attributes find-name if
    record swap execute match match-value ! exit
  then
  key key-name @ key key-name-length @ record pair-of to pair
  pair 0= if sort-last match match-kind ! exit then
  pair pair-value whole-number if match match-value ! exit then
  sort-text match match-kind !  pair pair-value match match-length ! match match-value ! ;
: compare-matches { one other -- n } \ below 0 if the first one is smaller
  one match-kind @ other match-kind @ - ?dup if exit then
  one match-kind @ case
    sort-number of one match-value @ other match-value @ - endof
    sort-text of
      one match-value @ one match-length @  other match-value @ other match-length @ compare-texts
    endof
    0 swap
  endcase ;
: match-before? { one other key -- flag }
  one other compare-matches
  key key-reverse @  one match-kind @ sort-last <> and  other match-kind @ sort-last <> and
  if 0> else 0< then ;

\ Merges sorted pieces into pieces of twice the size. Files with the same value keep their order, so
\ sorting by the least important key first leaves the right order at the end.
: merge-pieces { from middle end key | left right -- }
  from to left  middle to right
  end from do
    right end = if false else
      left middle = if true else right nth-match left nth-match key match-before? then
    then
    if right nth-match 1 +to right else left nth-match 1 +to left then  i cells spare-order + !
  loop ;
: sort-by { key | size -- }
  match-count 0 ?do i nth-match key set-match loop
  1 to size
  begin size match-count < while
    match-count 0 do
      i  i size + match-count min  i size 2* + match-count min  key merge-pieces
    size 2* +loop
    match-order spare-order to match-order to spare-order
    size 2* to size
  repeat ;
: need-matches ( -- ) \ memory, which is only needed after the first query that sorts
  matches if exit then
  max-files cells data-memory to match-order  max-files cells data-memory to spare-order
  max-files match-size * data-memory to matches ;
: collect-matches { | file match -- }
  need-matches  0 to match-count
  begin file next-match to file  file max-files < while
    match-count match-size * matches + to match
    file match match-file !  match match-count cells match-order + !
    1 +to match-count  1 +to file
  repeat ;
: sort-matches ( -- ) collect-matches  key-count 0 do key-count 1- i - nth-key sort-by loop ;

\ ---- The results, by their places. These are the numbers of the files, or places in the sorted list.

\ A query with many results comes several times. What was found out about it is right until the next change.
mail-size buffer: marked-query
: prepare-query { text length -- }
  text length read-terms
  marked-length length = if text length marked-query length text= if exit then then
  -1 to marked-length                    \ until all of it has worked
  mark-groups  key-count if sort-matches then
  text marked-query length move  length to marked-length ;
: next-place ( place -- place file true | place false ) \ from this one on
  key-count if
    dup match-count < if dup nth-match match-file @ true else false then exit
  then
  next-match dup max-files < if dup true else false then ;

\ ---- Changing attributes

: setting-for { name length | found -- term | 0 } \ If there are two of them, the last one counts.
  0 to found
  term-count 0 ?do i nth-term name-of name length text= if i nth-term to found then loop found ;
: check-new-name { file name length -- }
  name length check-data-name
  name length file-named dup -1 = swap file = or 0= abort" that file exists already" ;
: check-setting { file term -- }
  term term-operator @ op-is <> abort" a setting needs an equals sign, as in kind=text"
  term name-of known-attributes find-name if drop true abort" that attribute cannot be set" then
  term name-of s" name" text= if file term value-of check-new-name then
  term value-of bounds ?do i c@ printable? 0= abort" that value has characters that cannot be shown" loop ;
: set-pair { pair | term -- } \ adds an old one to the new record, or what replaces it
  pair pair-name setting-for to term
  term 0= if pair pair-name pair pair-value add-pair exit then
  term term-value-length @ if pair pair-name term value-of add-pair then ;
: data-set { name length settings size | old pair -- }
  settings size read-terms
  key-count 0<>
  term-count 0 ?do i nth-term term-after-or @ or loop
  abort" a setting needs an equals sign, as in kind=text"
  term-count 0= abort" there is nothing to set; write it as in kind=text"
  name length data-find to old  old 0= abort" there is no file of that name"
  term-count 0 do old record-file l@ i nth-term check-setting loop
  kind-file old record-file l@ begin-record
  old ['] add-place each-place
  old record-size @ new-record record-size !  old record-stamp @ new-record record-stamp !
  old record-date l@ new-record record-date l!  old record-time l@ new-record record-time l!
  old pairs-of to pair
  old record-pairs w@ 0 do pair set-pair  pair next-pair to pair loop
  term-count 0 do
    i nth-term name-of 2dup setting-for i nth-term =  -rot old pair-of 0= and
    i nth-term term-value-length @ 0<> and if i nth-term dup name-of rot value-of add-pair then
  loop commit-record ;
