\ Finding files by an attribute. For each attribute of each file, there is an entry in one of many chains.
\ The name of the attribute and its value say in which one. So all files with "kind=text" are in one chain,
\ and few others. The name of a file is an attribute as well.

0 value file-records                     \ for each number of a file, the address of its record, or 0
0 value max-files
0 value file-count
0 value candidates                       \ a byte for each file, for query.fs
0 value matches  0 value match-order  0 value spare-order    \ for sorting them, or 0 if not needed yet
0 value first-free                       \ No lower number is free.
: record-place ( file -- address ) cells file-records + ;
: record-of ( file -- record | 0 ) record-place @ ;

16384 constant chain-count
0 value chains
structure
  cell: entry-next
  cell: entry-file
  cell: entry-pair                       \ an address in the area
end-structure entry-size
65536 constant entries-bytes             \ Memory for entries comes in pieces of this size.
0 value free-entries                     \ a chain, too
: more-entries ( -- )
  entries-bytes data-memory
  entries-bytes entry-size / 0 do
    free-entries over entry-next !  dup to free-entries  entry-size +
  loop drop ;
: new-index-entry ( -- entry )
  free-entries 0= if more-entries then  free-entries dup entry-next @ to free-entries ;

\ If a value is a whole number, its digits do not matter: "7" and "007" are the same.
: whole-number { text length | negative? n -- n true | false }
  length if text c@ [char] - = to negative? then
  negative? if text length 1 /string to length to text then
  length 1 19 within 0= if false exit then
  length 0 do
    text i + c@ [char] 0 -  dup 10 u< 0= if drop false exit then
    n 10 * + to n
  loop  negative? if n negate else n then true ;
: same-value? ( text length text length -- flag )
  2over whole-number if >r 2dup whole-number if >r 2drop 2drop r> r> = exit then r> drop then text= ;

\ Capital and small letters are the same everywhere.
max-attribute-name max-attribute-value + 1+ buffer: folded
: fold { text length place -- place } \ returns where the next text goes
  length 0 ?do text i + c@ capital place i + c! loop  place length + ;
: chain-of { name length value size | place -- chain }
  name length folded fold to place  0 place c!  1 +to place
  value size whole-number if place ! place cell+ else value size place fold then
  folded - folded swap checksum  chain-count 1- and cells chains + ;
: pair-chain ( pair -- chain ) dup pair-name rot pair-value chain-of ;

: add-entry-for { pair file | chain entry -- }
  pair pair-chain to chain  new-index-entry to entry
  chain @ entry entry-next !  file entry entry-file !  pair entry entry-pair !  entry chain ! ;
: drop-entry-for { pair file | link entry -- }
  pair pair-chain to link
  begin link @ entry-pair @ pair <> while link @ entry-next to link repeat
  link @ to entry  entry entry-next @ link !
  free-entries entry entry-next !  entry to free-entries ;
: each-pair-of { file xt | pair -- } \ xt: pair file --
  file record-of pairs-of to pair
  file record-of record-pairs w@ 0 ?do  pair file xt execute  pair next-pair to pair  loop ;
: add-entries  ( file -- ) ['] add-entry-for each-pair-of ;
: drop-entries ( file -- ) ['] drop-entry-for each-pair-of ;

: pair-is? { pair name length value size -- flag }
  pair pair-name name length text= if pair pair-value value size same-value? else false then ;
: file-named { name length | entry -- file | -1 }
  s" name" name length chain-of @ to entry
  begin entry while
    entry entry-pair @ s" name" name length pair-is? if entry entry-file @ exit then
    entry entry-next @ to entry
  repeat -1 ;
