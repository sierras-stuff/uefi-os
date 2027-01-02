\ Going from page to page, and getting pages and their images. All of this runs in a process.

64 constant web-bar                      \ height of what is between the menu bar and the page
26 value web-rows
40 60 1176 640 window: web-frame
url-size field: web-url                  \ of the page that is shown
url-size field: web-address              \ what is typed
variable web-top                         \ the first line that is visible
false value fetching
create web-status 65 allot  0 web-status c!
: web-say ( text length -- ) 64 min web-status place-text ;

\ ---- The pages before this one

url-size 3 cells + 7 + 8 / 8 * constant past-url-size
past-url-size cell+ constant past-size
16 past-size table: past-page            \ a field with the address, and then the line that was at the top
: past-top ( n -- address ) past-page past-url-size + ;
0 value past-count
false value going-back
: remember-page ( -- )
  web-url field-text nip 0= if exit then
  past-count ['] past-page need-entry  url-size over !  web-url field-text rot set-field
  web-top @ past-count past-top !  1 +to past-count ;
: on-screen? ( text length -- flag ) web-url field-text text= ;       \ whether this is the address of the page that is shown

\ ---- Loading a page. The old one stays until the new one is there.

: html? ( -- flag )
  s" content-type" head-line dup 0= if 2drop true exit then
  2dup s" text/html" starts? if 2drop true exit then
  2dup s" application/xhtml" starts? if 2drop true exit then
  s" text/" starts? 0= abort" that is neither a text nor an image"  false ;
\ What a page is. Servers sometimes send images with the wrong name for their kind, so the contents decide about these.
0 enum: plain-page html-page image-page
: kind-of-page ( -- kind )
  body image-kind nip if image-page else html? if html-page else plain-page then then ;
\ The answer of the server arrives in memory of its own, as the links of the page that is shown still point
\ into the old one. Then the two change places.
0 value shown-raw  0 value shown-length  0 value shown-room
0 value page-start  0 value page-length  \ the page without what the server says about it
plain-page value page-kind
: kind-of-file ( -- kind ) \ RAW
  body image-kind nip if image-page else web-target field-text page-name? if html-page else plain-page then then ;
false value page-cut                     \ whether there is more of it
: show-raw ( -- )
  body to page-length to page-start  raw-cut to page-cut
  shown-raw raw to shown-raw to raw  shown-room raw-room to shown-room to raw-room
  raw-length to shown-length ;
: lay-out-page ( -- )
  page-start page-length  page-kind case
    html-page of read-html endof
    image-page of read-image endof
    drop read-plain 0
  endcase ;
\ Makes the lines again, after another width or the size of an image. The line at the top then comes from the same place of the page, and
\ the ends of the selection, too.
: same-source { at | n -- n } \ the first line that comes from there, or from after it
  begin n line-count < if n web-line line-source @ at < else false then while 1 +to n repeat  n ;
: line-place { n | at -- at below } \ where a line comes from, and how far it is from the first one that comes from there
  n line-count < if n web-line line-source @ to at then  at  n at same-source - ;
: placed-line ( at below -- n ) swap same-source + line-count 1- min 0 max ;
: spot-place ( spot -- at below column ) dup spot-row line-place rot spot-column ;
: placed-spot ( at below column -- spot ) { column } placed-line dup row-length-of column min row-spot ;
: lay-out-again { | at below -- }
  page-start 0= if exit then
  select-from 0< 0= if select-from spot-place  select-to spot-place then
  web-top @ line-place to below to at
  lay-out-page  at same-source below + web-top !
  select-from 0< 0= if placed-spot to select-to  placed-spot to select-from then ;

: go-to-line ( n -- ) line-count web-rows - min 0 max web-top ! ;
: go-to-place ( -- ) \ WANTED-PLACE, if the page has it. Only the next layout finds it.
  wanted-place c@ 0= if exit then
  lay-out-page  0 wanted-place c!  place-line 0< 0= if place-line go-to-line then ;

\ The first image of the table is the page itself, if that is an image.
: decode-web-image { text length entry -- }
  text length decode-image entry image-high ! entry image-wide ! entry image-pixels !
  text length  entry image-pixels @ entry image-wide @ entry image-high @  moving-image entry image-moves !
  entry image-pixels @ if image-there else image-fails then entry image-state ! ;
: show-page { kind | top -- }
  \ The address is remembered only now, as an error leaves everything as it was.
  going-back if -1 +to past-count  past-count past-top @ to top else remember-page then
  show-raw  forget-images  forget-folds  select-nothing
  web-target field-text web-url set-field  web-url field-text web-address set-field
  0 to line-count  0 web-top !
  kind to page-kind  web-url field-text system-page? to examples?
  page-kind image-page = if page-start page-length 2dup find-image decode-web-image then  lay-out-page
  going-back if top go-to-line else place-line 0< 0= if place-line go-to-line then then  0 wanted-place c! ;
: page-arrived ( -- )
  read-head  moved? if follow-move exit then
  false to fetching  kind-of-page show-page
  raw-cut if s" This is only the first part of the page." web-say exit then
  page-kind image-page =  line-count 0= and if problem web-say exit then
  s" " web-say  web-code 200 = if exit then
  s" The server reports problem " web-say  web-code n>text web-status append-text ;
: give-up ( text length -- ) web-say  false to fetching  end-fetch ;

\ The images of the page, one after the other. An error only means that the text for the image stays.
0 value fetched-image                    \ the one that is being loaded, or 0
\ Images without encryption are left out of an encrypted page, as somebody could have changed them. Without this check, each would print an error.
: page-secure? ( -- flag ) web-url field-text s" https://" starts? ;
: can-fetch? ( text length -- flag )
  2dup s" https://" starts? if 2drop true exit then
  2dup s" http://" starts? if 2drop page-secure? 0= exit then  other-kind? 0= ;
: next-image ( -- entry | 0 )
  image-count 0 ?do i web-image image-state @ image-waits = if i web-image unloop exit then loop 0 ;
: image-failed ( -- ) fetched-image if image-fails fetched-image image-state !  0 to fetched-image then  end-fetch ;
: request-image ( -- ) \ FETCHED-IMAGE
  web-url field-text web-base set-field
  fetched-image image-source @ fetched-image image-source-length @ follow-address
  web-target field-text on-disk? 0= if 0 to moves  begin-fetch exit then
  web-target field-text file-exists? 0= if image-failed exit then
  web-target field-text read-file { text length }
  text length fetched-image decode-web-image  text length free-file  0 to fetched-image  lay-out-again  frame-soon ;
: start-image ( entry -- )
  to fetched-image
  fetched-image image-source @ fetched-image image-source-length @ can-fetch? 0= if image-failed exit then
  ['] request-image catch if image-failed then ;
: image-arrived ( -- )
  read-head
  moved? if s" location" head-line can-fetch? if follow-move else image-failed then exit then
  web-code 200 = if body fetched-image decode-web-image  0 to fetched-image  lay-out-again else image-failed then ;
: continue-images ( -- )
  fetched-image 0= if next-image dup if start-image frame-soon else drop then exit then
  ['] fetch-done? catch if image-failed frame-soon exit then
  if ['] image-arrived catch if image-failed then frame-soon then ;

: check-loading ( -- ) \ in each frame
  fetching 0= if continue-images exit then
  ['] fetch-done? catch if last-error give-up exit then
  if ['] page-arrived catch if last-error give-up then then ;
: start-loading ( back? -- ) \ of WEB-TARGET
  to going-back  0 to moves  0 to fetched-image
  web-target field-text on-disk? if end-fetch  read-target  kind-of-file show-page  s" " web-say exit then
  begin-fetch  true to fetching  s" Loading" web-say ;
: stop-loading ( -- ) s" stopped" give-up ;

\ An error here is about the address, and is shown in the window.
: web-try ( xt -- ) fetching if drop exit then catch if last-error web-say then ;
: open-typed ( -- ) web-address field-text set-address  false start-loading ;
: go-back ( -- )
  past-count 0= if exit then
  past-count 1- past-page field-text on-screen? if -1 +to past-count  past-count past-top @ go-to-line exit then
  past-count 1- past-page field-text set-address  true start-loading ;
0 value chosen-link
\ Another place on the same page is a step as well, so that Back returns from there.
: open-place ( text length -- ) take-place 2drop  remember-page go-to-place ;
: open-address-of ( text length -- )
  2dup s" #" starts? if open-place exit then
  web-url field-text web-base set-field  follow-address  false start-loading ;
: put-example ( link -- )
  typed-example s" Forth" ['] open-with catch if 2drop 2drop s" There is no window for the example." web-say then ;
: open-link ( -- )
  chosen-link web-link link-kind @ case
    to-page of chosen-link link-address open-address-of endof
    to-fold of chosen-link web-link link-text @ toggle-fold lay-out-again endof
    chosen-link put-example
  endcase ;
\ What a click on a link does
: link-says ( n -- text length )
  dup web-link link-kind @ case
    to-page of link-address endof
    to-fold of drop s" Show or hide this part" endof
    nip s" Put the example in the Forth window" rot
  endcase ;
: open-home ( -- ) documentation set-address false start-loading ;
: open-lessons ( -- ) lessons set-address false start-loading ;

\ ---- Saving the page that is shown, as the server sent it

0 value save-answer                      \ a word for the answer, which asks again after an error
: ask-page-name ( question length -- ) s" Download|Cancel" true save-answer ask-user ;
: save-page ( name length -- )
  web-url field-text 2swap name-for-file
  page-start page-length download-name count -1 write-over      \ An existing file stays as it is.
  s" saved " web-say  download-name count 50 min web-status append-text ;
: page-named ( name length choice -- flag )
  if 2drop true exit then
  ['] save-page catch if 2drop s" " ask-page-name then true ;
' page-named to save-answer
: download-page ( -- )
  web-url field-text on-disk? if s" This page is a file already." web-say exit then
  web-url field-text nip 0= if s" There is no page yet." web-say exit then
  page-cut if s" This page is too long here. Use the command download." web-say exit then
  s" Save the page under which name? Without one, it gets the name in its address." ['] ask-page-name catch
  if 2drop last-error web-say then ;
