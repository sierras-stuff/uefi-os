\ Every open text has a process of its own, in user mode. The words that work on the text run
\ there, and those for the commands and the desktop run in the kernel and call them with
\ IN-EDITOR. The variables of TEXT.FS that count are those of the process.
\
\ What the kernel knows about each is an editor: a word that draws the window, with this data.

 0 offset: >number                       \ its place in EDITORS
 8 offset: >process                      \ 0 if there is no text
16 offset: >frame                        \ like WINDOW: makes one
48 offset: >dialog-place
80 offset: >find-field                   \ like FIELD: makes one
168 offset: >replace-field
256 offset: >line-field
344 constant editor-size
60 constant find-size
: editor-process ( editor -- address ) >body >process ;
: text-focus     ( editor -- focus ) >body >frame ;
: find-focus     ( editor -- focus ) >body >find-field ;
: used? ( editor -- flag ) focus swap >body - editor-size u< ;   \ whether it gets the keys

0 value draw-editor-window               \ a word that gets the number
ed-rows line-height * constant ed-height
80 constant text-y                       \ the text is below a menu bar and a row of buttons
: ed-field, ( -- ) find-size , 0 , 0 , 64 allot ;
: editor: ( n "name" -- ) \ each window is a little higher and further left
  create dup , 0 ,
  -20 * dup 180 + , 190 + ,  ed-columns text-width 56 + , text-y ed-height + 72 + ,
  0 , 0 , 0 , 0 ,  ed-field, ed-field, ed-field,
  does> >number @ draw-editor-window execute ;
0 editor: editor-1  1 editor: editor-2  2 editor: editor-3  3 editor: editor-4
4 editor: editor-5  5 editor: editor-6  6 editor: editor-7  7 editor: editor-8
create editors
  ' editor-1 , ' editor-2 , ' editor-3 , ' editor-4 ,
  ' editor-5 , ' editor-6 , ' editor-7 , ' editor-8 ,
8 constant max-editors
: nth-editor ( n -- editor ) cells editors + @ ;

\ The one that commands are about: the last one that was used
0 value current-editor

\ To look at an editor from the prompt, its words can also run in the kernel, where they have
\ other variables. ED-HERE does that.
true value ed-separate

0 value ed-start                         \ "editor --" prepares the variables in a new process
: process-of ( editor -- process ) \ makes one if needed
  alone dup editor-process @ ?dup if nip exit then
  process >r  dup 1 0 ed-start r@ in-process  r@ swap editor-process !  r> ;
: in-editor ( i*x in out xt editor -- j*x )
  ed-separate if process-of in-process else drop nip nip execute then ;

\ Gives it a short text, such as a name.
: ed-mail ( text length editor -- address length )
  ed-separate if process-of mail else drop then ;
\ Copies a text that it has. FREE-FILE gives the copy back.
: ed-fetch ( address length editor -- text length )
  ed-separate if process-of from-process else drop keep-text then ;

\ In a service: which editor uses it, or 0
: caller-editor ( -- editor | 0 )
  caller if
    max-editors 0 do
      i nth-editor dup editor-process @ caller = if unloop exit then drop
    loop
  then 0 ;
