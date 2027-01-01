\ Reading folders for file-list.fs, and the error if that fails

\ Errors go to the transcript, where the last one is now on line 1. Leaves out the
\ "error: " that it starts with.
: last-error ( -- text length ) 1 transcript 7 - 0 max swap 7 + swap ;

structure                                \ an entry
  cell: >fx-size
  cell: >fx-folder?
  256 bytes: >fx-name
end-structure fx-entry-size

\ These words fill memory with entries, and return how many these are. The memory is that of MEMORY: and grows.

0 value entries                          \ which memory it is
0 value entry-count
: add-entry ( name length size folder? -- )
  entry-count 1+ fx-entry-size * entries need-memory  entry-count fx-entry-size * +
  { name length size folder? entry }
  size entry >fx-size !  folder? entry >fx-folder? !
  name length 255 min entry >fx-name place-text
  1 +to entry-count ;
: read-folder ( folder length memory -- n )
  alone to entries  0 to entry-count  ['] add-entry each-file  entry-count ;
\ The files of the data disk that fit a query. They are sorted by their names, unless the query says something
\ else. Then the names only decide between files that are equal.
create name-query 256 allot
: read-found ( query length memory -- n )
  alone to entries  0 to entry-count
  200 min name-query place-text  s"  sort:name" name-query append-text
  name-query count ['] add-entry each-found  entry-count ;

: add-volume-entry { volume n -- } volume n disk-name  volume listed-sectors @ sector-bytes * true add-entry ;
: read-disks ( memory -- n ) \ the names of the disks, as if they were folders
  alone to entries  0 to entry-count
  data-drive 0< 0= if s" data" data-drive drive-size sector-bytes * true add-entry then
  ['] add-volume-entry each-volume  entry-count ;
