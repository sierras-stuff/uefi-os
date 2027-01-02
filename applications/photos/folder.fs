\ The other images in the folder. It is read again at each step, as files can come and go.

create photo-name max-path 1+ allot  0 photo-name c!     \ the path of the one that is shown, or empty
create photo-folder max-path 1+ allot                    \ what comes before the name in it
create other-photo max-path 1+ allot                     \ the best one so far, without the folder
0 enum: to-next to-previous to-first to-last

: shown-name ( -- text length ) photo-name count without-folder ;
0 value looking-for                       \ one of the four
: wanted? { name length -- flag } \ whether this one is on the right side of the one that is shown, and nearer than the best
  looking-for case
    to-next     of shown-name name length name-before?  other-photo c@ 0= name length other-photo count name-before? or  and endof
    to-previous of name length shown-name name-before?  other-photo c@ 0= other-photo count name length name-before? or  and endof
    to-first    of other-photo c@ 0= name length other-photo count name-before? or endof
    to-last     of other-photo c@ 0= other-photo count name length name-before? or endof
    false swap
  endcase ;
: look-at-entry { name length size folder? -- }
  folder? if exit then
  name length image-name? if name length wanted? if name length other-photo place-text then then ;
\ The path of another image, or an empty text if there is none
: find-photo ( step -- path length )
  to looking-for  0 other-photo c!
  photo-name 1+  photo-name count name-start  photo-folder place-text
  \ The / at the end is not a part of the name of the folder.
  photo-folder count dup if 2dup last-char [char] / = if 1- then then  ['] look-at-entry each-file
  other-photo c@ 0= if s" " exit then
  other-photo count photo-folder append-text  photo-folder count ;
