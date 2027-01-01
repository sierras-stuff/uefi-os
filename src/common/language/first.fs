: (set-flag)      this-task 72 + @ dup claim-wordlist @ 36 + dup l@ rot or swap l!  1 this-task 88 + +! ;
: immediate     1 (set-flag) ;
: compile-only  2 (set-flag) ;
: first-only    128 (set-flag) ;
: parse         0 swap sp@ 8 + (parse) swap ;
: (             41 parse 2drop ; immediate

( The first file in Forth, which the kernel reads when it starts. words/ has only what cannot be
  written in Forth, or would be too slow, and the C files find and define words. So there are no
  comments before the lines above, no jumps before IF, and no constants before CONSTANT. The
  numbers so far are places in struct task, struct wordlist and struct word. See internal.h.

  SP@ is the address of the last item. That is how (PARSE can return a length: it writes it into
  the 0 that PARSE has put on the stack. )

( While compiling, [ and ] go back to running words for a moment. There, a comma puts something
  into the definition. The number that (LITERAL has to give comes after it. )

: [             0 this-task 64 + ! ; immediate
: ]             1 this-task 64 + ! ;
: literal       ( n -- ) (literal) [ ' (literal) , ] , , ; immediate compile-only
: here          ( -- address ) this-task 72 + @ 8 + @ ;

( Jumps. A forward one leaves the address of its target on the stack for a later word to fill
  in, and a loop leaves its start. )

: if            [ ' 0branch ] literal , here 0 , ; immediate compile-only
: then          here swap ! ; immediate compile-only

( Compiles a word, or for one that is not immediate, code that compiles it. )
: postpone      ( "name" -- )
  ' dup 36 + l@ 1 and 0= if
    [ ' literal , ] [ ' compile, ] literal
  then , ; immediate compile-only

: else          postpone branch here 0 , swap here swap ! ; immediate compile-only
: begin         here ; immediate compile-only
: again         postpone branch , ; immediate compile-only
: until         postpone 0branch , ; immediate compile-only
: while         postpone if swap ; immediate compile-only
: repeat        postpone again postpone then ; immediate compile-only

( Reading a name also takes the character after it. If that was the line end, the comment is
  empty and already over: skipping to a line end would lose the next line. )
: \             ( -- )
  this-task 48 + @ 1 -  dup this-task 40 + @ u< if       ( a program can set >IN to any number )
    this-task 32 + @ + c@ 10 = if exit then 0
  then drop  10 parse 2drop ; immediate

\ Functions and variables of the kernel. It has a list of those that Forth may use, with their names
\ (see NAME in words/macros.asm).

: parse-name    ( "name" -- text length ) 0 sp@ (parse-name) swap ;
: kernel'       ( "name" -- address )
  parse-name (kernel-names)
  begin dup while                        \ text length, and link, address, text, length in the list
    >r  2dup r@ 16 + @ r@ 24 + @ text= if 2drop r> 8 + @ exit then  r> @
  repeat drop
  s" is not in the kernel" error-about ;
: [kernel']     ( "name" -- ) kernel' postpone literal ; immediate compile-only

\ Each of these defines a word that runs a function in C, which takes that many items from the
\ stack. Its result is nothing, a number, or true or false:
\
\     1 procedure: allot allot
\     2 function: map-device map_device
\     2 test: (pages-in-use?) pages_in_use

: procedure:    ( inputs "name" "function" -- ) [kernel'] run_procedure (create) kernel' , , first-only ;
: function:     ( inputs "name" "function" -- ) [kernel'] run_function (create) kernel' , , first-only ;
: test:         ( inputs "name" "function" -- ) [kernel'] run_test (create) kernel' , , first-only ;

\ Other processors can run Forth, too (see kernel/drivers/processors.fs). FIRST-ONLY, like IMMEDIATE, is
\ for a word that they cannot run, because it uses what belongs to the first one, such as the task
\ or a device. That includes nearly all C functions. This is for those that work anywhere.
: any-processor ( -- ) this-task 72 + @ @ 36 + dup l@ 127 and swap l! ;

\ A function in C can only take 0 or 1 where it expects a bool.
: >bool         ( flag -- 0 | 1 ) 0= 1 + ;

\ The other kinds of words. words/interpreter.asm has the code that runs for them.

: create        ( "name" -- ) [kernel'] run_created (create) ;
: constant      ( n "name" -- ) [kernel'] run_constant (create) , ;
: variable      ( "name" -- ) create 0 , ;
\ For parts of structures (see core.fs)
: offset:       ( n "name" -- ) [kernel'] run_offset (create) , ;
: part-of:      ( n address "name" -- ) [kernel'] run_part (create) swap , , ;
: (table:)      ( n size "name" -- ) [kernel'] run_table (create) , , ;

\ Variables that each task has for itself. See struct task in internal.h.

: (task-part:)    ( offset "name" -- ) [kernel'] task part-of: first-only ;
 24 (task-part:) (stack-base)
 32 (task-part:) (source-text)
 40 (task-part:) (source-length)
 48 (task-part:) >in
 56 (task-part:) base
 64 (task-part:) state
 80 (task-part:) (error-place-variable)
 88 (task-part:) definition-changes
104 (task-part:) leaves                    \ of DO and LEAVE
112 (task-part:) loading                   \ whether a file is running
184 (task-part:) defining                  \ whether it is between : and ;
192 (task-part:) (locals-names)            \ what { has read in this definition
200 (task-part:) number-buffer             \ for numbers.fs
: source        ( -- text length ) (source-text) @ (source-length) @ ;
: error-place   ( -- address ) (error-place-variable) @ ;
: depth         ( -- n ) sp@ (stack-base) @ swap - 8 / ;

\ The dictionary, and its wordlists. Most of that is in common/language/wordlists.fs.

1 procedure: allot allot
0 procedure: align align_here
: current-wordlist ( -- wordlist ) this-task 72 + @ ;
: newest        ( -- word ) current-wordlist @ ;
: unused        ( -- n ) current-wordlist 16 + @ here - ;
: c,            ( char -- ) here 1 allot c! ;
: >body         ( word -- address ) 40 + ;
: recurse       newest , ; immediate compile-only
3 function: create-word create           \ name length machine-code -- word
0 procedure: end-wordlist end_wordlist
1 function: next-wordlist next_wordlist  \ goes through all. 0 is the start and the end

\ Words in C that work with the stacks themselves

: c-word:       ( "name" "function" -- ) [kernel'] run_c (create) kernel' newest 16 + ! first-only ;
c-word: { w_locals  immediate compile-only
c-word: find-local w_find_local
c-word: enter-wordlist w_enter_wordlist  \ wordlist --
c-word: start-code w_start_code
c-word: finish-code w_finish_code
c-word: evaluate w_evaluate
c-word: catch w_catch
c-word: throw w_throw  any-processor
c-word: error w_error  any-processor

\ Errors

\ Reports one if the flag is true.
: abort"        ( flag "text" -- )
  postpone if postpone s" postpone error postpone then ; immediate compile-only
: abort         ( -- ) -1 throw ;

\ What the files in the kernel need. The rest is in common/language/functions.fs.

0 function: uptime uptime_ms  any-processor
1 function: pages pages_alloc
2 procedure: (free-pages) pages_free
2 test: (pages-in-use?) pages_in_use
: free-pages    ( address n -- )
  2dup (pages-in-use?) 0= abort" those pages are not allocated"  (free-pages) ;
2 function: map-device map_device        \ address size -- address
1 procedure: emit console_put
2 procedure: type print
: cr            ( -- ) 10 emit ;

