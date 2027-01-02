\ The pictures for the background. Those of the system are in a folder of its disk, and any other image can be chosen with a
\ dialog. The desktop shows the choice at once (kernel/gui/background.fs).

: pictures-folder ( -- text length ) s" backgrounds" on-system ;
64 constant max-picture
16 max-picture table: picture-file       \ counted names
0 value picture-count
: note-picture { name length size folder? -- }
  folder?  length max-picture 1- >  or if exit then
  name length  picture-count ['] picture-file need-entry  place-text  1 +to picture-count ;
\ Without the folder, there is a message in the Forth window, and the other settings still work.
create system-folder max-path 1+ allot  0 system-folder c!
: list-pictures ( -- ) pictures-folder 2dup system-folder place-text  ['] note-picture each-file ;
: find-pictures ( -- ) 0 to picture-count  ['] list-pictures catch drop ;

\ "mountain-lake" becomes "Mountain lake".
create title-buffer max-path 1+ allot
: readable ( text length -- text length )
  title-buffer place-text
  title-buffer count bounds ?do i c@ [char] - = if bl i c! then loop
  title-buffer c@ if title-buffer 1+ c@ capital title-buffer 1+ c! then  title-buffer count ;
: title-of ( path length -- text length ) \ without the folder and the ending
  without-folder { name length }
  length 1 max 1 ?do name length i - + c@ [char] . = if name length i - readable unloop exit then loop
  name length readable ;
create picture-path max-path 1+ allot
: path-of ( n -- path length )
  system-folder count picture-path place-text  [char] / picture-path append-char
  picture-file count picture-path append-text  picture-path count ;

\ The list: none, those of the system, and the current one if it is another
: current-picture { | name length -- n }
  background-file to length to name
  length 0= if 0 exit then
  picture-count 0 ?do i path-of name length text= if i 1+ unloop exit then loop  picture-count 1+ ;
: line-count ( -- n ) picture-count current-picture max 1+ ;
: picture-line ( n -- text length )
  dup 0= if drop s" None" exit then
  dup picture-count > if drop background-file title-of else 1- path-of title-of then ;
: use-line ( n -- )
  dup 0= if drop s" " use-background exit then
  dup picture-count > if drop else 1- path-of use-background then ;

0 value picture-answer                   \ a word for the answer, which asks again after an error
: ask-picture ( question length -- ) s" Open|Cancel" true picture-answer ask-user ;
: picture-named ( name length choice -- flag )
  if 2drop true exit then
  2dup file-exists? if use-background else 2drop s" There is no such file. Show which image?" ask-picture then true ;
' picture-named to picture-answer
: other-picture ( -- ) busy? dup to had-to-wait  0= if s" Show which image?" ask-picture then ;
