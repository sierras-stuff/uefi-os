\ Commands for the settings: they change the scale, and write settings.txt. At the next start, the loader reads what it says about
\ the screen (kernel/boot/settings.c), and READ-SETTINGS the rest. The settings program (applications/settings/settings.fs) enters the same commands.

\ What the loader has found, see struct framebuffer in boot.h. For what the user has not chosen, there is a 0.
framebuffer 36 + l@ 1 max constant automatic-scale
framebuffer 44 + l@ value chosen-scale
framebuffer 48 + l@ value chosen-width  framebuffer 52 + l@ value chosen-height
framebuffer 56 + l@ constant resolution-count
create resolutions  resolution-count 8 * allot
framebuffer 60 + resolutions resolution-count 8 * move
: resolution ( n -- width height ) 8 * resolutions + dup l@ swap 4 + l@ ;
: offered? { width height -- flag }
  resolution-count 0 ?do i resolution height = swap width = and if true exit then loop false ;

0 enum: as-before not-saved saved          \ whether settings.txt has all of this
as-before value settings-state
: choose-scale ( n -- ) \ 0 for the one that the loader would choose
  dup dup 0= if drop automatic-scale then set-scale
  to chosen-scale  not-saved to settings-state ;
: choose-resolution ( width height -- ) \ from the next start on. Both are 0 if the loader is to choose.
  2dup or if 2dup offered? 0= abort" the screen has no such resolution" then
  to chosen-height to chosen-width  not-saved to settings-state ;

\ The image behind the windows (kernel/gui/background.fs)
create background-name max-path 1+ allot  0 background-name c!       \ its file, or empty

\ The file

512 buffer: settings-text
0 value settings-length
: add-setting { text length -- }
  text settings-text settings-length + length move  length +to settings-length ;
: end-setting ( -- ) 10 settings-text settings-length + c!  1 +to settings-length ;
: write-settings ( name length -- )
  0 to settings-length
  s" # Read when the system starts. It decides about what is missing here." add-setting  end-setting
  chosen-scale if s" scale=" add-setting  chosen-scale n>text add-setting end-setting then
  chosen-width if
    s" resolution=" add-setting  chosen-width n>text add-setting
    s" x" add-setting  chosen-height n>text add-setting end-setting
  then
  background-name c@ if s" background=" add-setting  background-name count add-setting end-setting then
  settings-text settings-length 2swap write-file ;

\ The disk of the system is protected, except while this writes to it.
: settings-name ( -- text length ) system-volume s" settings.txt" on-volume ;
: save-settings ( -- )
  { | allowed before }
  settings-name volume-of listed-drive @ drive drive-allowed to allowed  allowed @ to before
  true allowed !  settings-name ['] write-settings catch  before allowed !
  dup if nip nip throw then drop
  saved to settings-state ;
: read-settings ( -- )
  find-system 0< if exit then  settings-name file-exists? 0= if exit then
  settings-name read-file { text length }
  text length s" background=" value-of-key max-path min background-name place-text  text length free-file ;
' read-settings catch drop

\ The settings program shows these.
publish chosen-scale  publish chosen-width  publish chosen-height  publish settings-state

export choose-scale choose-resolution save-settings
