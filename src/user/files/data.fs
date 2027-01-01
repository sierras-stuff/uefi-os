\ Reading and changing the data disk. A change is complete with its record in the catalog, so this order is
\ safe at any point: first the contents go to free blocks, then the record is written, and only then the
\ old blocks are free.

\ ---- Reading the catalog

: check-record { record | room pair -- } \ of a file, before anything uses its numbers
  record record-length l@ record-header - record record-places w@ 8 * - to room
  room 0< if bad-data then
  record pairs-of to pair
  record record-pairs w@ 0 ?do
    room 2 < if bad-data then  pair c@ 2 + negate +to room
    room 0< if bad-data then   pair pair-value nip negate +to room
    room 0< if bad-data then   pair next-pair to pair
  loop
  record record-pairs w@ 0= if bad-data then
  record pairs-of pair-name s" name" text= 0= if bad-data then ;
0 value counted-blocks
: count-blocks ( start count -- ) +to counted-blocks drop ;
: add-file { file | record -- }
  file record-of to record
  record check-record
  record ['] take-blocks each-place
  0 to counted-blocks  record ['] count-blocks each-place
  record record-size @ >blocks counted-blocks <> if bad-data then
  record pairs-of pair-value file-named -1 <> if bad-data then
  file add-entries  1 +to file-count ;

\ If a record is not complete, that can be the last change, which did not get to its end. More of them after
\ it mean that something else is wrong.
: check-end ( -- )
  log-end max-record + area-bytes min  log-end ?do
    area i + area-bytes i - sealed? if bad-data then
  8 +loop ;
: read-records { | record -- }
  block-bytes to log-end
  begin area log-end + area-bytes log-end - sealed? while
    area log-end + to record
    record record-file l@ max-files >= if bad-data then
    record record-kind w@ kind-file = if record else 0 then record record-file l@ record-place !
    record record-stamp @ 1+ next-stamp max to next-stamp
    record record-length l@ +to log-end
  repeat check-end ;
: skip-taken ( -- ) begin first-free record-of while 1 +to first-free repeat ;

: read-catalog { | first second -- }
  drop-catalog
  data-drive 0< abort" there is no data disk"  data-drive gone? abort" the data disk was removed"
  read-first-block
  0 read-area-header to first  1 read-area-header to second
  first second max to sequence  sequence 0< if bad-data then
  first second < 1 and to area-number
  area-number read-area-header drop  a-sector area-stamp @ to next-stamp
  area-bytes data-memory to area
  area area-bytes area-number area-sector data-drive drive-read
  area-bytes record-header / to max-files
  max-files 1+ cells data-memory to file-records \ The last one stays 0.
  max-files data-memory to candidates  0 to matches
  disk-blocks data-memory to block-map  contents-start to next-block
  chain-count cells data-memory to chains  0 to free-entries
  read-records
  0 to file-count  0 to first-free
  max-files 0 do i record-of if i add-file then loop
  skip-taken  true to data-ready ;
: open-data ( -- ) data-ready 0= if read-catalog then ;

\ ---- Writing records

\ When an area is full, the records that count go to the other one, together with the new one.
: next-record ( file -- record | 0 ) \ after the change
  dup new-record record-file l@ = if
    drop new-record record-kind w@ kind-file = if new-record else 0 then exit
  then record-of ;
: change-area { | room place record -- }
  area-bytes block-bytes - to room
  max-files 0 do i next-record ?dup if record-length l@ negate +to room then loop
  room 0< abort" the catalog of the data disk is full"
  false to data-ready  1 +to sequence                  \ The next request reads the catalog again.
  area-bytes data-memory to place  block-bytes to log-end
  max-files 0 do
    i next-record to record
    record if
      record place log-end + record record-length l@ move  place log-end + seal
      record record-length l@ +to log-end
    then
  loop
  \ All of the area is written, so that no old record can follow the last one.
  place to area  0 area-bytes 1 area-number - write-area
  1 area-number - write-area-header ;

: use-record { | file record -- } \ the one at LOG-END
  -1 to marked-length
  area log-end + to record  record record-file l@ to file
  file record-of if
    file drop-entries  file record-of ['] release-blocks each-place  -1 +to file-count
    file first-free min to first-free
  then
  record record-kind w@ kind-file = if record else 0 then file record-place !
  file record-of if
    record ['] take-blocks each-place  file add-entries  1 +to file-count
  then skip-taken ;
: commit-record { | length -- } \ the new one
  begin record-end 7 and while zero-byte 1 add-bytes repeat
  record-end to length  length new-record record-length l!
  log-end length + area-bytes > if change-area exit then
  false to data-ready                    \ until all of it has worked
  new-record seal  new-record area log-end + length move
  log-end log-end length + area-number write-area
  use-record  length +to log-end  true to data-ready ;

\ ---- Files. A name comes without "data:" here.

: data-find ( name length -- record | 0 ) open-data file-named dup 0< if drop 0 else record-of then ;
: check-data-name { name length -- }
  length 0= abort" a file needs a name"
  length max-attribute-value > abort" that name is too long"
  length 0 do
    name i + c@ dup printable? 0=  over [char] / = or  over [char] : = or  swap [char] " = or
    abort" a name on the data disk cannot have a slash, a colon or a quote"
  loop ;
: copy-pairs ( record -- )
  { record } record record-pairs w@ new-record record-pairs w!
  record pairs-of  dup record record-pairs w@ 0 ?do next-pair loop  over - add-bytes ;
: new-stamp ( -- n ) next-stamp dup 1+ to next-stamp ;

: data-write { text length name size time date | old file -- }
  name size check-data-name
  name size data-find to old
  old if old record-file l@ else first-free then to file
  file max-files = abort" the catalog of the data disk is full"
  kind-file file begin-record
  length >blocks find-places
  length new-record record-size !  new-stamp new-record record-stamp !
  date new-record record-date l!  time new-record record-time l!
  old if old copy-pairs else s" name" name size add-pair then
  text length 0 new-record ['] drive-write move-contents  data-drive drive-flush
  commit-record ;
: data-delete ( name length -- )
  data-find dup 0= abort" there is no file of that name"
  kind-deleted swap record-file l@ begin-record
  new-stamp new-record record-stamp !  commit-record ;
