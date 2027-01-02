\ The menu for the picture behind the windows. The pictures of the system are in a folder of its disk, and any other image can be
\ chosen with a dialog. The desktop shows the choice at once (kernel/gui/background.fs).

: pictures-folder ( -- text length ) s" UEFI-OS:backgrounds" ;
64 constant max-picture
16 max-picture table: picture-file       \ counted names
0 value picture-count
: note-picture { name length size folder? -- }
  folder?  length max-picture 1- >  or if exit then
  name length  picture-count ['] picture-file need-entry  place-text  1 +to picture-count ;
: find-pictures ( -- ) 0 to picture-count  pictures-folder ['] note-picture each-file ;

\ "UEFI-OS:backgrounds/mountain-lake.jpg" becomes "Mountain lake".
create picture-title max-path 1+ allot
: title-of { path length | at ended? -- text length } \ ENDED? is true after the ending has been removed.
  path length without-folder picture-title place-text
  picture-title c@ to at
  begin at 1 > while
    picture-title at + c@ dup [char] . = ended? 0= and if at 1- picture-title c!  true to ended? then
    [char] - = if bl picture-title at + c! then  -1 +to at
  repeat
  picture-title c@ if picture-title 1+ c@ capital picture-title 1+ c! then  picture-title count ;
create picture-path max-path 1+ allot
: path-of ( n -- path length )
  pictures-folder picture-path place-text  [char] / picture-path append-char
  picture-file count picture-path append-text  picture-path count ;

0 value picture-answer                   \ a word for the answer, which asks again after an error
: ask-picture ( question length -- ) s" Open|Cancel" true picture-answer ask-user ;
: picture-named ( name length choice -- flag )
  if 2drop true exit then
  2dup file-exists? if use-background else 2drop s" There is no such file. Show which image?" ask-picture then true ;
' picture-named to picture-answer
: other-picture ( -- ) busy? dup to had-to-wait  0= if s" Show which image?" ask-picture then ;

: background-items { | name length -- }
  background-file to length to name
  length 0= begin-choice s" None" add-line  line-text count s" " menu-item if s" " use-background then
  picture-count 0 ?do
    i path-of name length text= begin-choice  i path-of title-of add-line
    line-text count s" " menu-item if i path-of use-background then
  loop
  false begin-choice s" Other..." add-line  line-text count s" " menu-item if other-picture then ;
