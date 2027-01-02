\ Files on all disks. These words are for everyone, in the kernel and in processes. The work is done by a server
\ (user/files/server.fs). CHANGES.FS has the words that change files.
\
\ In the kernel, they begin with ALONE, so that no other task changes a file in between.

\ Reading

: ask-files ( i*x n path length kind -- text length n ) file-server ask-with ;
\ The stamp changes when the contents of the file do, as any change of a file also changes its entry in the
\ folder.
: find-file? ( name length -- stamp size true | false )
  0 -rot files-find ask-files  dup 0< if 2drop drop false exit then
  nip swap @ swap true ;
: file-exists? ( name length -- flag ) find-file? dup if nip nip then ;
: file-stamp   ( name length -- n ) find-file? if drop else -1 then ;    \ -1 if there is no such file

\ These return false if the file was changed in the meantime. What was read is of no use then.
: read-parts { name length stamp text size shared | at part -- done? }
  begin at size < while
    size at - file-part min to part
    stamp at part shared 4 name length files-read ask-files nip nip if false exit then
    shared text at + part move  part +to at
  repeat true ;
: read-shared ( name length stamp text size -- done? )
  dup file-part min file-pages file-server share-pages { shared }
  shared ['] read-parts catch  shared unshare-memory
  dup if >r 2drop 2drop 2drop r> throw then drop ;
: read-once ( name length -- text length true | false )
  2dup find-file? 0= abort" there is no file of that name"
  dup file-memory { name length stamp size text }
  size 0= if text size true exit then
  name length stamp text size ['] read-shared catch
  dup if >r 2drop 2drop drop text size free-file r> throw then drop
  if text size true else text size free-file false then ;
\ Returns the contents in memory that FREE-FILE gives back.
: read-file ( name length -- text length )
  alone { name length }
  100 0 do name length read-once if exit then loop
  true abort" that file changes all the time" ;

\ Runs a word for everything in a folder. "1:" is the outermost folder of a disk, and an empty name
\ is the main disk. The word must not use files or other servers, as the list is in the answer.
: take-entries { text length xt | bytes -- }
  begin length 0> while
    text listed-name c@ 1+  0 listed-name + to bytes
    bytes length > abort" the list of the folder is damaged"
    text listed-name count  text listed-size @  text listed-folder? @  xt execute
    bytes +to text  bytes negate +to length
  repeat ;
: each-entry { text length xt kind | at next -- } \ KIND is a request that answers with a list.
  begin
    at 1 text length kind ask-files to next  xt take-entries
  next while
    next at > 0= abort" the list of the folder is damaged"  next to at
  repeat ;
: each-file ( folder length xt -- ) alone files-list each-entry ;   \ xt: name length size folder? --

\ Reads the name of a file from the source. One with blanks has to be in quotes.
: file-name ( "name" -- text length )
  parse-name dup if over c@ [char] " = if
    drop source drop - 1+ >in !  [char] " parse
  then then ;
: name-start ( path length -- offset ) \ of the name without its folder
  begin dup while
    1- 2dup + c@ dup [char] / = swap [char] : = or if nip 1+ exit then
  repeat nip ;
: without-folder ( path length -- name length )
  2dup name-start /string ;

\ The path of a copy in another folder
create new-path max-path 1+ allot
: in-folder ( path length folder length -- path length path length )
  dup max-path > abort" that name is too long"  new-path place-text
  2dup without-folder  dup new-path c@ + max-path > abort" that name is too long"
  new-path append-text  new-path count ;
: folder-name? ( text length -- flag ) \ ends like a folder, or is empty
  dup 0= if 2drop true exit then  last-char dup [char] : = swap [char] / = or ;
\ The order in lists, without regard to capitals
: name-before? { name1 length1 name2 length2 | one other -- flag }
  length1 length2 min 0 ?do
    name1 i + c@ capital to one  name2 i + c@ capital to other
    one other <> if one other < exit then
  loop length1 length2 < ;

export name-before?
export file-exists? read-file free-file each-file file-name
