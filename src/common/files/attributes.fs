\ Attributes of files, for programs in the kernel and in processes. user/files/query.fs explains settings
\ and queries, such as "kind=text year>2020".

\ Takes the first name and value from an answer of the server.
: next-text { text length -- rest length text length }
  length 0> if text c@ length < else false then 0= abort" the attributes are damaged"
  text length text c@ 1+ /string  text count ;
: next-attribute ( text length -- rest length name length value length )
  next-text 2swap next-text { name size rest length value bytes }
  rest length name size value bytes ;
: ask-attributes ( name length -- text length ) 0 -rot files-attributes ask-files drop ;

\ The word must not use files or other servers, as with EACH-FILE.
: each-attribute ( name length xt -- ) \ xt: attribute length value length --
  alone { name length xt }
  name length ask-attributes  begin dup while next-attribute xt execute repeat 2drop ;

create found-value 256 allot
: attribute { attribute size name length -- value length true | false }
  name length ask-attributes
  begin dup while
    next-attribute found-value place-text
    attribute size text= if 2drop found-value count true exit then
  repeat 2drop false ;

create settings mail-size allot
: set-attributes ( settings length name length -- )
  alone { text size name length }
  size length + mail-size 8 - > abort" these are too many attributes at once"
  name settings length move  text settings length + size move
  length 1 settings length size + files-set ask-files 2drop drop ;

\ Runs a word for each file that fits a query, in the order that the query asks for. An empty query fits all files.
: each-found ( query length xt -- ) alone files-query each-entry ;       \ xt: name length size folder? --

export set-attributes attribute each-attribute each-found
