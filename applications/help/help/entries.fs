\ The entries of the word reference, and lists of them. libraries/reference/reference.fs knows how the text is built.

\ ---- All entries, in the order of the text: those of the words, then SUBJECTS, and then one for each subject

structure
  cell: entry-text
  cell: entry-length
end-structure entry-place-size
memory: entry-places
0 value entry-count
0 value word-count                       \ also the number of the entry SUBJECTS
: entry-place ( n -- address ) entry-place-size * entry-places memory-at @ + ;
: nth-entry ( n -- text length ) entry-place dup entry-text @ swap entry-length @ ;
: nth-name ( n -- name length ) nth-entry help-name ;
: add-entry { text length -- }
  entry-count 1+ entry-place-size * entry-places need-memory drop
  text entry-count entry-place entry-text !  length entry-count entry-place entry-length !
  1 +to entry-count ;
: read-entries { text length | size -- }
  0 to entry-count  -1 to word-count
  begin length 0> while
    text length help-size to size
    word-count 0< if text size help-name s" subjects" text= if entry-count to word-count then then
    text size add-entry
    text length size /string to length to text
  repeat ;
: subject? ( n -- flag ) word-count > ;
: entry-of { name length -- n | -1 } \ The one of the word is first.
  entry-count 0 ?do i nth-name name length text= if i exit then loop -1 ;

\ ---- The list that the window shows: numbers of entries

memory: listed
0 value listed-count
: nth-listed ( n -- entry ) cells listed memory-at @ + @ ;
: list-entry ( entry -- )
  listed-count 1+ cells listed need-memory  listed-count cells + !  1 +to listed-count ;
: list-range ( end start -- ) 0 to listed-count  ?do i list-entry loop ;
: list-subjects ( -- ) entry-count word-count 1+ list-range ;

\ The words of a subject. Their entries follow each other, so only the first name has to be found.
: count-names { text length | n -- n }
  begin text length next-name while drop to length to text 1 +to n repeat  drop 2drop n ;
: list-subject { n | text length first -- }
  n nth-entry after-empty-line after-empty-line to length to text
  text length next-name entry-of to first  2drop
  first 0< if 0 to listed-count exit then
  text length count-names first + first list-range ;

\ The words that fit a text. The word of that name comes first, then the names that contain it, and then the others.
0 enum: same-name part-of-name other-name
: kind-of-match { n text size -- kind }
  n nth-name text size text= if same-name exit then
  n nth-name text size contains? if part-of-name else other-name then ;
: list-matches { text size | kind -- }
  0 to listed-count
  3 0 do
    i to kind
    word-count 0 ?do
      i text size kind-of-match kind = if
        kind other-name = if i nth-entry text size mentions-all? else true then if i list-entry then
      then
    loop
  loop ;

\ ---- The lines of an entry, without the marks. The text breaks descriptions into short lines. These are put together
\ again here, one line for each paragraph, as the window can have any width.

structure
  cell: line-text
  cell: line-length
  cell: line-typed                       \ how much of it is typed
  cell: line-example?
  cell: line-goes-on?                    \ whether the next line belongs to the same example
end-structure entry-line-size
memory: entry-lines
0 value line-count
: nth-line ( n -- address ) entry-line-size * entry-lines memory-at @ + ;
memory: shown-text                       \ a copy of the entry without the marks
0 value shown-length

: copy-shown ( text length -- ) \ to the end of the last line. The memory is large enough from the start, so it does not move.
  dup line-count 1- nth-line line-length +!
  tuck  shown-text memory-at @ shown-length +  swap move  +to shown-length ;
: mark-place ( text length -- n ) \ or the length
  dup { text length size } length 0 ?do text i + c@ mark? if i exit then loop size ;
: new-line ( example? -- )
  line-count 1+ entry-line-size * entry-lines need-memory drop
  line-count nth-line { is-example line }  1 +to line-count
  line entry-line-size erase  is-example line line-example? !
  shown-text memory-at @ shown-length + line line-text ! ;
: in-paragraph? { | line -- flag } \ whether the last line is part of a description. The first one of an entry has the name.
  line-count 2 < if false exit then
  line-count 1- nth-line to line  line line-example? @ 0=  line line-length @ 0<> and ;
: add-example { text length | typed -- }
  true new-line
  text length mark-place to typed
  typed length = if text length copy-shown exit then
  text typed + c@ typed-goes-on = line-count 1- nth-line line-goes-on? !  typed line-count 1- nth-line line-typed !
  text typed copy-shown  text length typed 1+ /string copy-shown ;
: add-line ( text length -- )
  2dup example? line-count 0<> and if add-example exit then
  dup 0<> in-paragraph? and if 1 /string copy-shown exit then    \ One of the two blanks at the start separates the words.
  false new-line copy-shown ;

\ ---- The rows of the window. A paragraph is broken between words, and everything else anywhere, as in the Forth window.

64 value help-columns
2 constant paragraph-indent
structure
  cell: row-text
  cell: row-length
  cell: row-indent                       \ how many blanks come before it
  cell: row-typed                        \ how many characters of it are typed, in an example
  cell: row-line                         \ the number of its line
end-structure row-size
memory: entry-rows
0 value row-count
: nth-row ( n -- address ) row-size * entry-rows memory-at @ + ;
: add-row { text length indent typed line | row -- }
  row-count 1+ row-size * entry-rows need-memory drop  row-count nth-row to row  1 +to row-count
  text row row-text !  length row row-length !  indent row row-indent !
  typed 0 max length min row row-typed !  line row row-line ! ;
: leading-blanks { text length | n -- n }
  begin n length < if text n + c@ bl = else false then while 1 +to n repeat n ;
: fitting-words { text length room | least -- n } \ how many characters. Blanks at the start make no row of their own.
  length room > 0= if length exit then
  text length leading-blanks to least
  room begin dup least > if text over + c@ bl <> else false then while 1- repeat  dup least > 0= if drop room then ;
: add-paragraph { text length line | indent size -- }
  0 to indent
  begin
    text length help-columns indent - fitting-words to size
    text size indent 0 line add-row
    text length size /string to length to text  paragraph-indent to indent
    text length 2dup leading-blanks /string to length to text
  length 0= until ;
: add-pieces { text length typed line -- }
  begin
    text length help-columns min 0 typed line add-row  help-columns negate +to typed
    text length help-columns over min /string to length to text
  length 0= until ;
: add-rows { n | line -- } \ of this line
  n nth-line to line
  line line-example? @ 0= n 0<> and if line line-text @ line line-length @ n add-paragraph
  else line line-text @ line line-length @ line line-typed @ n add-pieces then ;
: make-rows ( -- ) \ for the width of the window, without empty ones at the end
  select-nothing  0 to row-count  line-count 0 ?do i add-rows loop
  begin row-count if row-count 1- nth-row row-length @ 0= else false then while -1 +to row-count repeat ;
: lay-out { text length | size -- }
  0 to line-count  0 to shown-length  length shown-text need-memory drop
  begin length 0> while
    text length line-size to size  text size add-line
    text length size 1+ length min /string to length to text
  repeat
  make-rows ;

: row>line ( row -- line ) nth-row row-line @ ;
: example-row? ( row -- flag ) row>line nth-line line-example? @ ;

\ ---- Examples to try. One can have several lines, such as those of a definition.

: first-of-example { line -- line }
  begin line 0> if line 1- nth-line line-goes-on? @ else false then while -1 +to line repeat line ;
: last-of-example { line -- line } begin line nth-line line-goes-on? @ while 1 +to line repeat line ;
memory: example-text  0 value example-length
: add-typed { text length -- }
  text length 2dup leading-blanks /string to length to text
  text  example-text memory-at @ example-length +  length move  length +to example-length
  10 example-text memory-at @ example-length + c!  1 +to example-length ;
: example-at { line -- text length } \ what is typed, with a line end after each line
  0 to example-length  shown-length line-count + example-text need-memory drop
  line last-of-example 1+ line first-of-example do i nth-line line-text @ i nth-line line-typed @ add-typed loop
  example-text memory-at @ example-length ;

\ ---- A word of the text, if it has an entry

: blank-at? ( address -- flag ) c@ bl > 0= ;
: word-around { text length column | start end -- name length } \ up to the blanks on both sides, or empty
  column 0 length within 0= if text 0 exit then
  text column + blank-at? if text 0 exit then
  column to start  column to end
  begin start 0> if text start + 1- blank-at? 0= else false then while -1 +to start repeat
  begin end length < if text end + blank-at? 0= else false then while 1 +to end repeat
  text start +  end start - ;
\ In a sentence, a comma or a full stop can follow the name.
: named-entry { name length | n -- n | -1 }
  length 0= if -1 exit then
  name length entry-of to n  n 0< 0= if n exit then
  name length last-char [char] , =  name length last-char [char] . = or if name length 1- entry-of else -1 then ;
