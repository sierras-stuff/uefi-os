\ Reading folders for file-list.fs

2000 constant fx-limit
structure                                \ an entry
  cell: >fx-size
  cell: >fx-folder?
  256 bytes: >fx-name
end-structure fx-entry-size

\ These words fill the memory at an address with up to FX-LIMIT entries, and return how many these are.

0 value entries                          \ where they go
0 value entry-count
: add-entry ( name length size folder? -- ) \ those that do not fit are left out
  entry-count fx-limit = if 2drop 2drop exit then
  entry-count fx-entry-size * entries +  { name length size folder? entry }
  size entry >fx-size !  folder? entry >fx-folder? !
  name length 255 min entry >fx-name place-text
  1 +to entry-count ;
: read-folder ( folder length address -- n )
  alone to entries  0 to entry-count  ['] add-entry each-file  entry-count ;
\ The files of the data disk that fit a query. They are sorted by their names, unless the query says something
\ else. Then the names only decide between files that are equal.
create name-query 256 allot
: read-found ( query length address -- n )
  alone to entries  0 to entry-count
  200 min name-query place-text  s"  sort:name" name-query append-text
  name-query count ['] add-entry each-found  entry-count ;

: disk-name ( n -- text length ) \ and makes it the current volume
  dup volume!  volume-name c@ if drop volume-name count else 1+ n>text then ;
: read-disks ( address -- n ) \ the names of the disks, as if they were folders
  alone to entries  0 to entry-count  find-volumes
  data-drive 0< 0= if s" data" data-drive drive-size sector-bytes * true add-entry then
  volume-count 0 ?do
    i disk-name  volume-sectors @ sector-bytes * true add-entry
  loop entry-count ;
