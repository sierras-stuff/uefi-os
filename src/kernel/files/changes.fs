\ Changing files. These words are for everyone. They begin with ALONE, as other tasks use the same
\ variables.

: write-file   ( text length name length -- ) alone note-time check-writable fat-path fat-write ;
: delete-file  ( name length -- ) alone check-writable fat-path fat-delete ;

0 value copy-text  0 value copy-bytes
: copy-file ( from length to length -- )
  alone check-writable
  2dup file-exists? abort" that file exists already"
  2swap read-file to copy-bytes to copy-text
  copy-text copy-bytes 2swap ['] write-file catch
  dup if nip nip nip nip then
  copy-text copy-bytes free-file throw ;

\ Allows changes to a disk until the system restarts. The user has to ask for this, because an
\ unknown disk can belong to another system.
: allow-writing ( "name" -- )
  alone file-name  2dup [char] : scan nip 0= abort" there is no disk of that name"
  fat-path 2drop  volume-drive @ allow-drive ;

\ Without a second name, or if that is only a folder, the copy has the same as the file.
: copy ( "from" "to" -- )
  file-name file-name 2dup folder-name? if in-folder then copy-file ;

\ The same for processes. They can use all files, like any word.
: write-file-for ( text length name length -- ) borrow 2swap borrow 2swap write-file ;
4 0 ' write-file-for service-by write-file
: copy-file-for ( from length to length -- ) borrow 2swap borrow 2swap copy-file ;
4 0 ' copy-file-for service-by copy-file
