\ The data disk. It has no folders. Each file has a name and other attributes, by which it can be found.
\
\ The disk consists of blocks of 4096 bytes. The first one describes it. Then there are two areas for the
\ catalog, of which one is in use, and all other blocks are for the contents of files.
\
\ The catalog is a list of records. To change a file, a new record goes to the end, and the last one
\ about a file counts. A record has everything about it, so a change is complete when that record is on
\ the disk, and has not happened before. When the area is full, the records that still count go to the
\ other one. Its header is written last, and has a higher sequence number.
\
\ The area in use is also in memory. The other files here keep what follows from it: which blocks are free
\ (blocks.fs), and the files with a certain attribute (index.fs).

4096 constant block-bytes
: >blocks ( bytes -- n ) block-bytes 1- + block-bytes / ;

\ ---- Memory. All of it is given back when the catalog has to be read again.

structure
  cell: kept-memory                      \ or 0
  cell: kept-bytes
end-structure kept-size
32 kept-size table: nth-kept
: data-memory { bytes | place -- address } \ filled with zeros
  0 to place
  ['] nth-kept room-of 0 do i nth-kept kept-memory @ 0= if i nth-kept to place leave then loop
  place 0= if ['] nth-kept another-entry to place then
  bytes file-memory place kept-memory !  bytes place kept-bytes !
  place kept-memory @ bytes erase  place kept-memory @ ;
: drop-kept ( place -- ) dup kept-memory @ over kept-bytes @ free-file  0 swap kept-memory ! ;

\ ---- The description of the disk, and that of an area

structure
  3 +
  13 bytes: first-mark                   \ that drivers of disks look for
  l: first-version
  l: first-area-blocks                   \ of each of the two
  cell: first-blocks                     \ of the whole disk
  l: first-sum                           \ of all bytes before it
drop
structure
  8 bytes: area-mark
  cell: area-sequence
  cell: area-stamp                       \ higher than those of all files at that time
  l: area-sum
drop
sector-bytes buffer: a-sector

0 value disk-blocks  0 value area-blocks
0 value area                             \ in memory
0 value area-number                      \ 0 or 1
0 value sequence
0 value next-stamp
0 value log-end                          \ where the next record goes
false value data-ready
-1 value marked-length                   \ of the last query, or -1 after a change; see query.fs
: drop-catalog ( -- )
  false to data-ready  -1 to marked-length
  ['] nth-kept room-of 0 do i nth-kept dup kept-memory @ if drop-kept else drop then loop ;
: area-bytes ( -- n ) area-blocks block-bytes * ;
: contents-start ( -- block ) area-blocks 2* 1+ ;
: area-sector ( n -- sector ) area-blocks * 1+ block-bytes * sector-bytes / ;
: bad-data ( -- ) true abort" the catalog of the data disk is damaged" ;

: read-first-block ( -- )
  a-sector sector-bytes 0 data-drive drive-read
  a-sector first-sum l@ a-sector dup first-sum over - checksum <> if bad-data then
  a-sector first-version l@ 1 <> abort" the data disk has a format of a later version"
  a-sector first-blocks @ to disk-blocks  a-sector first-area-blocks l@ to area-blocks
  disk-blocks 4 data-drive drive-size sector-bytes * block-bytes / 1+ within 0=
  area-blocks 2 65536 within 0= or if bad-data then
  contents-start disk-blocks >= if bad-data then ;
: read-area-header { n -- sequence | -1 }
  a-sector sector-bytes n area-sector data-drive drive-read
  a-sector area-mark 8 s" CATALOG " text=
  a-sector area-sum l@ a-sector dup area-sum over - checksum = and
  if a-sector area-sequence @ else -1 then ;
: write-area-header { n -- }
  a-sector sector-bytes erase
  s" CATALOG " a-sector area-mark swap move
  sequence a-sector area-sequence !  next-stamp a-sector area-stamp !
  a-sector dup area-sum over - checksum a-sector area-sum l!
  a-sector sector-bytes n area-sector data-drive drive-write  data-drive drive-flush ;

\ What makes an empty data disk of a place that has only zeros where the catalog goes. The first block is
\ written last, as the disk counts as a data disk from then on.
: write-first-block ( -- )
  a-sector sector-bytes erase
  s" UEFIOSDB" a-sector first-mark swap move  1 a-sector first-version l!
  disk-blocks a-sector first-blocks !  area-blocks a-sector first-area-blocks l!
  a-sector dup first-sum over - checksum a-sector first-sum l!
  a-sector sector-bytes 0 data-drive drive-write  data-drive drive-flush ;
: area-size-for ( blocks -- blocks ) 256 / 64 max 1024 min ;
: write-empty ( -- ) 1 to sequence  1 to next-stamp  0 write-area-header  write-first-block ;

\ ---- Records

structure
  l: record-sum                          \ of all bytes after it
  l: record-length                       \ a multiple of 8
  l: record-file                         \ the number of the file
  w: record-kind
  w: record-places                       \ how many pieces the contents have
  cell: record-size                      \ of the contents
  cell: record-stamp                     \ another number whenever the contents have changed
  l: record-date                         \ 20261229
  l: record-time                         \ 235959
  w: record-pairs                        \ how many attributes
  2 +
  l: record-sequence                     \ the lower half of that of the area
end-structure record-header
\ Then come the places, each with the first block and how many, and the attributes. One is a name and a
\ value, with the length in front of each. The first attribute is the name of the file.
1 constant kind-file  2 constant kind-deleted
2000 constant max-places  1900 constant max-pairs-bytes
31 constant max-attribute-name  255 constant max-attribute-value
max-places 8 * max-pairs-bytes + record-header + 8 + constant max-record

: place-of ( n record -- address ) record-header + swap 8 * + ;
: pairs-of ( record -- address ) dup record-places w@ swap place-of ;
: pair-name  ( pair -- text length ) count ;
: pair-value ( pair -- text length ) count + count ;
: next-pair  ( pair -- pair ) pair-value + ;

\ A new record is put together here.
max-record buffer: new-record
0 value record-end                       \ how many bytes it has so far
: begin-record ( kind file -- )
  new-record record-header erase  record-header to record-end
  new-record record-file l!  new-record record-kind w! ;
: add-bytes ( address length -- ) tuck new-record record-end + swap move  +to record-end ;
: add-place { start count | place -- }
  new-record record-places w@ max-places = abort" the free space of the data disk is in too many pieces"
  new-record record-end + to place  start place l!  count place 4 + l!  8 +to record-end
  new-record record-places w@ 1+ new-record record-places w! ;
create one-byte 0 c,  create zero-byte 0 c,
: add-counted ( text length -- ) dup one-byte c!  one-byte 1 add-bytes  add-bytes ;
: add-pair { name length value size -- }
  record-end new-record pairs-of new-record - - length + size + 2 + max-pairs-bytes >
  abort" the attributes of a file have too many characters"
  name length add-counted  value size add-counted
  new-record record-pairs w@ 1+ new-record record-pairs w! ;

: seal ( record -- ) \ makes it valid in the area with the current sequence number
  sequence over record-sequence l!
  dup record-length over record-length l@ 4 - checksum swap record-sum l! ;
: sealed? { record room | length -- flag }
  room record-header < if false exit then
  record record-length l@ to length
  length record-header max-record 1+ within  length 7 and 0= and  length room > 0= and 0= if false exit then
  record record-sequence l@ sequence $ffffffff and =
  if record record-length length 4 - checksum record record-sum l@ = else false then ;

\ Writes a part of the area, which is in memory already.
: write-area { from end n | first -- }
  from sector-bytes / to first
  area first sector-bytes * +  end sectors first - sector-bytes *
  n area-sector first +  data-drive drive-write  data-drive drive-flush ;
