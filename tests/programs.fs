\ Saving what was defined at the prompt as a file, and loading it again.
\ What becomes of it after a restart is tested in restart.fs.
new
save nothing
\ expect: error: there is no program to save

\ The file gets the lines that define something, and only those. The mistake and the line that only
\ uses a word are left out.
variable apples
5 apples !
: basket ( -- n )
  \ a comment
  apples @ 2 *
  ;
: wrong 1
  nonsense6 ;
\ expect: error: nonsense6 is not defined
2 basket . drop
: now! 7 ;
immediate
code apple-tree ( -- n )
  mov rax, [apples]
  dpush rax
  ret
end-code
T{ apple-tree -> 5 }T
T{ basket -> 10 }T
save fruit

\ This compares the file with what it should be, both without the ends of lines.
create copy 1000 allot
: expected s" variable apples: basket ( -- n )  \ a comment  apples @ 2 *  ;: now! 7 ;immediatecode apple-tree ( -- n )  mov rax, [apples]  dpush rax  retend-code" ;
: without-newlines 0 -rot over + swap ?do i c@ 10 <> if i c@ over copy + c! 1+ then loop copy swap ;
T{ s" fruit" read-file 2dup without-newlines expected text= -rot free-file -> true }T
new

\ SAVE does not overwrite a program that is not the loaded one.
: other ;
save fruit
\ expect: error: that file exists already; load or delete it first

\ A loaded program can grow. SAVE without a name writes it to its file.
new
load fruit
: more basket 1+ ;
save
T{ 5 apples ! more -> 11 }T
T{ program-text nip s" fruit" read-file dup -rot free-file = -> true }T
new
load fruit
T{ 5 apples ! more -> 11 }T
delete fruit
new

\ A length that makes no sense
here -5 add-to-program
\ expect: error: a text cannot have a negative length
