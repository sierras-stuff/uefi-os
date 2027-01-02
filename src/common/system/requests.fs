\ Messages to servers that consist of numbers, 8 bytes each, and a text after them. The code of the message
\ says what is wanted. Each server has a list of its codes, such as common/net/requests.fs.

create request-buffer mail-size allot    \ one for all tasks, so it is sent at once
: make-request ( i*x n text length -- text length ) \ with N numbers and a text
  alone { n text length | size }
  n cells length + to size
  size mail-size > abort" that text is too long"
  text request-buffer n cells + length move
  begin n while  -1 +to n  n cells request-buffer + !  repeat
  request-buffer size ;
: post-with ( i*x n text length kind server -- message ) alone >r >r make-request r> r> true post-message ;
\ For a process, asking and waiting is one service, which is faster (kernel/system/direct.fs).
: ask-with ( i*x n text length kind server -- text length code ) 
  user-mode c@ if >r >r make-request r> r> ask-server else post-with await-answer then ;

\ How a server reads them
0 value request  0 value request-length
: begin-request ( text length -- ) to request-length to request ;
: number ( n -- value ) \ the nth one in the request
  dup 1+ cells request-length > abort" that request is too short"  cells request + @ ;
: data-after ( n -- text length ) \ what follows after n numbers
  dup if dup 1- number drop then  request request-length rot cells /string ;
: no-text ( n -- text length n ) request 0 rot ;     \ an answer that is only a number
