\ The page viewer. The pages come from tools/testing/test_pages.py. First what becomes of the HTML, then
\ going from page to page, and the window with a simulated mouse. All of this runs in the kernel, to look at
\ the variables. The end is about the process that the window really has.
include libraries/binary/binary.fs
include libraries/deflate/deflate.fs
include libraries/images/main.fs
include libraries/crypto/main.fs
include libraries/certificates/main.fs
include libraries/tls/main.fs
include libraries/http/main.fs
include libraries/selection/main.fs
include applications/internet/web/main.fs
default-words
net-words internals system-words internals certificate-words
\ How many connections the server for the network has, without those that are only kept after the end
: count-used 0 ['] connection room-of 0 do i connection to tcp phase @ dup unused <> swap lingering <> and if 1+ then loop ;
test-network
look-inside driver-words internals binary-words internals image-words internals file-words internals ui-words internals gui-words internals
http-words internals selection-words internals page-words internals
\ The servers of the tests have certificates of their own authority. Processes get a copy of the dictionary, so it is there.
4000 buffer: test-authorities
: trust-tests ( -- ) s" shared:certificates/authorities.der" read-file 2dup test-authorities swap move  dup test-authorities swap use-authorities free-file ;
page-memory  selects-page  70 to columns  10 to web-rows
: process-count ( -- n ) 0 first-process @ begin dup while swap 1+ swap process-next @ repeat drop ;
trust-tests
need-network  process-count constant before

\ Addresses. A link can leave out what it has in common with the page it is on.
: target? ( text length -- flag ) web-target field-text text= ;
T{ s"  gate.test " set-target s" http://gate.test/" target? s" http://a:81?x y" set-target s" http://a:81/?x%20y" target? -> true true }T
T{ s" http://a:81/x" split-url url-server -rot s" a" text= -> 81 true }T
: port-of ( text length -- port ) split-url url-server nip nip ;
T{ s" https://a/x" port-of s" a" port-of s" HTTPS://a:81" port-of -> 443 80 81 }T
T{ s" https://a" set-target s" https://a/" target? -> true }T
s" http:///x" set-target
\ expect: error: that is not the address of a page
s" a:8x/" set-target web-target field-text split-url url-server
\ expect: error: that is not the address of a page
: link? ( result length link length -- flag ) s" http://a/b/c?d/e" web-base set-field follow-link target? ;
T{ s" http://a/b/x" s" x" link? s" http://a/x" s" /x" link? s" http://a/x" s" ../x" link? -> true true true }T
T{ s" http://a/b/x" s" ./x#y" link? s" http://a/x" s" ../../../x" link? s" http://a/b/c?x" s" ?x" link? -> true true true }T
T{ s" http://z/x" s" //z/x" link? s" http://z/" s" http://z" link? s" http://a/x?a&b" s" /x?a&amp;b" link? -> true true true }T
T{ s" http://a/b/c" s" " link? s" http://a/b/x?u=q:r" s" x?u=q:r" link? -> true true }T
\ From an encrypted page, only a full address leads to one without encryption.
: secure-link? ( result length link length -- flag ) s" https://a/b/c" web-base set-field follow-link target? ;
T{ s" https://a/b/x" s" x" secure-link? less-secure? s" https://z/x" s" //z/x" secure-link? less-secure? -> true false true false }T
T{ s" http://z/x" s" http://z/x" secure-link? less-secure? s" https://z/" s" https://z" link? less-secure? -> true true true false }T
s" mailto:x@y" follow-link
\ expect: error: only pages with http or https can be shown

\ What a page looks like. The style, the script and the comment are not shown.
: show-lines ( -- ) line-count 0 ?do cr [char] | emit i web-line dup line-indent w@ spaces dup line-start l@ web-text + swap line-length w@ type loop cr ;
: settle ( -- ) begin fetching while check-loading 1 ms repeat ;
: view-page ( text length -- ) set-target false start-loading settle ;
s" gate.test" view-page show-lines
\ expect: |A heading
\ expect: |Some text with a first link and bold.
\ expect: |After a break
\ expect: |   * one
\ expect: |   * two
\ expect: |      * inner
\ expect: |  as
\ expect: |    written
\ expect: |1 < 2 AB &nosuch; cafe - "quoted" a < b
\ expect: |left  right
\ expect: |[a picture]thirdno link
T{ web-title count s" The first & best page" text= link-count -> true 2 }T
T{ web-status count nip 0= web-address field-text s" http://gate.test/" text= -> true true }T

\ Each character knows its link, and whether it is in a heading.
: mark-of ( line column -- mark ) swap web-line line-start l@ + mark-at ;
T{ 0 0 mark-of 2 16 mark-of 2 17 mark-of 2 26 mark-of 2 27 mark-of -> mark-heading 0 1 1 0 }T
T{ 1 web-link dup @ swap cell+ @ s" /second?a=1&amp;b=2" text= -> true }T

\ Lines are broken at blanks, or anywhere if there is none.
: html ( text length -- ) read-html show-lines ;
10 to columns
s" aaa bbb ccc ddd <p>eeeeeeeeeeeeefff" html
\ expect: |aaa bbb
\ expect: |ccc ddd
\ expect: |eeeeeeeeee
\ expect: |eeefff
70 to columns

\ HTML that ends in the middle of something, and other mistakes in it
: ends-well ( text length -- flag ) read-html line-count 2 < ;
T{ s" <" ends-well s" <a" ends-well s" <a href" ends-well s" <a href=" ends-well -> true true true true }T
T{ s" <!--" ends-well s" <script>x" ends-well s" <title>x" ends-well s" &" ends-well s" &#" ends-well -> true true true true true }T
T{ s" " ends-well s" </" ends-well s" <a href='x" ends-well s" </ul></ul>x" ends-well s" <=>" ends-well -> true true true true true }T

\ Tables have columns, which share the width. A long text in a cell gets several lines. Cells in several columns, and a table in a table
40 to columns
s" <table><tr><th>a<th>long head<tr><td>wide cell<td>b</table>end" html
\ expect: |a          long head
\ expect: |wide cell  b
\ expect: |
\ expect: |end
s" <table><tr><td>one<td>aaa bbb ccc ddd eee fff ggg hhh iii jjj kkk lll<td>two words</table>" html
\ expect: |one  aaa bbb ccc ddd eee fff   two words
\ expect: |     ggg hhh iii jjj kkk lll
s" <table><tr><td colspan=2>both of them<td>c<tr><td>a<td>b<td>c<tr><tr><td></table>" html
\ expect: |both of them   c
\ expect: |a  b           c
\ expect: |
s" <table><tr><td>x<table><tr><td>y<td>z</table></table>" html
\ expect: |x
\ expect: |
\ expect: |y  z
s" <ul><li>in a list<table><tr><td>a<td><p>b</p><ul><li>c</ul></table><li>on</ul>" html
\ expect: |   * in a list
\ expect: |
\ expect: |     a  b
\ expect: |
\ expect: |           * c
\ expect: |   * on
: looks ( -- n ) 0 line-count 0 ?do i web-line line-look @ look-rule and if 1+ then loop ;
T{ s" <table><tr><td>a<td>b<tr><td>c d</table>" read-html looks  s" <table>" ends-well s" <table><tr><td>a" ends-well s" </td></tr></table>" ends-well -> 2 true true true }T
\ More columns than there is room for are shown as they come.
create wide-table 1011 allot
: many-cells s" <table><tr>" wide-table swap move 200 0 do s" <td>x" wide-table 11 + i 5 * + swap move loop wide-table 1011 read-html ;
T{ many-cells line-count 5 > columns table-state -> true 40 no-table }T

\ Lists with numbers, and lines of an entry below each other. The entries of a menu are in one piece.
s" <ol><li>one<li>aaaa bbbb cccc dddd eeee ffff gggg hhhh<ul><li>in</ul><li>three</ol>after" html
\ expect: |   1. one
\ expect: |   2. aaaa bbbb cccc dddd eeee ffff gggg
\ expect: |      hhhh
\ expect: |      * in
\ expect: |   3. three
\ expect: |
\ expect: |after
s" <nav><ul><li><a>first one</a><li><a>second one</a><li><a>third</a><li><a>the last</a></ul></nav>x" html
\ expect: |first one   second one   third  
\ expect: |the last
\ expect: |
\ expect: |x
70 to columns

\ How characters look
: look-of ( column line -- mark ) web-line line-start l@ + mark-at ;
s" a<code>b</code><b>c</b><span class=effect>d<span>e</span></span>f" read-html
T{ 0 0 look-of 1 0 look-of 2 0 look-of 3 0 look-of 4 0 look-of 5 0 look-of -> 0 mark-code mark-strong mark-quiet mark-quiet 0 }T

s" 2<sup>12</sup> <q>yes</q>" html
\ expect: |2^12 "yes"

\ The place of an address, which is the line with that name. Codes stand for characters in both.
: place-of ( page length place length -- line ) take-place 2drop read-html place-line ;
T{ s" a<p id=b>c<p id='d'>e" s" #d" place-of s" a<p id=b>c" s" #x" place-of s" a<h1 id='x:&lt;'>c" s" #x%3A%3c" place-of -> 4 -1 2 }T
T{ s" a<table><tr><td>b<tr><td>c<td id=q>d</table>" s" #q" place-of s" <p>a<p>b" s" " place-of -> 3 -1 }T

\ A part that can be hidden: only its summary is there, until a click on that
: folding ( -- ) s" <details><summary>More</summary><p>hidden</p></details><details open><summary>Open</summary>shown</details>end" read-html ;
forget-folds folding show-lines
\ expect: |+ More
\ expect: |
\ expect: |- Open
\ expect: |shown
\ expect: |
\ expect: |end
T{ 1 web-link link-kind @ 1 web-link link-text @ -> to-fold 1 }T
1 toggle-fold 2 toggle-fold folding show-lines
\ expect: |- More
\ expect: |
\ expect: |hidden
\ expect: |
\ expect: |+ Open
\ expect: |
\ expect: |end

\ A ~ stands for a line end in these texts.
2000 buffer: line-texts  0 value texts-used
: lines ( text length -- text length )
  texts-used 1000 > if 0 to texts-used then  line-texts texts-used + { text length copy }
  text copy length move  copy length bounds ?do i c@ [char] ~ = if 10 i c! then loop  length +to texts-used  copy length ;
\ Examples are links if the page is from the disk of the system, and what is typed is taken out of them.
: session ( -- ) s" <pre class='session'><kbd>1 2 &lt; .</kbd> -1  ok~<kbd>: x</kbd>~<kbd>  1 ;</kbd>~</pre>" lines read-html ;
false to examples? session
T{ link-count -> 0 }T
true to examples? session
T{ link-count 1 typed-example s" 1 2 < .~" lines text= 2 typed-example s" : x~  1 ;~" lines text= -> 2 true true }T
s" <pre class='code'>~variable a~: b ( -- )~~  a @ ;~7 a !</pre>" lines read-html
T{ link-count 1 typed-example s" variable a~" lines text= 2 typed-example s" : b ( -- )~~  a @ ;~" lines text= 3 typed-example s" 7 a !~" lines text= -> 3 true true true }T
false to examples?

\ Addresses of files: typed ones and links from one to the other
: file-target? ( text length -- flag ) set-address web-target field-text text= ;
T{ s" a:b/c.html" s" a:b/c.html#d" file-target? wanted-place count s" d" text= -> true true }T
T{ s" a:b/index.html" s" file:a:b/" file-target? s" http://a:81/" s" a:81" file-target? s" http://gate.html/" s" gate.html" file-target? -> true true true }T
: disk-link? ( result length link length -- flag ) s" d:b/c/p.html" web-base set-field follow-address web-target field-text text= ;
T{ s" d:b/c/x" s" x" disk-link? s" d:b/x y" s" .././x%20y" disk-link? s" d:x" s" ../../../x" disk-link? s" d:x" s" /x" disk-link? -> true true true true }T
T{ s" d:b/c/p.html" s" #q" disk-link? wanted-place count s" q" text= s" d:b/index.html" s" ../" disk-link? s" http://a/x" s" http://a/x" disk-link? -> true true true true }T
s" " s" mailto:x@y" disk-link?
\ expect: error: only pages with http or https and pages of the same disk can be shown
\ A page from a server cannot lead to a file.
s" http://a/b" web-base set-field s" shared:x.html" follow-address
\ expect: error: only pages with http or https can be shown

\ Images. Each takes lines of its own, here shown as the number of its place and the part. The text comes again from the
\ next line on. What cannot be loaded is shown as its text.
: settle-images ( -- ) 2000 0 do check-loading  fetching 0= fetched-image 0= and next-image 0= and if leave then 1 ms loop ;
: show-strip ( line -- ) ." image " dup line-start l@ in-image - 0 .r  ."  part " line-length w@ 0 .r cr ;
: show-all ( -- )
  cr line-count 0 ?do
    i web-line dup image-line? if show-strip else
      [char] | emit dup line-indent w@ spaces dup line-start l@ web-text + swap line-length w@ type cr then
  loop ;
field-colour to image-background  true to any-kind?
s" gate.test/album/" view-page show-all
\ expect: |before[first]after
\ expect: |
\ expect: |* [linked] [safe][inside][none] [text]
\ expect: image 0 part 0
\ expect: |end
T{ image-count next-image 0<> -> 8 true }T
settle-images show-all
\ expect: |before
\ expect: image 0 part 0
\ expect: image 0 part 1
\ expect: |after
\ expect: |
\ expect: |   *
\ expect: image 1 part 0
\ expect: image 1 part 1
\ expect: image 1 part 2
\ expect: |
\ expect: image 2 part 0
\ expect: image 2 part 1
\ expect: |[safe][inside][none] [text]
\ expect: image 3 part 0
\ expect: image 4 part 0
\ expect: image 4 part 1
\ expect: |end
T{ next-image image-count -> 0 8 }T
: place-size? ( n -- wide high ) image-place dup place-wide @ swap place-high @ ;
\ The same image in its own size and twice as large, and one that the page makes smaller
T{ 0 place-size? 1 place-size? 3 place-size? -> 37 21 74 42 10 10 }T
T{ 0 image-place place-image @ 1 image-place place-image @ = 2 image-place place-link @ -> true 1 }T
T{ 1 image-place shown-pixels swap l@ 0 image-place shown-pixels swap l@ rot = -> 74 37 true }T
\ A narrow window shrinks them, and the line at the top still comes from the same place of the page.
10 web-top !  T{ 2 change-columns 0 place-size? 1 place-size? web-top @ web-line image-line? -> 32 18 16 9 true }T
T{ 70 change-columns 1 place-size? web-top @ -> 74 42 10 }T
\ Another page forgets them all.
T{ s" gate.test/plain" view-page image-count places-used 1 image-place place-scaled @ -> 0 0 0 }T
\ An image can be a page of its own. The server calls this one a text.
T{ s" gate.test/album/half.jpg" view-page page-kind line-count image-count web-status c@ -> image-page 2 1 0 }T
\ An image that moves, in its own size and twice as large. Only the lines on the screen count.
: pixels-of ( n -- address ) image-place shown-pixels drop ;
T{ s" gate.test/moving" view-page settle-images image-count 0 web-image image-moves @ 0<> -> 1 true }T
: both-pixels ( -- a b ) 0 pixels-of 20 2 * 3 + 4 * + l@  1 pixels-of 40 4 * 6 + 4 * + l@ ;
: now-due ( -- ) 0 0 web-image image-moves @ moving-due ! ;
T{ 0 web-top ! move-images both-pixels -> $ff0000 colour>pixel dup }T
T{ now-due move-images both-pixels -> $a000 colour>pixel dup }T
T{ now-due line-count web-top ! move-images both-pixels 0 web-top ! -> $a000 colour>pixel dup }T
\ A new page ends the loading of images.
T{ s" gate.test/album/" view-page check-loading fetched-image 0<> s" gate.test/plain" view-page fetched-image image-count -> true 0 0 }T

\ Following links, and going back. An error changes nothing.
: at? ( text length -- flag ) web-url field-text text= ;
: open-nth ( n -- ) to chosen-link open-link settle ;
: back ( -- ) go-back settle ;
s" gate.test" view-page
1 open-nth
T{ s" http://gate.test/second?a=1&b=2" at? past-count 0> link-count -> true true 4 }T
1 open-nth
T{ s" http://gate.test/second?a=1&b=2" at? -> true }T
2 ' open-nth catch 2drop
\ expect: error: only pages with http or https can be shown
3 open-nth
T{ s" https://gate.test/" at? back link-count s" http://gate.test/second?a=1&b=2" at? -> true 4 true }T
4 open-nth 2 open-nth 1 open-nth show-lines
\ expect: |plain <b>text</b>
\ expect: |  second line &amp;
T{ s" http://gate.test/plain" at? -> true }T
back
T{ s" http://gate.test/down/third.html" at? web-title count s" Third" text= -> true true }T
back back
T{ s" http://gate.test/second?a=1&b=2" at? -> true }T

\ Pages that are at another address, and what cannot be shown
T{ s" gate.test/old" view-page s" http://gate.test/plain" at? -> true }T
s" gate.test/circle" view-page
\ expect: error: that page leads from one address to another without an end
T{ s" gate.test/safe" view-page s" https://gate.test/plain" at? -> true }T

\ Encrypted pages, of which one is long. Nobody can lead from there to a page without encryption, except with a link.
T{ s" https://gate.test/old" view-page s" https://gate.test/plain" at? line-count connection secure-connection -> true 2 0 0 }T
T{ s" https://gate.test/long" view-page out s" https://gate.test/exact" view-page line-count -> 399999 1 }T
s" https://gate.test/unsafe" view-page
\ expect: error: that page leads to one without encryption
\ A server that is not the right one, and one that has no encryption
s" https://wrong.test/plain" view-page
\ expect: error: the certificate of the server is for other names
T{ connection secure-connection -> 0 0 }T
s" https://gate.test:450/plain" view-page
\ expect: error: the server does not answer with TLS
\ A server that ends the connection without saying so: the page is complete if the length is right, and otherwise something may be missing.
T{ s" https://gate.test:451/exact" view-page s" https://gate.test:451/exact" at? -> true }T
s" https://gate.test:451/plain" view-page
\ expect: error: the server has ended the connection too early
T{ s" https://gate.test:451/exact" at? -> true }T
\ Encrypted images are shown in every page, and others only in pages without encryption.
: image-states ( -- a b c ) settle-images 3 0 do i web-image image-state @ image-there = loop ;
T{ s" https://gate.test/mixed" view-page image-states -> true false true }T
T{ s" gate.test/mixed" view-page image-states -> true true true }T
1 open-nth
T{ s" http://gate.test/plain" at? -> true }T
s" gate.test/picture" view-page
\ expect: error: that is neither a text nor an image
s" gate.test/nonsense" view-page
\ expect: error: the server sent something that is not a page
s" gate.test/headless" view-page
\ expect: error: the server sent something that is not a page
\ The window shows the error, also one that is longer than a line of the transcript. Only what the desktop shows is in there.
: shown-error ( text length -- text length ) true capture view-page false capture web-status count ;
T{ s" https://wrong.test" shown-error s" the certificate of the server is for other names" text= -> true }T
\ allow: error: the certificate of the server is for other names
T{ s" gate.test/circle" shown-error s" that page leads from one address to another without an end" text= -> true }T
\ allow: error: that page leads from one address to another without an end
s" missing.test" view-page
\ expect: error: there is no computer of that name
T{ s" http://gate.test/plain" at? -> true }T
s" gate.test/none" view-page show-lines
\ expect: |Not there
T{ web-status count s" The server reports problem 404" text= -> true }T
T{ s" gate.test/a b" view-page line-count -> 1 }T

\ A long page is shown to its end. Too much for the memory: only the first part is.
T{ s" gate.test/long" view-page raw-cut out line-count 5000 > -> false 399999 true }T
262144 to most-answer
T{ s" gate.test/long" view-page raw-cut raw-length line-count 3000 > -> true 262144 true }T
T{ web-status count s" This is only the first part of the page." text= -> true }T
download-page
T{ web-status count s" This page is too long here. Use the command download." text= -> true }T
0 to most-answer
T{ s" gate.test/lines" view-page line-count -> 20000 }T

\ Damaged pages: there is always something to show, and what is around it stays intact.
: damaged ( n -- ) s" gate.test/random" web-request set-field n>text web-request add-to web-request field-text view-page ;
: many-damaged 60 0 do i damaged loop ;
T{ many-damaged s" gate.test" view-page line-count 10 > past-count 60 > -> true true }T

\ A server that does not answer can be stopped, and does not hold up anything else.
s" gate.test/slow" set-target false start-loading
T{ 300 ms check-loading fetching -> true }T
T{ stop-loading fetching web-status count s" stopped" text= connection -> false true 0 }T
\ The other side does not end, so the connection is broken off.
: requests ( -- n ) ['] count-used there@ ;
: all-ended ( -- flag ) 500 0 do requests 0= if true unloop exit then 10 ms loop false ;
T{ 1000 ' wait-for-end there! all-ended -> true }T
\ A new request replaces the last one.
s" gate.test/slow" set-target begin-fetch  s" gate.test/plain" view-page
T{ s" http://gate.test/plain" at? all-ended -> true true }T

\ The window: a click on a link, the wheel and the keys
true canvas  fit-screen
: mouse! ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x ;
: draw-with ( pressed? released? -- ) to mouse-released to mouse-pressed web-frame to top-window web-frame to press-window web-window false to mouse-pressed false to mouse-released ;
: at ( x y -- ) web-frame window-y @ + title-height + swap web-frame window-x @ + swap mouse! ;
s" gate.test" view-page
: over-link 16 18 text-width + 4 + bar-height web-bar + 2 line-height * + 4 + at ;
over-link false false draw-with
T{ link-under -> 1 }T
true false draw-with false true draw-with
T{ focus web-frame = settle s" http://gate.test/second?a=1&b=2" at? -> true true }T
s" gate.test/long" view-page
T{ key-page-down web-key web-top @ key-end web-key web-top @ line-count web-rows - = -> web-rows 2 - true }T
T{ key-home web-key key-up web-key web-top @ false false draw-with -> 0 }T

\ Selecting with the mouse. A hand that moves a little during a click still follows the link.
: on-page ( column line -- x y ) line-height * 4 + bar-height + web-bar +  swap text-width 20 + swap ;
: hold-at ( x y -- ) web-frame window-y @ + title-height + to mouse-y  web-frame window-x @ + to mouse-x
  web-frame to top-window web-frame to press-window  web-window  false to mouse-pressed  false to mouse-released ;
: press-on ( column line -- ) on-page true to mouse-down true to mouse-pressed
  over over web-frame window-y @ + title-height + to press-y  web-frame window-x @ + to press-x  hold-at ;
: drag-on ( column line -- ) on-page hold-at ;
: let-go-on ( column line -- ) on-page false to mouse-down true to mouse-released hold-at ;
: clipped ( -- text length ) s" " clip!  copy-rows  clip-length if clipboard else here then clip-length ;
s" gate.test" view-page  0 web-top !
T{ 18 2 press-on 18 2 on-page swap 3 + swap hold-at selected? 18 2 let-go-on settle s" http://gate.test/second?a=1&b=2" at? -> false true }T
s" gate.test" view-page
T{ 5 2 press-on 27 2 drag-on selected? 27 2 let-go-on fetching clipped s" text with a first link" text= -> true false true }T
T{ 2 0 press-on 6 2 drag-on 6 2 let-go-on clipped s" heading~~Some t" lines text= -> true }T
\ In the other direction, and beyond the end of a line
T{ 50 2 press-on 26 2 drag-on 26 2 let-go-on clipped s" k and bold." text= 2 selected-columns -> true 26 37 }T
\ A click selects nothing, and then copying leaves the clipboard alone.
T{ 5 2 press-on 5 2 let-go-on selected? copy-rows clipboard clip-length s" k and bold." text= -> false true }T
\ A line that was broken between words or within one is copied as one, and the places stay the same if the lines are made again.
10 to columns
s" aaa bbb ccc ddd <p>eeeeeeeeeeeeefff" read-html select-all-rows
T{ clipped s" aaa bbb ccc ddd~~eeeeeeeeeeeeefff" lines text= -> true }T
70 to columns
\ A page of a server, in lines of another length below an image that was not there before
s" gate.test/album/" set-target false start-loading
: until-shown ( -- ) begin fetching while check-loading 1 ms repeat ;
until-shown  line-count 1- 0 row-spot to select-from  line-count 1- 3 row-spot to select-to  line-count value lines-before
T{ clipped s" end" text= settle-images line-count lines-before > clipped s" end" text= -> true true true }T
\ A new page begins without a selection.
T{ s" gate.test" view-page selected? -> false }T
0 to focus
false canvas page

\ In its process, the window gets the page over several frames, while the kernel goes on.
0 to focus
: host ( -- host ) ['] web-window find-host ;
: inside ( address -- n ) host host-process @ get-value ;
: value-of ( xt -- n ) >body inside ;
: text-of ( field -- text length ) dup cell+ inside swap 3 cells + swap host host-process @ from-process ;
: there? ( text length -- flag ) web-url text-of text= ;
: frame-now ( -- )
  begin-hosts host host-process @ wait-for-process host show-host
  false to mouse-pressed false to mouse-released ;
: frames-until-loaded ( -- ) 500 0 do frame-now ['] fetching value-of 0= if leave then 10 ms loop ;
: web ( "address" -- ) \ as the command does it, but with the words here
  parse-name 2dup set-target  ['] begin-web ['] web-window open-prepared  web-frame to focus
  host host-process @ mail 2 0 ['] open-address host host-process @ in-process ;
true canvas
web gate.test/plain
T{ ' fetching value-of focus web-frame = -> true true }T
frames-until-loaded
T{ s" http://gate.test/plain" there? ' line-count value-of web-url field-text s" http://gate.test/plain" text= -> true 2 false }T
\ A page at another address, and one that is as long as possible
web gate.test/old
frames-until-loaded
T{ s" http://gate.test/plain" there? -> true }T
web gate.test/long
web gate.test/plain
\ expect: error: a page is still loading
frames-until-loaded
T{ s" http://gate.test/long" there? ' line-count value-of 5000 > ' raw-cut value-of -> true true false }T
\ The process gets the images of a page, too, and draws them. The first one is below the first line.
web gate.test/album/
: idle? ( -- flag ) ['] fetching value-of ['] fetched-image value-of or 0= ;
: frames-until-images { | quiet -- } \ Between two images, there is a frame in which nothing is loaded.
  500 0 do frame-now idle? if 1 +to quiet else 0 to quiet then  quiet 5 = if leave then 5 ms loop ;
frames-until-images frame-now
: on-canvas ( x y -- pixel ) web-frame window-y @ + title-height + bar-height + web-bar + swap web-frame window-x @ + 16 + swap canvas-place l@ ;
: first-image ( -- pixels ) s" shared:images/colours.png" read-file 2dup decode-image 2drop >r free-file r> ;
first-image constant right-pixels
host show-host add-window-picture paint-list
T{ ' place-count value-of 0 20 on-canvas right-pixels l@ = 36 40 on-canvas right-pixels 37 21 * 1- 4 * + l@ = 37 40 on-canvas field-colour = -> 5 true true true }T
right-pixels 37 21 free-image
\ A page is saved as it came, under the name in its address or another.
: run-job ( -- ) job @ 0 job ! dup 0= abort" there is no job" execute ;
: key-in ( key -- ) 1 0 ['] web-key host host-process @ in-process ;
: status-is ( text length -- flag ) web-status 65 host host-process @ from-process drop count text= ;
web gate.test/plain
frames-until-loaded
key-download key-in
cr run-job
1
\ expect: Save the page under which name? Without one, it gets the name in its address.
T{ s" saved plain" status-is s" plain" read-file ' page-length value-of = nip -> true true }T
key-download key-in
cr run-job
1
1page copy
\ expect: error: that file exists already
T{ s" saved page copy" status-is s" plain" read-file s" page copy" read-file text= -> true true }T
delete plain
delete "page copy"
web gate.test/long
frames-until-loaded
\ An error of the network is shown in the window.
web missing.test
frames-until-loaded
\ expect: error: there is no computer of that name
T{ s" http://gate.test/long" there? -> true }T
\ A click on a link
web gate.test
frames-until-loaded
: click-now ( -- )
  web-frame to top-window web-frame to press-window true to mouse-pressed frame-now
  web-frame to top-window web-frame to press-window true to mouse-released frame-now ;
over-link click-now frames-until-loaded
T{ s" http://gate.test/second?a=1&b=2" there? -> true }T
\ An address that is wrong changes nothing.
web https://wrong.test/
frames-until-loaded
\ expect: error: the certificate of the server is for other names
T{ ' fetching value-of ' web-window opened? -> false true }T
web https://gate.test/old
frames-until-loaded
T{ s" https://gate.test/plain" there? ' line-count value-of -> true 2 }T
\ Closing the window ends its process. The server for the network finds that out, and closes the connection.
web gate.test/slow
: frames ( n -- ) 0 ?do frame-now 10 ms loop ;
T{ 30 frames requests ' web-window close-window ' web-window own-host -> 1 0 }T
T{ all-ended process-count before = -> true true }T
false canvas page
0 to focus

\ Saving files. They get the last part of the address as their name, or the one that is given.
: reads? ( name length text length -- flag ) 2swap read-file 2dup >r >r text= r> r> free-file ;
download gate.test/exact
\ expect: saved exact, 5 bytes
T{ s" data:exact" s" hello" reads? -> true }T
download gate.test/exact
\ expect: error: that file exists already
download http://gate.test/more "data:three letters"
\ expect: saved three letters, 3 bytes
T{ s" data:three letters" s" hel" reads? -> true }T
download gate.test/exact shared:
\ expect: saved shared:exact, 5 bytes
T{ s" shared:exact" s" hello" reads? -> true }T
\ A large file that is not a text, and that is at another address
: right-data? ( text length -- flag ) \ see test_pages.py
  700000 = swap  700000 0 do dup i + c@ i 7 * i 8 rshift + 255 and = 0= if 2drop false unloop exit then loop drop ;
: data-right? ( name length -- flag ) read-file 2dup right-data? >r free-file r> ;
download gate.test/files/data.bin?v=1
\ expect: saved data.bin, 700000 bytes
download gate.test/moved-file
\ expect: saved moved-file, 700000 bytes
T{ s" data.bin" data-right? s" moved-file" data-right? -> true true }T
\ Other tasks go on meanwhile, such as the one that draws the desktop.
variable ticks
: tick begin 1 ticks +! 1 ms again ;
' tick start-task constant ticking
0 ticks !
download gate.test/files/data.bin?v=1 again
\ expect: saved again, 700000 bytes
T{ ticks @ 5 > -> true }T
ticking stop-task
delete again
\ Ctrl-C ends one, and nothing of it stays.
cr ." waiting" cr
\ until: waiting
download gate.test/slow
\ wait: 0.5
\ press: ctrl-c
\ until: stopped
T{ all-ended process-count before = s" slow" file-exists? -> true true false }T
\ Nothing is saved if something is wrong.
download gate.test/less
\ expect: error: the connection has ended before all of the file was there
download gate.test/odd
\ expect: error: the server sent something that is not a page
download gate.test/pieces
\ expect: error: the server sent the file in a form that is not supported
download gate.test/none
\ expect: The server reports problem 404
\ expect: error: the server did not send the file
download gate.test/circle
\ expect: error: that page leads from one address to another without an end
download gate.test
\ expect: error: the address does not end with a name, so the file needs one
download gate.test/plain a/b
\ expect: error: a name on the data disk cannot have a slash, a colon or a quote
\ This process has the list of the system, which does not contain the authority of the tests.
download https://gate.test/plain
\ expect: error: the certificate does not come from an authority trusted here
download
\ expect: error: an address is missing
download missing.test/x
\ expect: error: there is no computer of that name
: none? ( name length -- flag ) file-exists? 0= ;
T{ s" less" none? s" odd" none? s" pieces" none? s" none" none? s" circle" none? s" x" none? -> true true true true true true }T
T{ all-ended process-count before = -> true true }T
\ The command in the kernel, with the authority of the tests
include applications/internet/download/download.fs
default-words
net-words internals system-words internals certificate-words
look-inside driver-words internals binary-words internals image-words internals file-words internals ui-words internals gui-words internals
http-words internals selection-words internals page-words internals download-words
s" https://gate.test/files/data.bin?v=1" s" safe" run-download
\ expect: saved safe, 700000 bytes
T{ s" safe" data-right? -> true }T
s" https://gate.test/less" s" less" run-download
\ expect: error: the connection has ended before all of the file was there
s" https://gate.test/unsafe" s" less" run-download
\ expect: error: that page leads to one without encryption
T{ s" less" none? -> true }T
delete safe
delete exact
delete "three letters"
delete shared:exact
delete data.bin
delete moved-file

\ A window of another size gets other lines, and shows the same part of the page.
create long-page 10000 allot
: fill-page ( -- ) 2000 0 do s" word " long-page i 5 * + swap move loop ;
fill-page  long-page to page-start  10000 to page-length  html-page to page-kind
: size-web ( columns rows -- )
  line-height * web-bar + bar-height + title-height + 44 + web-frame window-height !
  text-width 56 + web-frame window-width !  60 web-frame window-y !  20 web-frame window-x !  fit-web ;
30 12 size-web lay-out-page
T{ columns web-rows line-count 325 345 within -> 30 12 true }T
line-count value narrow-lines  line-count 2/ web-top !
T{ 60 12 size-web columns line-count 2* narrow-lines - abs 4 < line-count 2/ web-top @ - abs 3 < -> 60 true true }T
70 10 size-web  0 to page-start  0 web-top !
normal-network
default-words
new
