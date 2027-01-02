\ The server for files: from processes, in several parts, and while something else writes. What the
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

\ Only the server knows the volumes. A process gets the same list as the kernel, and can find the disk of a name.
: count-volumes ( -- n ) volumes nip ;
: drive-of ( name length -- drive changeable? shared? ) volume-of dup listed-drive @ over listed-changeable? @ rot listed-shared? @ ;
: shared-there s" shared:some/file" drive-of ;
T{ 0 1 ' count-volumes in-user -> count-volumes }T
T{ 0 3 ' shared-there in-user -> shared-drive true true }T
T{ s" 1:" drive-of nip -> 0 false }T
T{ volumes drop listed-sectors @ s" 1:" volume-of listed-sectors @ = -> true }T
s" none:" volume-of
\ expect: error: there is no disk of that name
\ Nobody can make the server erase a data disk that is in use.
s" still here" s" kept" write-file
: format-again 0 s" " files-format ask-files 2drop drop ;
0 0 ' format-again in-user
\ expect: error: there is a data disk already
T{ s" kept" s" still here" reads? -> true }T
delete kept

\ Processes write, copy and delete files with the same words.
: change-there ( -- flag flag )
  s" from there" s" there" write-file  s" there" s" copied" copy-file  s" there" delete-file
  s" copied" s" from there" reads?  s" there" file-exists? ;
T{ 0 2 ' change-there in-user -> true false }T
T{ s" copied" s" from there" reads? -> true }T
: copy-again s" 2:kind.txt" s" copied" copy-file ;
0 0 ' copy-again in-user
\ expect: error: that file exists already
: change-first s" x" s" 1:x" write-file ;
0 0 ' change-first in-user
\ expect: error: that disk can only be read; see allow-writing

\ A file can be replaced only if it is still the one that was read, or created only if there is none.
s" copied" file-stamp constant old-stamp
s" new" s" copied" old-stamp write-over
s" newer" s" copied" old-stamp write-over
\ expect: error: that file was changed elsewhere
s" newer" s" copied" -1 write-over
\ expect: error: that file exists already
T{ s" copied" s" new" reads? -> true }T
delete copied

\ What is written also has to come from memory of whoever asks.
: ask-write ( address -- ) >r any-file 0 $21 10 r> 5 s" bad" files-write ask-files 2drop drop ;
here ask-write
\ expect: error: that memory is not shared
T{ s" bad" file-exists? -> false }T

\ Only this server can use disks. It cannot write to those that nobody has allowed either.
: read-myself here 512 0 0 drive-read ;
0 0 ' read-myself in-user
\ expect: error: this process is not a server
: write-myself here 512 0 shared-drive drive-write ;
0 0 ' write-myself in-user
\ expect: error: this process is not a server
\ A server that works for longer than the limit does not count as one that hangs while it uses a disk.
: work-long ( ms -- ) uptime + begin here 512 0 0 drive-read dup uptime < until drop ;
: tested-reply { text length code -- text length n }
  code 1000 = if here 512 0 0 drive-write then
  code 1001 = if 300 work-long 0 no-text exit then
  text length code file-reply ;
: run-tested ['] tested-reply serve-files ;
file-server stop-server  ' run-tested file-server server-main !
disk-changes constant changes-before
0 s" " 1000 ask-files
\ expect: error: cannot write to that disk
T{ disk-changes changes-before = -> true }T
100 to answer-patience
T{ 0 s" " 1001 ask-files nip nip -> 0 }T
5000 to answer-patience
file-server stop-server  ' run-file-server file-server server-main !
T{ s" 2:kind.txt" file-exists? -> true }T

\ If the server ends while it writes, the file has its old contents or the new ones, as if the power had
\ failed. Clusters can stay taken. tools/testing/check-disks.py looks for other damage on this disk.
allow-writing 4:
100000 constant cut-size
: write-cut ( char limit -- ) \ and ends the server after so many cycles
  { char limit | shared message }
  volumes 2drop                          \ It has started, and knows the volumes.
  cut-size file-pages file-server share-pages to shared  shared cut-size char fill
  any-file 0 $21 cut-size shared 5 s" 4:cut" files-write file-server post-with to message
  cycles limit + to limit  begin schedule-servers drop  cycles limit > until
  file-server stop-server  message forget-message  shared unshare-memory ;
: cut-char ( -- char ) \ or -1 if the file is a mixture or has another size
  s" 4:cut" read-file 2dup same? over cut-size = and >r over c@ >r free-file r> r> 0= if drop -1 then ;
0 value cut-short  0 value cut-late  0 value cut-wrong
: cut-all
  cut-size file-memory { text | whole-time }
  text cut-size 0 fill  text cut-size s" 4:cut" write-file
  \ Measured with a server that has just started, as that is what each of the others will be.
  file-server stop-server  volumes 2drop
  cycles text cut-size s" 4:cut" write-file cycles swap - to whole-time
  80 1 do
    cut-char  i  whole-time i i * * 1600 / write-cut  cut-char
    dup i = if 2drop 1 +to cut-late else = if 1 +to cut-short else 1 +to cut-wrong then then
  loop  text cut-size free-file ;
cut-all
T{ cut-wrong cut-short 0> cut-late 0> -> 0 true true }T
\ The disk can still be used.
T{ s" whole" s" 4:cut" write-file s" 4:cut" s" whole" reads? -> true }T
delete 4:cut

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
