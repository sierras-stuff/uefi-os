\ The command APPLICATIONS lists all applications with their commands, by their categories. It reads the application files
\ itself: those in the folder of the system, and those on the main disk.

default-words system-words internals file-words internals
part applications-command

structure
  cell: found-text  cell: found-length   \ the file
  max-path 1+ bytes: found-path
end-structure found-size
32 found-size table: nth-found  0 value found-count
: add-found ( path length -- ) \ The word that gets a list must not read files, so that comes later.
  found-count ['] nth-found need-entry found-path place-text  1 +to found-count ;

: app-file? ( name length -- flag ) dup 4 > if dup 4 - /string s" .app" text= else 2drop false then ;
\ The folder whose files are listed, and the folders with applications. Those are in a folder for each category.
create folder max-path 1+ allot  create new-path max-path 1+ allot
: note-file ( name length size folder? -- )
  nip if 2drop exit then
  2dup app-file? 0= if 2drop exit then
  folder count new-path place-text  new-path append-text  new-path count add-found ;
32 max-path 1+ table: nth-folder  0 value folder-count
: note-folder ( name length size folder? -- )
  nip 0= if 2drop exit then
  over c@ [char] . = if 2drop exit then
  folder-count ['] nth-folder need-entry >r
  folder count r@ place-text  r@ append-text  s" /" r> append-text  1 +to folder-count ;
: list-folder ( path length -- ) folder place-text  folder count ['] note-file each-file ;
: list-folders ( path length -- ) folder place-text  folder count ['] note-folder each-file ;
: find-files ( -- )
  s" forth/applications/" on-system list-folders
  folder-count { categories }
  categories 0 ?do i nth-folder count list-folders loop
  folder-count categories ?do i nth-folder count list-folder loop
  data-drive 0< shared-drive 0< and 0= if s" " list-folder then       \ the main disk, if there is one
  found-count 0 ?do i nth-found found-path count read-file i nth-found found-length !  i nth-found found-text ! loop ;

: line-of { n key length -- value length } n nth-found found-text @ n nth-found found-length @ key length value-of-key ;
: category-of ( n -- text length ) s" category:" line-of dup 0= if 2drop s" Programs" then ;
: .command ( value length -- ) next-name type space 2drop ;
: .application { n -- }
  n s" title:" line-of  2 spaces tuck type 16 swap - 1 max spaces
  n nth-found found-text @ n nth-found found-length @ s" command:" ['] .command each-value  cr ;
: .category { text length -- }
  text length type cr
  found-count 0 ?do i category-of text length text= if i .application then loop ;
\ The one that follows another one in the alphabet. The first one follows an empty text.
: next-category { text length | best size -- text length }
  0 to size
  found-count 0 ?do
    text length i category-of name-before?
    size if i category-of best size name-before? and then
    if i category-of to size to best then
  loop best size ;
: show-applications ( -- )
  cr find-files  s" " begin next-category dup while 2dup .category repeat 2drop ;

export show-applications
