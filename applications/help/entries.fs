\ The entries of the word reference, and lists of them. common/files/help.fs knows how the text is built.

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

\ ---- The lines of an entry as they are shown. One that is too long goes on in the next row, as in the Forth window.

64 constant help-columns
structure
  cell: row-text
  cell: row-length
  cell: row-example?
end-structure row-size
memory: entry-rows
0 value row-count
: nth-row ( n -- address ) row-size * entry-rows memory-at @ + ;
: add-row { text length is-example -- }
  row-count 1+ row-size * entry-rows need-memory drop
  text row-count nth-row row-text !  length row-count nth-row row-length !  is-example row-count nth-row row-example? !
  1 +to row-count ;
: add-line { text length | is-example -- }
  text length example? to is-example
  begin
    text length help-columns min is-example add-row
    text length help-columns over min /string to length to text
  length 0= until ;
: lay-out { text length | size -- }
  0 to row-count
  begin length 0> while
    text length line-size to size  text size add-line
    text length size 1+ length min /string to length to text
  repeat
  begin row-count 0> while row-count 1- nth-row row-length @ 0= while -1 +to row-count repeat then ;    \ no empty lines at the end

\ ---- A word of the text, if it has an entry

: blank-at? ( address -- flag ) c@ bl > 0= ;
: word-around { text length column | start end -- name length } \ up to the blanks on both sides, or empty
  column length < 0= if text 0 exit then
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
