\ Finding an editor. One whose process is broken never counts, and neither does the one that has asked, because its
\ process waits for the answer.

: other-process? ( editor -- flag ) editor-process @ dup 0<> swap caller <> and ;

: editor-is? { word editor -- flag } \ what this word returns there
  editor other-process? 0= if false exit then
  0 1 word editor ['] in-editor catch if 2drop 2drop false then ;
: free-editor ( -- editor )
  max-editors 0 do
    i nth-editor  dup editor-process @ 0= if unloop exit then drop
  loop true abort" too many texts are open; close one" ;
\ An empty text without a name, or a new one
: unused-editor ( -- editor )
  max-editors 0 do
    ['] ed-unused? i nth-editor editor-is? if i nth-editor unloop exit then
  loop free-editor ;

: ed-named? ( name length -- flag ) ed-name count text= ;
: named? { name length editor -- flag }
  editor other-process? 0= if false exit then
  name length editor ed-mail 2 1 ['] ed-named? editor in-editor ;
: named-editor { name length -- editor | 0 }
  max-editors 0 do
    name length i nth-editor ['] named? catch if drop 2drop false then
    if i nth-editor exit then
  loop 0 ;
: open-elsewhere? ( name length -- flag ) borrow named-editor 0<> ;
2 1 ' open-elsewhere? service-by open-elsewhere?
