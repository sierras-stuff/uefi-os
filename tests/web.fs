\ The page viewer. The pages come from tools/test_pages.py. First what becomes of the HTML, then
\ going from page to page, and the window with a simulated mouse.
net-words internals
0 to our-address  need-network           \ from DHCP, even if another test has set one
default-words
file-words internals ui-words internals gui-words internals web-words internals
70 to columns  10 to web-rows

\ Addresses. A link can leave out what it has in common with the page it is on.
: target? ( text length -- flag ) web-target field-text text= ;
T{ s"  gate.test " set-target s" http://gate.test/" target? s" http://a:81?x y" set-target s" http://a:81/?x%20y" target? -> true true }T
T{ s" http://a:81/x" split-url url-server -rot s" a" text= -> 81 true }T
s" https://gate.test/" set-target
\ expect: error: that page needs encryption (https), which is missing here
s" http:///x" set-target
\ expect: error: that is not the address of a page
s" a:8x/" set-target web-target field-text split-url url-server
\ expect: error: that is not the address of a page
: link? ( result length link length -- flag ) s" http://a/b/c?d/e" web-base set-field follow-link target? ;
T{ s" http://a/b/x" s" x" link? s" http://a/x" s" /x" link? s" http://a/x" s" ../x" link? -> true true true }T
T{ s" http://a/b/x" s" ./x#y" link? s" http://a/x" s" ../../../x" link? s" http://a/b/c?x" s" ?x" link? -> true true true }T
T{ s" http://z/x" s" //z/x" link? s" http://z/" s" http://z" link? s" http://a/x?a&b" s" /x?a&amp;b" link? -> true true true }T
T{ s" http://a/b/c" s" " link? s" http://a/b/x?u=q:r" s" x?u=q:r" link? -> true true }T
s" mailto:x@y" follow-link
\ expect: error: only pages with http can be shown

\ What a page looks like. The style, the script and the comment are not shown.
: show-lines ( -- ) line-count 0 ?do cr [char] | emit i web-line dup line-indent w@ spaces dup l@ web-text + swap line-length w@ type loop cr ;
: view-page ( text length -- ) false to going-back false to web-stop set-target (load) ;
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
: mark-of ( line column -- mark ) swap web-line l@ + mark-at ;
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

\ Following links, and going back. An error changes nothing.
: at? ( text length -- flag ) web-url field-text text= ;
: open-nth ( n -- ) to chosen-link open-link begin fetching while 1 ms repeat ;
: back ( -- ) go-back begin fetching while 1 ms repeat ;
s" gate.test" view-page
1 open-nth
T{ s" http://gate.test/second?a=1&b=2" at? past-count 0> link-count -> true true 4 }T
1 open-nth
T{ s" http://gate.test/second?a=1&b=2" at? -> true }T
2 ' open-nth catch 2drop
\ expect: error: only pages with http can be shown
3 ' open-nth catch 2drop
\ expect: error: that page needs encryption (https), which is missing here
T{ link-count s" http://gate.test/second?a=1&b=2" at? -> 4 true }T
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
s" gate.test/safe" view-page
\ expect: error: that page needs encryption (https), which is missing here
s" gate.test/picture" view-page
\ expect: error: that is not a text
s" gate.test/nonsense" view-page
\ expect: error: the server sent something that is not a page
s" gate.test/headless" view-page
\ expect: error: the server sent something that is not a page
s" missing.test" view-page
\ expect: error: there is no computer of that name
T{ s" http://gate.test/plain" at? -> true }T
s" gate.test/none" view-page show-lines
\ expect: |Not there
T{ web-status count s" The server reports problem 404" text= -> true }T
T{ s" gate.test/a b" view-page line-count -> 1 }T

\ Too much for the memory: the first part is shown.
T{ s" gate.test/long" view-page raw-cut line-count 3000 > -> true true }T
T{ web-status count s" This is only the first part of the page." text= -> true }T
T{ s" gate.test/lines" view-page line-count max-lines = -> true }T

\ Damaged pages: there is always something to show, and what is around it stays intact.
: damaged ( n -- ) s" gate.test/random" web-request set-field n>text web-request add-to web-request field-text view-page ;
: many-damaged 60 0 do i damaged loop ;
T{ many-damaged s" gate.test" view-page line-count 10 > past-count -> true max-past }T

\ A server that does not answer can be stopped, and does not hold up anything else.
s" gate.test/slow" set-target false start-loading
T{ 300 ms fetching -> true }T
T{ true to web-stop 1000 ms fetching -> false }T
\ expect: error: stopped

\ The window: a click on a link, the wheel and the keys
true canvas  fit-screen
: mouse! ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x ;
: draw-with ( pressed? released? -- ) to mouse-released to mouse-pressed web-frame to top-window web-frame to press-window web-window false to mouse-pressed false to mouse-released ;
: at ( x y -- ) web-frame window-y @ + title-height + swap web-frame window-x @ + swap mouse! ;
s" gate.test" view-page
: over-link 16 18 text-width + 4 + web-bar 2 line-height * + 4 + at ;
over-link false false draw-with
T{ link-under -> 1 }T
true false draw-with false true draw-with
T{ focus web-text = 1000 ms s" http://gate.test/second?a=1&b=2" at? -> true true }T
s" gate.test/long" view-page
T{ key-page-down web-key web-top @ key-end web-key web-top @ line-count web-rows - = -> web-rows 2 - true }T
T{ key-home web-key key-up web-key web-top @ false false draw-with -> 0 }T
false canvas page

\ The command opens the window and fetches the page, which the desktop would show.
web gate.test/plain
T{ 1000 ms s" http://gate.test/plain" at? ' web-window opened? -> true true }T
web https://gate.test/
\ expect: error: that page needs encryption (https), which is missing here
T{ fetching ' web-window opened? -> false true }T
app-count 1- remove-app  0 to raise-word  0 to focus
default-words
new
