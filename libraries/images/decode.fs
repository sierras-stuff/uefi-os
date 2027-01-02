\ Recognising a format by the first bytes of the file, as its name can be wrong or missing

: png? ( -- flag ) 0 29 in-file? if 0 large32 $89504e47 =  4 large32 $0d0a1a0a = and  12 large32 $49484452 = and else false then ;
: jpeg? ( -- flag ) 0 4 in-file? if 0 large32 8 rshift $ffd8ff = else false then ;
: bmp? ( -- flag ) 0 30 in-file? if 0 large16 $424d = else false then ;
: ico? ( -- flag ) 0 22 in-file? if 0 small32 $10000 =  4 small16 0<> and else false then ;
: image-kind ( address length -- text length ) \ or an empty text
  use-bytes  png? if s" PNG" exit then  jpeg? if s" JPEG" exit then  bmp? if s" BMP" exit then  gif? if s" GIF" exit then
  ico? if s" ICO" else s" " then ;

: decode-ico { | entry -- }
  best-icon icon-entry to entry
  entry 12 + small32 entry 8 + small32  over left-after min  tuck at-file swap use-bytes
  png? if decode-png else decode-icon-bmp then ;
: decode-file ( -- )
  png? if decode-png exit then  jpeg? if decode-jpeg exit then  bmp? if decode-bmp exit then
  gif? if decode-gif exit then  ico? if decode-ico exit then
  s" this is no PNG, JPEG, GIF, BMP or ICO file" refuse ;
\ The address is 0 if there is no image, and PROBLEM says why. IMAGE-DAMAGED? is true if a part of it is missing.
: decode-image ( address length -- pixels width height )
  use-bytes  0 to pixels  false to image-damaged?  image-background colour>pixel to back-pixel
  ['] decode-file catch  free-work  refused? if pixels pixels-wide pixels-high free-image  0 0 0 exit then
  pixels pixels-wide pixels-high ;

\ Whether a name looks like that of an image. In a list of files, there is no time to look into all of them.
names: image-endings
0 s" png" image-endings add-name  0 s" jpg" image-endings add-name  0 s" jpeg" image-endings add-name
0 s" bmp" image-endings add-name  0 s" ico" image-endings add-name  0 s" gif" image-endings add-name
5 buffer: small-ending
: image-name? { name length | at -- flag }
  length to at
  begin at 0= if false exit then  -1 +to at  name at + c@ [char] . = until
  name length at 1+ /string to length to name
  length 1 5 within 0= if false exit then
  length 0 do name i + c@ dup [char] A [char] Z 1+ within if 32 + then small-ending i + c! loop
  small-ending length image-endings find-name dup if nip then ;

export image-name? image-kind decode-image free-image image-damaged? image-background
