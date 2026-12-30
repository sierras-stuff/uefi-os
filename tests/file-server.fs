\ The server that reads files: from processes, in several parts, and while something else writes. What the
\ kernel and the server check about each other is here, too. files.fs and fat.fs test the reading itself.
new
look-inside net-words internals system-words internals
\ Runs a word in a new process, as an older one would not know it.
: in-user ( i*x in out xt -- j*x )
  process >r r@ ['] in-process catch  r> end-process throw ;
: sum-of ( name length -- checksum size ) read-file 2dup checksum -rot dup >r free-file r> ;

\ A process gets the same as the kernel. A file of more than two parts that is no round number
file-part 2 * 12345 + constant large-size
large-size file-memory constant large
: fill-large large-size 0 do i 7 * i 8 rshift xor large i + c! loop ; fill-large
large large-size s" large" write-file
large large-size checksum constant large-sum
: sum-large s" large" sum-of ;
T{ sum-large -> large-sum large-size }T
T{ 0 2 ' sum-large in-user -> large-sum large-size }T
\ From a disk where the clusters of the file are in no order
: sum-other s" 3:big.bin" sum-of ;
T{ 0 2 ' sum-other in-user sum-other rot = -rot = and -> true }T
large large-size free-file
delete large

\ The words for folders and names work there, too.
variable counted  0 counted !
: count-it ( name length size folder? -- ) 2drop 2drop 1 counted +! ;
: count-there s" 2:many files" ['] count-it each-file counted @ ;
T{ 0 1 ' count-there in-user counted @ -> 150 0 }T
: ask-there
  s" 2:kind.txt" file-exists? s" 2:absent" file-exists? s" 2:absent" file-stamp s" 2:x" can-change? ;
T{ 0 4 ' ask-there in-user -> true false -1 s" 2:x" can-change? }T
\ Errors arrive where the file was wanted.
: no-such-file s" 2:absent" ['] read-file catch nip nip ;
T{ 0 1 ' no-such-file in-user -> -1 }T
\ expect: error: there is no file of that name

\ The server remembers a folder and a part of the table, and notices when a disk has changed.
: reads? ( name length text length -- flag )
  2swap read-file 2dup >r >r text= r> r> free-file ;
s" one" s" note" write-file
T{ s" note" s" one" reads? -> true }T
s" two" s" note" write-file
T{ s" note" s" two" reads? s" note" file-stamp s" note" file-stamp = -> true true }T
delete note
T{ s" note" file-exists? -> false }T
T{ disk-changes s" x" s" note" write-file disk-changes < s" note" file-exists? -> true true }T

\ A file is written again and again while a process reads it. It gets the old one or the new one, and
\ never a mixture. If there was a change between two parts, READ-FILE begins again.
100000 constant mixed-size
mixed-size file-memory constant mixed
: write-mixed ( char -- ) mixed mixed-size rot fill  mixed mixed-size s" mixed" write-file ;
: same? { text length -- flag } text length text c@ count-char length = ;
: read-mixed ( ms -- good wrong )
  uptime + { end } 0 0 begin
    s" mixed" read-file 2dup same? >r free-file r> if swap 1+ swap else 1+ then
  end uptime < until ;
0 write-mixed
process constant reader
: run-both ( ms -- ) uptime + begin schedule-here dup uptime < until drop ;
: write-meanwhile ( -- n ) \ with pauses of different lengths
  0 begin reader process-state @ while 1+ dup 255 and write-mixed dup 31 and run-both repeat ;
: mix 700 1 2 ['] read-mixed reader start-in-process  write-meanwhile  reader finish-process ;
mix constant wrong-ones constant good-ones constant times-written
T{ wrong-ones good-ones 10 > times-written 10 > -> 0 true true }T
reader end-process  mixed mixed-size free-file
delete mixed

\ If it has ended, it is started again.
file-server stop-server
T{ s" note" s" x" reads? file-server server-process @ alive? -> true true }T
delete note

\ What it is asked for is checked. An address has to be in memory that whoever asks shares with it.
: ask-part ( stamp offset bytes address -- n ) 4 s" 2:kind.txt" files-read ask-files nip nip ;
s" 2:kind.txt" file-stamp constant kind-stamp
kind-stamp 0 10 here ask-part
\ expect: error: that memory is not shared
0 value elsewhere
1 network-server share-pages to elsewhere
kind-stamp 0 10 elsewhere ask-part
\ expect: error: that memory is not shared
elsewhere unshare-memory
1 file-server share-pages to elsewhere
kind-stamp 0 10 elsewhere 4090 + ask-part
\ expect: error: that memory is not shared
: ask-as-other ( stamp address -- ) >r 0 10 r> ask-part drop ;
kind-stamp elsewhere 2 0 ' ask-as-other in-user
\ expect: error: that memory is not shared
T{ kind-stamp 0 10 elsewhere ask-part elsewhere 10 s" This is FA" text= -> 0 true }T
kind-stamp 0 1000 elsewhere ask-part
\ expect: error: that is not a part of the file
kind-stamp 1 5 elsewhere ask-part
\ expect: error: a part of a file has to begin with a cluster
T{ kind-stamp 1+ 0 5 elsewhere ask-part -> 1 }T
elsewhere unshare-memory
7 1 s" 2:" files-list ask-files
\ expect: error: that is no place in a folder
0 s" 2:" 99 ask-files
\ expect: error: the server for files knows no such request

\ Only this server can read disks, and it cannot write to them.
: read-myself here 512 0 0 drive-read ;
0 0 ' read-myself in-user
\ expect: error: this process is not a server
: tested-reply { text length code -- text length n }
  code 1000 = if here 512 0 shared-drive drive-write then  text length code file-reply ;
: run-tested ['] tested-reply serve-messages ;
file-server stop-server  ' run-tested file-server server-main !
disk-changes constant changes-before
0 s" " 1000 ask-files
\ expect some error
T{ disk-changes changes-before = -> true }T
file-server stop-server  ' run-file-server file-server server-main !
T{ s" 2:kind.txt" file-exists? -> true }T

\ The kernel does not trust its list of a folder.
create bad-list 40 allot  bad-list 40 erase  200 bad-list listed-name c!
bad-list 40 ' count-it take-entries
\ expect: error: the list of the folder is damaged
bad-list 5 ' count-it take-entries
\ expect: error: the list of the folder is damaged

\ A task with little room left on its kernel stack does not begin to work for a server.
: nested ( n -- ) dup if 1- s" nested" evaluate exit then drop s" 2:kind.txt" file-exists? drop ;
100000 nested
\ expect: error: kernel stack overflow
T{ s" 2:kind.txt" file-exists? -> true }T
