\ The files on our own disk. FILES.FS has the words that others use.
\
\ Sector 0 has the signature of the disk. Sectors 1 to 16 are the directory:
\ 128 entries of 64 bytes. The rest is for the files. Each occupies consecutive
\ sectors. A directory entry consists of:
\    0  length of the name in one byte, or 0 if the entry is free; then the name
\   48  first sector (32 bits)
\   52  size in bytes (32 bits)
\   56  checksum of the contents (32 bits)

wordlist file-words

512 constant sector-bytes
128 constant max-files
64 constant entry-size
47 constant max-name
17 constant first-data-sector
max-files entry-size * constant directory-bytes
directory-bytes buffer: directory

: entry        ( n -- entry ) entry-size * directory + ;
: entry-name   ( entry -- text length ) count ;
48 offset: entry-start
52 offset: entry-bytes
56 offset: entry-check
: sectors      ( bytes -- n ) sector-bytes 1- + sector-bytes / ;
: entry-end    ( entry -- sector )
  dup entry-start l@ swap entry-bytes l@ sectors + ;

\ Every operation starts by reading the directory, so that a failed one cannot
\ leave wrong information in memory.
: read-directory ( -- )
  disk-size 0= abort" there is no disk"
  directory directory-bytes 1 disk-read ;

0 value disk-changes                     \ to notice that there were some
\ Writes only the sector that contains the entry. A disk writes a sector either
\ completely or not at all, so losing power cannot damage the directory.
: write-entry ( entry -- )
  1 +to disk-changes
  directory - sector-bytes /             \ which sector of the directory
  dup sector-bytes * directory +  sector-bytes rot 1+ disk-write ;

: check-our-name ( name length -- name length )
  dup 1 max-name 1+ within 0= abort" a file needs a name of 1 to 47 characters" ;

: find-entry ( name length -- entry | 0 )
  max-files 0 do
    2dup i entry entry-name text= if 2drop i entry unloop exit then
  loop 2drop 0 ;

: free-entry ( -- entry )
  max-files 0 do i entry c@ 0= if i entry unloop exit then loop
  true abort" there are too many files" ;

\ Free space: try the first place, and move past any file that is in the way.
variable place-start  variable place-size

: in-the-way ( -- end | 0 )
  max-files 0 do
    i entry c@ if
      i entry entry-end place-start @ >
      i entry entry-start l@ place-start @ place-size @ + < and
      if i entry entry-end unloop exit then
    then
  loop 0 ;

: find-place ( sectors -- sector )
  place-size !  first-data-sector place-start !
  begin in-the-way ?dup while place-start ! repeat
  place-start @ place-size @ + disk-size > abort" the disk is full"
  place-start @ ;

\ A new version goes to a different place than the old one, which stays valid
\ until the directory entry is replaced.
0 value new-text  0 value new-bytes  0 value new-entry  0 value new-start
: our-write ( text length name length -- )
  check-our-name read-directory
  2dup find-entry ?dup 0= if free-entry then to new-entry
  2swap to new-bytes to new-text
  new-bytes 0< abort" a file cannot have a negative size"
  new-bytes sectors find-place to new-start
  new-text new-bytes new-start disk-write
  new-entry entry-size erase
  dup new-entry c!  new-entry 1+ swap move
  new-start new-entry entry-start l!
  new-bytes new-entry entry-bytes l!
  new-text new-bytes checksum new-entry entry-check l!
  new-entry write-entry ;

: existing ( name length -- entry )
  check-our-name read-directory
  find-entry dup 0= abort" there is no file of that name" ;

: our-exists? ( name length -- flag ) check-our-name read-directory find-entry 0<> ;
: our-stamp   ( name length -- n )
  check-our-name read-directory
  find-entry dup if entry-check l@ else drop -1 then ;

: file-pages ( bytes -- n ) 4095 + 4096 / 1 max ;
: file-memory ( bytes -- address )
  file-pages pages dup 0= abort" there is not enough memory" ;
: free-file ( text length -- ) file-pages free-pages ;

: our-read ( name length -- text length )
  existing dup entry-bytes l@                  \ entry bytes
  dup file-memory swap                         \ entry text bytes
  2dup 4 pick entry-start l@ disk-read
  2dup checksum 3 pick entry-check l@ <> if
    free-file true abort" the file is damaged"
  then rot drop ;

: our-delete ( name length -- )
  existing dup entry-size erase write-entry ;

