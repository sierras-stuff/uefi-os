\ Running the text. It does not become part of the program that SAVE writes, because it has its
\ own file.
\
\ It runs in the kernel, in the first task, like commands in the Forth window, as that is where
\ its definitions have to be. For that, the kernel gets a copy of the text.

0 value run-editor                       \ whose text runs
: in-run-editor ( i*x in out xt -- j*x ) run-editor in-editor ;
0 value run-text  0 value run-length
: fetch-text ( -- )
  0 2 ['] ed-contents in-run-editor run-editor ed-fetch to run-length to run-text ;
: ed-evaluate ( -- )
  run-text run-length evaluate
  state @ abort" the last definition is not finished" ;
: error-offset ( -- n ) error-place run-text - ;
: type-name ( -- )
  0 2 ['] ed-file in-run-editor run-editor ed-fetch 2dup type free-file ;
: ed-say ( text length -- ) run-editor ed-mail 2 0 ['] say in-run-editor ;

: ed-job ( -- )
  state @ if s" first finish the definition in the Forth window" ed-say exit then
  ." running " type-name cr
  s" running; Ctrl-C stops it" ed-say
  fetch-text
  loading @ >r true loading !
  ['] ed-evaluate catch
  r> loading !
  if
    error-offset 1 0 ['] show-error in-run-editor  0 0 ['] say-error in-run-editor
  else
    0 transcript nip if cr then s" finished" ed-say
  then
  run-text run-length free-file
  \ What was typed in the editor is not for the Forth window.
  begin passed-key 0= until ;
: runs-text? ( editor -- flag ) run-editor =  job @ ['] ed-job = and ;
\ The process asks for these two.
: ed-running? ( -- flag ) caller-editor runs-text? ;
0 1 service ed-running?
: start-text ( -- ) caller-editor to run-editor  ['] ed-job job ! ;
0 0 service start-text
