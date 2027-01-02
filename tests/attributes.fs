\ Attributes of files on the data disk, and finding files by them. data.fs tests the disk itself.
new
look-inside system-words internals
\ Lets other tests leave files there without a change of the results: the queries here are for "set=t1".
s" one" s" data:t-one" write-file
s" two" s" data:t-two" write-file
s" three" s" data:t three" write-file
set data:t-one set=t1 kind=text author="Ann Lee" year=2026
set data:t-two set=t1 kind=mail year=2019
set "data:t three" set=t1 kind=TEXT year=100

\ They are shown in the order in which they came. A value can have blanks.
: .name ( name length size folder? -- ) 2drop type ." ;" ;
: found ( query length -- ) cr ." found: " ['] .name each-found ;
: look-for ( "query" -- ) 10 parse found ;       \ for those with quotes
: .pair ( attribute length value length -- )
  2over s" date" text= >r 2over s" time" text= r> or if 2drop 2drop else 2swap type ." =" type ." ;" then ;
: shown ( name length -- ) cr ['] .pair each-attribute ;
s" data:t-one" shown
\ expect: name=t-one;size=3;set=t1;kind=text;author=Ann Lee;year=2026; ok
s" data:T-TWO" shown
\ expect: name=t-two;size=3;set=t1;kind=mail;year=2019; ok
attributes data:t-two
\ expect: kind        mail
\ Files on FAT disks have only the first four.
s" 2:kind.txt" shown
\ expect: name=KIND.TXT;size=15; ok

\ For programs: one attribute
T{ s" author" s" data:t-one" attribute rot rot s" Ann Lee" text= -> true true }T
T{ s" author" s" data:t-two" attribute -> false }T
T{ s" SIZE" s" data:t-one" attribute rot rot s" 3" text= -> true true }T
s" kind" s" data:absent" attribute
\ expect: error: there is no file of that name

\ Queries: all terms have to be true. Capital letters make no difference.
s" set=t1" found
\ expect: found: t-one;t-two;t three; ok
s" set=t1 kind=text" found
\ expect: found: t-one;t three; ok
s" KIND=Text year>2020 set=t1" found
\ expect: found: t-one; ok
s" set=t1 kind=text kind=mail" found
\ expect: found:  ok
s" set=t1 author~lee" found
\ expect: found: t-one; ok
s" set=t1 author~" found
\ expect: found: t-one; ok
look-for set=t1 author="ann lee"
\ expect: found: t-one; ok
\ A word without an operator is a part of the name.
s" set=t1 t-" found
\ expect: found: t-one;t-two; ok
look-for "T THREE" set=t1
\ expect: found: t three; ok

\ Numbers are compared as numbers, and other values as texts.
s" set=t1 year<1000" found
\ expect: found: t three; ok
s" set=t1 year=0100" found
\ expect: found: t three; ok
s" set=t1 year>=2019 year<=2026" found
\ expect: found: t-one;t-two; ok
s" set=t1 kind<n" found
\ expect: found: t-two; ok
s" set=t1 kind>=text" found
\ expect: found: t-one;t three; ok
s" set=t1 size=3" found
\ expect: found: t-one;t-two; ok
s" set=t1 date>20000101 date<20000101" found
\ expect: found:  ok
T{ s" -5" s" 3" compare-values 0< s" 10" s" 9" compare-values 0> s" 10" s" 9x" compare-values 0< -> true true true }T
T{ s" 7" s" 007" same-value? s" 7" s" 7x" same-value? s" -" s" -" same-value? -> true false true }T
T{ s" -12" whole-number s" 1-2" whole-number s" " whole-number s" 1234567890123456789" whole-number -> -12 true false false false }T

\ A file without the attribute has no value, so it has another one, but none that is larger or smaller.
s" set=t1 author=" found
\ expect: found: t-two;t three; ok
look-for set=t1 author<>"Ann Lee"
\ expect: found: t-two;t three; ok
s" set=t1 author<>" found
\ expect: found: t-one; ok
s" set=t1 author<x" found
\ expect: found: t-one; ok
s" set=t1 nothing>1" found
\ expect: found:  ok

\ OR divides a query into groups, and all terms of one group have to be true. In quotes, it is a part of a name.
s" set=t1 year=2026 or set=t1 kind=mail" found
\ expect: found: t-one;t-two; ok
s" set=t1 year>2000 OR kind=nothing or set=t1 size=5" found
\ expect: found: t-one;t-two;t three; ok
s" kind=nothing or kind=nobody" found
\ expect: found:  ok
look-for set=t1 "or"
\ expect: found:  ok
s" set=t1 or" found
\ expect: error: there has to be a term on both sides of or
s" or set=t1" found
\ expect: error: there has to be a term on both sides of or
s" set=t1 or or set=t2" found
\ expect: error: there has to be a term on both sides of or

\ Sorting: numbers come first, then texts, and files without the attribute last, even in the reverse order.
\ Files with the same value stay in the order in which they came, or are sorted by the next attribute.
s" set=t1 sort:year" found
\ expect: found: t three;t-two;t-one; ok
s" reverse:year set=t1" found
\ expect: found: t-one;t-two;t three; ok
s" set=t1 sort:kind" found
\ expect: found: t-two;t-one;t three; ok
s" set=t1 sort:kind reverse:name" found
\ expect: found: t-two;t-one;t three; ok
s" set=t1 sort:kind sort:year" found
\ expect: found: t-two;t three;t-one; ok
s" set=t1 reverse:kind sort:name" found
\ expect: found: t three;t-one;t-two; ok
s" set=t1 sort:author" found
\ expect: found: t-one;t-two;t three; ok
s" set=t1 reverse:author" found
\ expect: found: t-one;t-two;t three; ok
s" set=t1 reverse:size sort:name" found
\ expect: found: t three;t-one;t-two; ok
s" set=t1 kind=mail or set=t1 kind=text sort:year" found
\ expect: found: t three;t-two;t-one; ok
set data:t-two year=9b
s" set=t1 sort:year" found
\ expect: found: t three;t-one;t-two; ok
s" set=t1 reverse:year" found
\ expect: found: t-two;t-one;t three; ok
set data:t-two year=2019
s" set=t1 sort:" found
\ expect: error: the attribute to sort by is missing, as in sort:year
s" set=t1 sort:year>3" found
\ expect: error: the attribute to sort by is missing, as in sort:year
s" set=t1 sort:a sort:b sort:c sort:d sort:e sort:f sort:g sort:h sort:i sort:year" found
\ expect: found: t three;t-two;t-one; ok
look-for set=t1 author="Ann
\ expect: error: a value has no quote at its end
\ These have no meaning in a setting.
set data:t-one kind=text or year=1
\ expect: error: a setting needs an equals sign, as in kind=text
set data:t-one kind=text sort:year
\ expect: error: a setting needs an equals sign, as in kind=text

\ An empty value removes an attribute. If one is there twice, the last one counts.
set data:t-one author= year=1 year=2 pages=10
s" data:t-one" shown
\ expect: name=t-one;size=3;set=t1;kind=text;year=2;pages=10; ok
s" set=t1 year=2026" found
\ expect: found:  ok
s" set=t1 year=2" found
\ expect: found: t-one; ok
\ A file can get another name, which must be free.
set data:t-one name=t-four
s" set=t1 name=t-one" found
\ expect: found:  ok
s" set=t1 name=t-four" found
\ expect: found: t-four; ok
T{ s" data:t-one" file-exists? s" data:t-four" file-exists? -> false true }T
set data:t-four name=T-Two
\ expect: error: that file exists already
set data:t-four name=T-FOUR
s" data:t-four" shown
\ expect: name=T-FOUR;size=3;set=t1;kind=text;year=2;pages=10; ok
set data:t-four name=a/b
\ expect: error: a name on the data disk cannot have a slash, a colon or a quote
set data:t-four name=
\ expect: error: a file needs a name

\ An error leaves everything as it was.
set data:t-four kind=other size=5
\ expect: error: that attribute cannot be set
set data:t-four kind=other what
\ expect: error: a setting needs an equals sign, as in kind=text
set data:t-four kind>other
\ expect: error: a setting needs an equals sign, as in kind=text
set data:t-four
\ expect: error: there is nothing to set; write a setting as in kind=text
set data:absent kind=text
\ expect: error: there is no file of that name
set 2:kind.txt kind=text
\ expect: error: only files on the data disk can have attributes of their own
set data:t-four a="b"c=d
\ expect: error: a blank is missing between two attributes
set data:t-four an-attribute-with-a-very-long-name=1
\ expect: error: the name of an attribute is too long
s" data:t-four" shown
\ expect: name=T-FOUR;size=3;set=t1;kind=text;year=2;pages=10; ok

\ New contents leave the attributes as they are, and new attributes the contents and the stamp. A copy has none.
s" data:t-four" file-stamp constant old-stamp
set data:t-four year=3
T{ s" data:t-four" file-stamp old-stamp = -> true }T
s" longer" s" data:t-four" write-file
s" data:t-four" shown
\ expect: name=T-FOUR;size=6;set=t1;kind=text;year=3;pages=10; ok
view data:t-four
\ expect: longer ok
copy data:t-four data:t-five
s" data:t-five" shown
\ expect: name=t-five;size=6; ok
delete data:t-five

\ There is a limit for all attributes together, and one for each.
create long-value 300 allot  long-value 300 char v fill
create a-setting 300 allot
: set-long ( n length -- ) \ an attribute with a name of one letter
  { n length } s" x=" a-setting place-text  n [char] a + a-setting 1+ c!
  long-value length a-setting count + swap move  a-setting 1+ length 2 + s" data:t-two" set-attributes ;
0 255 set-long
T{ s" a" s" data:t-two" attribute rot drop -> 255 true }T
0 256 set-long
\ expect: error: the value of an attribute is too long
: set-seven 7 0 do i 255 set-long loop ;
set-seven
7 255 set-long
\ expect: error: the attributes of a file have too many characters
T{ s" g" s" data:t-two" attribute rot drop s" h" s" data:t-two" attribute -> 255 true false }T
\ All of them fit in one answer.
variable counted
: count-pair 2drop 2drop 1 counted +! ;
T{ 0 counted ! s" data:t-two" ' count-pair each-attribute counted @ -> 14 }T
set data:t-two a= b= c= d= e= f= g=

\ The same in a process
: set-there s" kind=there" s" data:t-two" set-attributes ;
0 value there-count
: count-there 2drop 2drop 1 +to there-count ;
: find-there 0 to there-count s" kind=there" ['] count-there each-found there-count ;
process constant user
T{ 0 0 ' set-there user in-process s" kind" s" data:t-two" attribute rot rot s" there" text= -> true true }T
T{ 0 1 ' find-there user in-process -> 1 }T
user end-process

\ Many files need several answers, with the index and without. The results are the same after the server has
\ read the catalog again.
create name-buffer 40 allot
: nth-name ( n -- name length ) s" data:t-many-" name-buffer place-text n>text name-buffer append-text name-buffer count ;
create setting-buffer 40 allot
: nth-setting ( n -- text length ) \ "part=0" to "part=2"
  s" set=t2 part=" setting-buffer place-text 3 mod n>text setting-buffer append-text setting-buffer count ;
: make-many 300 0 do s" x" i nth-name write-file  i nth-setting i nth-name set-attributes loop ;
make-many
: count-file 2drop 2drop 1 counted +! ;
: how-many ( query length -- n ) 0 counted ! ['] count-file each-found counted @ ;
: results s" set=t2" how-many s" part=1 set=t2" how-many s" set~t2 part<>1" how-many s" set~t2 part>0 t-many-1" how-many ;
T{ results -> 300 100 200 75 }T
\ OR finds no file twice, whether all groups can use the index or only one of them can.
T{ s" set=t2 part=0 or set=t2 part=1 or part=1" how-many s" set=t2 part=0 or set~t2 part>0" how-many -> 200 300 }T
\ A sorted list that needs several answers is still in order: first by the part, and then by the name.
0 value in-order  0 value last-part  create last-name 40 allot
: number-in ( name length -- n ) s" t-many-" nip /string whole-number drop ;
: check-order { name length size folder? | n part -- }
  name length number-in to n  n 3 mod to part
  part last-part < if 1 +to in-order then      \ each time that the part gets smaller
  part last-part = if name length last-name count compare-texts 0> if 1 +to in-order then then
  part to last-part  name length last-name place-text  1 counted +! ;
: order-of ( query length -- changes files )
  0 to in-order  5 to last-part  0 last-name c!  0 counted !  ['] check-order each-found  in-order counted @ ;
T{ s" set=t2 reverse:part reverse:name" order-of -> 3 300 }T
T{ s" set=t2 reverse:part reverse:name part<9" order-of -> 3 300 }T
file-server stop-server
T{ results -> 300 100 200 75 }T
: delete-many 300 0 do i nth-name delete-file loop ;
delete-many
T{ results -> 0 0 0 0 }T

\ What a process sends is checked.
20 1 s" data:x" files-set ask-files
\ expect: error: that request is too short
-1 1 s" data:x" files-set ask-files
\ expect: error: that request is too short
T{ -5 1 s" set=t1 t-two" files-query ask-files nip nip 1000000 1 s" set=t1" files-query ask-files nip nip -> 0 0 }T
\ The kernel checks the answer.
create bad-answer 5 c, char a c,
bad-answer 2 next-attribute
\ expect: error: the attributes are damaged
set data:t-four name=t-one
delete data:t-two
delete "data:t three"
