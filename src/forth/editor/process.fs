\ The editor runs in a process of its own, in user mode. The words that work on its text run
\ there, and those for the commands and the desktop run in the kernel and call them with
\ IN-EDITOR. The variables of TEXT.FS that count are those of the process.

0 value ed-process                       \ 0 until the editor is used
\ To look at the editor from the prompt, its words can also run in the kernel, where they
\ have other variables. Use ED-INIT first.
true value ed-separate

0 value ed-start                         \ a word that prepares its variables
: editor ( -- process )
  alone ed-process ?dup if exit then
  process dup >r  0 0 ed-start r@ in-process  r> dup to ed-process drop ;
: in-editor ( i*x in out xt -- j*x )
  ed-separate if editor in-process else nip nip execute then ;

\ Gives it a short text, such as a name.
: ed-mail ( text length -- address length ) ed-separate if editor mail then ;
\ Copies a text that it has. FREE-FILE gives the copy back.
: ed-fetch ( address length -- text length )
  ed-separate if editor from-process else keep-text then ;
