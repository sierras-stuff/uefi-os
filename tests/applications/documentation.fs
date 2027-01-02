\ The documentation and the lessons on the disk of the system, as the page viewer shows them: each page, each link, the examples and
\ the folded solutions. The HTML itself is tested in web.fs.
include libraries/binary/binary.fs
include libraries/deflate/deflate.fs
include libraries/images/main.fs
include libraries/crypto/main.fs
include libraries/certificates/main.fs
include libraries/tls/main.fs
include libraries/crypto/main.fs
include libraries/certificates/main.fs
include libraries/tls/main.fs
include libraries/http/main.fs
include libraries/selection/main.fs
include applications/internet/web/main.fs
default-words
look-inside image-words internals file-words internals ui-words internals gui-words internals http-words internals selection-words internals page-words internals
begin-web  70 to columns  10 to web-rows

\ All pages, without those with source code
100 max-path 1+ table: page-name
0 value page-count
create page-folder 32 allot
: note-page { name length size folder? | entry -- }
  folder? name length page-name? 0= or if exit then
  page-count ['] page-name need-entry to entry
  page-folder count entry place-text  name length entry append-text  1 +to page-count ;
: note-pages ( folder length -- ) 2dup page-folder place-text  ['] note-page each-file ;
s" UEFI-OS:doc/" note-pages s" UEFI-OS:doc/words/" note-pages s" UEFI-OS:learn/" note-pages
T{ page-count 60 > -> true }T
: try-page ( name length -- ) false to going-back  set-address read-target kind-of-file show-page ;
: each-page { xt -- } page-count 0 ?do i page-name count try-page xt execute loop ;

\ Each one has a title, a menu and a text, and no character without a picture in the font.
variable poor-pages  0 poor-pages !
: strange? ( code -- flag ) dup 255 > if similar-to s" ?" text= else drop false then ;
: has-strange? ( -- flag ) page-start page-length bounds to source to source-end begin source source-end < while next-code strange? if true exit then repeat false ;
: check-page ( -- )
  web-title c@ 0=  line-count 20 <  or  link-count 20 <  or  has-strange? or if cr web-url field-text type 1 poor-pages +! then ;
T{ ' check-page each-page poor-pages @ -> 0 }T

\ Each link leads to a file that is there. Many pages have the same links, and each file is only looked for once.
names: known-files
variable bad-links  0 bad-links !  variable good-links  0 good-links !
: bad-link ( n -- ) cr web-url field-text type space link-address type 1 bad-links +! ;
: check-link { n -- }
  n web-link link-kind @ to-page <> if exit then
  n link-address 2dup on-server? >r s" mailto:" starts? r> or if exit then
  web-url field-text web-base set-field  n link-address follow-address
  web-target field-text known-files find-name if drop exit then
  web-target field-text file-exists? if 1 good-links +!  true web-target field-text known-files add-name else n bad-link then ;
: check-links ( -- ) link-count 1+ 1 ?do i check-link loop ;
T{ ' check-links each-page bad-links @ good-links @ 400 > -> 0 true }T
: lands? ( address length -- flag ) try-page place-line 0< 0= ;
T{ s" UEFI-OS:doc/words/stack.html#over" lands? s" UEFI-OS:doc/words/defining.html#%3A" lands? s" UEFI-OS:doc/using.html#nothing" lands? -> true true false }T
T{ s" UEFI-OS:doc/source/src/common/language/core.fs.html#%2Fstring" lands? web-top @ 10 > -> true true }T

\ A click on a place of the same page moves the lines, and Back returns to those from before. The same goes for other pages.
: link-named ( text length -- n ) { text length } link-count 1+ 1 ?do i web-link link-kind @ to-page = if i link-address text length text= if i unloop exit then then loop 0 ;
: click-on ( text length -- ) link-named dup 0= abort" there is no such link" to chosen-link open-link ;
s" UEFI-OS:doc/words/stack.html" try-page  0 to past-count  5 web-top !
T{ s" #over" click-on place-line web-top @ = web-top @ 5 > past-count -> true true 1 }T
T{ s" ../index.html" click-on s" UEFI-OS:doc/index.html" on-screen? past-count web-top @ -> true 2 0 }T
T{ go-back s" UEFI-OS:doc/words/stack.html" on-screen? web-top @ 5 > go-back web-top @ past-count -> true true 5 0 }T

\ The images of a page come from the disk. Nothing waits for the network.
s" UEFI-OS:doc/index.html" try-page
: settle-images ( -- ) 100 0 do check-loading loop ;
T{ image-count settle-images next-image 0 web-image image-state @ 0 web-image image-wide @ -> 2 0 image-there 1280 }T
s" UEFI-OS:doc/yuefi.html" try-page settle-images
T{ 0 web-image image-state @ image-there = -> true }T

\ The solution of an exercise is hidden until a click, and the examples of a lesson are complete.
s" UEFI-OS:learn/numbers.html" try-page
: first-fold ( -- n ) link-count 1+ 1 ?do i web-link link-kind @ to-fold = if i unloop exit then loop 0 ;
line-count constant folded-lines
T{ first-fold to chosen-link open-link line-count folded-lines > first-fold to chosen-link open-link line-count folded-lines = -> true true }T
: count-kinds ( -- examples ) 0 link-count 1+ 1 ?do i web-link link-kind @ to-typed >= if 1+ then loop ;
T{ count-kinds 10 > examples? -> true true }T
\ A page without links of this kind: one that is not from the disk of the system
T{ page-start page-length s" shared:letter.html" -1 write-over s" shared:letter.html" try-page count-kinds examples? -> 0 false }T
T{ s" nothing.html" file-typed? s" shared:letter.html" file-typed? -> false true }T
delete shared:letter.html
s" UEFI-OS:doc/nothing.html" try-page
\ expect: error: there is no file of that name

forget-images forget-folds 0 to page-start
default-words
new
