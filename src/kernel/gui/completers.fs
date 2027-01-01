\ Completers for the arguments of commands (completion.fs says how they work). Commands that are defined later have
\ theirs in their own files.

\ ---- Files. The name can begin with a disk and folders.

create offered-path max-path 1+ allot
: argument-folder ( -- path length ) argument drop  argument name-start ;
: offer-entry ( name length size folder? -- ) \ in that folder
  nip { name length folder? }
  argument-folder offered-path place-text
  offered-path c@ length + max-path < 0= if exit then
  name length offered-path append-text
  folder? if [char] / offered-path append-char then
  offered-path count folder? if offer-part else offer then ;
: offer-disk ( name length -- )
  offered-path place-text  [char] : offered-path append-char  offered-path count offer-part ;
: offer-volume ( volume n -- ) disk-name offer-disk ;
: offer-disks ( -- )
  data-drive 0< 0= if s" data" offer-disk then
  ['] offer-volume each-volume ;
: offer-files ( -- )
  argument-folder dup 0= if offer-disks then  ['] offer-entry each-file ;

' offer-files 1 completes load         ' offer-files 1 completes save
' offer-files 1 completes delete       ' offer-files 1 completes view
' offer-files 1 completes folder       ' offer-files 2 completes copy
' offer-files 1 completes attributes   ' offer-disks 1 completes allow-writing

\ After the file, SET has settings such as "kind=text". These attributes cannot be set.
names: fixed-attributes
0 s" size" fixed-attributes add-name  0 s" date" fixed-attributes add-name  0 s" time" fixed-attributes add-name
create offered-setting 256 allot
: offer-attribute ( attribute length value length -- )
  2drop  2dup fixed-attributes find-name if drop 2drop exit then
  254 min offered-setting place-text  [char] = offered-setting append-char
  offered-setting count offer-part ;
: offer-settings ( -- )
  argument-number if 0 earlier-argument ['] offer-attribute each-attribute else offer-files then ;
' offer-settings most-arguments completes set

\ ---- Earlier lines. This offers what was the same argument of a command with the same completer.

: offer-same ( text length n completer -- )
  word-completer @ line-completer word-completer @ =  swap argument-number = and
  if offer else 2drop then ;
: offer-earlier ( -- )
  line-completer 0= if exit then
  history-count history-size - 0 max { oldest | n }
  history-count to n
  begin n oldest > while
    -1 +to n
    n history-line ['] offer-same scan-line   \ N and the completer of the last argument
    over if swap token token-length 2swap offer-same else 2drop then
  repeat ;

\ Addresses of pages also come from earlier lines. What follows one is the name of a file.
: offer-addresses ( -- ) argument-number if offer-files else offer-earlier then ;

\ ---- The network. A kind of record can follow the name, or the next command.

: offer-kinds ( -- ) kinds-end kinds do i cell+ count offer kind-size +loop ;
: offer-hosts ( -- )
  offer-earlier  argument-number 0= if exit then
  offer-kinds  offered 0= if offer-words then ;
' offer-hosts 3 completes dig   ' offer-hosts 1 completes host   ' offer-hosts 1 completes ping

\ ---- Words

' offer-words 1 completes see     ' offer-words 1 completes '
' offer-words 1 completes help
' offer-words 1 completes [']     ' offer-words 1 completes postpone
' offer-wordlists 1 completes forget

export offer-files offer-disks offer-earlier offer-addresses
