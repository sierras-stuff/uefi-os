\ The program, and the text prompt.
\
\ The program is every line entered at a prompt that defined something. SAVE writes it to a
\ file. Lines of a definition count only once that is finished. THROW, in errors.c, takes
\ those back that do not.

256 4096 * constant program-size
program-size 4096 / pages constant program-start
false value line-is-in-program           \ LOAD has already added it

: program-text  ( -- text length ) program-start program-finished @ ;
: clear-program ( -- ) 0 program-length !  0 program-finished ! ;
: extend-program ( text length -- ) \ which is only what the user enters in the first task
  this-task first-task <> if 2drop exit then
  dup 0 program-size program-length @ - 1+ within 0=
  abort" the program is too long to be saved"
  tuck  program-start program-length @ + swap move  program-length +! ;
: add-to-program ( text length -- ) extend-program  true to line-is-in-program ;

\ Runs a line from a prompt, and adds it to the program if it belongs there.
create end-of-line 10 c, align
: interpret-line ( text length -- )
  this-task first-task <> if evaluate exit then
  definition-changes @  state @ { text length changes inside? }
  false to line-is-in-program
  text length evaluate                   \ on the stack is only what the line uses
  state @ inside? or  definition-changes @ changes <> or  line-is-in-program 0= and if
    text length extend-program  end-of-line 1 extend-program
  then
  state @ 0= if program-length @ program-finished ! then
  \ The line may itself have been run by one that did not define anything.
  changes definition-changes !  true to line-is-in-program ;

\ forth.c starts this, and again after each error that nothing caught.
256 constant max-typed
max-typed buffer: typed-line
: (prompt) ( -- )
  begin
    typed-line dup max-typed accept
    remember-line-order
    interpret-line
    state @ if ."  compiled" else ."  ok" then cr
  again ;

\ SAVE has to keep the line with this, although it defines nothing.
: part-of-program ( -- ) 1 definition-changes +! ;
\ Whether a word is a new version of another one: loading a program again defines all of its words again.
: replaces? { new old -- flag }
  new old = if true exit then
  old current-wordlist link-to 0= if false exit then
  new word-name old word-name text= ;

export part-of-program replaces? program-text clear-program add-to-program interpret-line (prompt)
