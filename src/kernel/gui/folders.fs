\ Reading folders for common/ui/file-list.fs.

2000 constant fx-limit
structure                                \ an entry
  cell: >fx-size
  cell: >fx-folder?
  256 bytes: >fx-name
end-structure fx-entry-size

\ A process has services with the same names. They fill the memory at that address with up to FX-LIMIT
\ entries, and return how many these are.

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

: disk-name ( n -- text length ) \ and makes it the current volume
  dup volume!  volume-name c@ if drop volume-name count else 1+ n>text then ;
: read-disks ( address -- n ) \ the names of the disks, as if they were folders
  alone to entries  0 to entry-count  find-volumes
  volume-count 0 ?do
    i disk-name  volume-sectors @ sector-bytes * true add-entry
  loop entry-count ;

: entries-for { address xt | block -- n }
  fx-limit fx-entry-size * dup service-memory to block  block swap erase
  block xt execute
  block address 2 pick fx-entry-size * to-caller ;
: read-folder-for ( folder length address -- n ) >r borrow r> ['] read-folder entries-for ;
3 1 ' read-folder-for service-by read-folder
: read-disks-for ( address -- n ) ['] read-disks entries-for ;
1 1 ' read-disks-for service-by read-disks
