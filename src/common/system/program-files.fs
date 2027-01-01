\ Description files. Each has lines such as "title: Clock", and describes an application (user/ui/app-files.fs), a driver
\ (kernel/system/drivers.fs) or a library. In all of them, these lines name the program:
\
\   uses:     a library that the program needs
\   load:     a file with the program
\
\ There can be several of both. The file of the library http is libraries/http/http.lib. A library can also have this line:
\
\   words:    its wordlist. The library is not loaded if the process has this list already
\
\ The assembler needs that, because the system has loaded it for itself.
\
\ The program is loaded in the process that runs it (user/system/programs.fs), and nowhere else. The files of the system are in its folder
\ forth, and the names after LOAD: are then those in that folder. Others are on the main disk, where the names of
\ libraries end with ".lib".

: trim ( text length -- text length ) \ without blanks around it
  begin dup if over c@ bl <= else false then while 1 /string repeat
  begin dup if 2dup last-char bl <= else false then while 1- repeat ;

\ Runs a word for each line that begins with this key: "value length --"
: each-value { text length key size xt | line line-length -- }
  begin length while
    text length 10 split to line-length to line  to length to text
    line-length size < 0= if
      line size key size text= if line line-length size /string trim xt execute then
    then
  repeat ;
0 value found-value  0 value found-length
: note-value ( value length -- ) found-length 0= if to found-length to found-value else 2drop then ;
: value-of-key ( text length key length -- value length ) \ the first one, or an empty text
  0 to found-length  ['] note-value each-value  found-value found-length ;

\ ---- The words that a program gets. Its process has a copy of the dictionary, where the user may have defined
\ words with the same names as others that the program uses. So it only keeps what was there at an earlier time: for drivers
\ when they started first, and for applications when the system was complete. user/system/programs.fs loads the program.

structure
  cell: noted-list                       \ 0 after the last one
  cell: noted-word                       \ the newest word in it
end-structure noted-size
64 noted-size table: words-for-drivers
64 noted-size table: words-for-applications
: note-words { noted | list n -- } \ NOTED is one of these tables.
  0 to n  0 to list
  begin list next-wordlist to list
    list  n noted need-entry noted-list !
  list while
    list @  n noted execute noted-word !  1 +to n
  repeat ;
: noted-place { list noted | n -- address | 0 } \ Like the list itself, this leads to its words, but only to those of that time.
  0 to n
  begin n noted execute dup noted-list @ while
    dup noted-list @ list = if noted-word exit then  drop 1 +to n
  repeat drop 0 ;
: noted-newest ( list noted -- word | 0 ) noted-place dup if @ then ;

export trim
