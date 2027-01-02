\ Images in files: PNG, JPEG, GIF, BMP and ICO, as they are on web pages and in photos.
\
\   s" photo.jpg" read-file decode-image       -- pixels width height, or 0 0 0 and PROBLEM says why
\   free-image                                 takes these three again
\   text length pixels width height moving-image    -- moving, or 0 if the file has only one picture
\   moving move-on                             -- whether the pixels have changed, as it was time for the next picture
\   end-moving                                 before FREE-IMAGE
\
\ The pixels are as DRAW-IMAGE needs them. SCALE-IMAGE makes them larger or smaller.

default-words driver-words internals binary-words deflate-words
part image-words

include libraries/images/image.fs
include libraries/images/pixels.fs
include libraries/images/scale.fs
include libraries/images/png.fs
include libraries/images/bmp.fs
include libraries/images/ico.fs
include libraries/images/gif.fs
include libraries/images/jpeg-codes.fs
include libraries/images/jpeg-blocks.fs
include libraries/images/jpeg-colours.fs
include libraries/images/jpeg.fs
include libraries/images/decode.fs
include libraries/images/moving.fs
