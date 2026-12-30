\ Lists of names, each with a value: registers and instructions for the assembler, and tags for the
\ page viewer. They are not in the dictionary, where they could hide words.
\
\   names: colours
\   $ff0000 s" red" colours add-name
\   s" red" colours find-name if ... then

: names: ( "name" -- ) create 0 , ;      \ the address of the last one
structure
  cell: node-link
  cell: node-value
  c: node-name
drop

: add-name ( value name length list -- )
  align here { value name length list node -- }
  list @ ,  value ,  here length 1+ allot  name length rot place-text  align
  node list ! ;
: find-name { name length list -- value true | false }
  list @ begin to list  list while
    name length list node-name count text= if list node-value @ true exit then
    list node-link @
  repeat false ;

public names: add-name find-name node-link node-value node-name
