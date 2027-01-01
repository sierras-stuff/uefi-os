\ Changing files, in the kernel and in processes. The server does all of it in one request, so nobody sees
\ a file that is only half written.

\ The driver of the clock answers each message with one number, which has six bits for each part except the year
\ at the top. Files are what the system needs the time for, so this word is here.
: time&date ( -- seconds minutes hours day month year )
  clock-driver 0= abort" this computer has no clock"
  0 0 0 clock-driver ask-server nip nip
  5 0 do dup 63 and swap 6 rshift loop  2000 + ;
\ The same as a disk stores it
: fat-time ( -- time date )
  time&date { seconds minutes hours day month year }
  hours 11 lshift  minutes 5 lshift or  seconds 2/ or
  year 1980 - 9 lshift  month 5 lshift or  day or ;
\ The clock has a server, too, which the one for files does not ask, as it must not wait. Without a
\ clock, it is the first day that a disk can store.
-28 constant ctrl-c-code                 \ see errors.c
: time-now ( -- time date )
  ['] fat-time catch  dup ctrl-c-code = if throw then  if 0 $21 then ;

\ The last item says what must be there before: ANY-FILE, or what FILE-STAMP returns, which is -1 for a new
\ file.
: ask-to-write { name size expected length shared -- }
  expected time-now length shared 5 name size files-write ask-files 2drop drop ;
: write-over ( text length name length expected -- )
  alone { text length name size expected | shared }
  length if
    length 4095 + 4096 / file-server share-pages to shared
    text shared length move
  then
  name size expected length shared ['] ask-to-write catch
  shared if shared unshare-memory then  throw ;
: write-file  ( text length name length -- ) any-file write-over ;
: delete-file ( name length -- ) 0 -rot files-delete ask-files 2drop drop ;

: copy-file ( from length to length -- )
  alone check-writable
  2dup file-exists? abort" that file exists already"
  2swap read-file { target size text length }
  text length target size -1 ['] write-over catch  text length free-file  throw ;

\ For the kernel, before it turns the computer off: waits for files that processes are writing.
: finish-files ( -- )
  file-server server-process @ alive? if 0 s" " files-wait ask-files 2drop drop then ;

export time&date write-file delete-file copy-file
