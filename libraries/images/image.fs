\ The image that is being decoded

0 value pixels                           \ four bytes each, from the top left corner, row after row
0 value pixels-wide  0 value pixels-high
false value image-damaged?               \ A part of it is missing. What could be read is there.

code fill-pixels ( pixel address count -- )
  dpop rcx
  dpop rdi
  dpop rax
  rep stosd
  ret
end-code

$ffffff value image-background           \ what is behind parts that one can see through
0 value back-pixel                       \ the same as a pixel
: image-pages ( width height -- n ) * 4 * bytes>pages ;
: free-image ( pixels width height -- ) { address width height }
  address if address width height image-pages free-pages then ;
\ A file can claim any size, so this looks at the memory before it multiplies further.
: start-pixels { width height -- }
  width 1 < height 1 < or damaged-if
  width $7fffffff > height $7fffffff > or damaged-if
  width height *  pages-free 1024 * > no-memory-if
  width height image-pages some-pages to pixels  width to pixels-wide  height to pixels-high
  back-pixel pixels width height * fill-pixels ;
: pixel-row ( y -- address ) pixels-wide * 4 * pixels + ;
