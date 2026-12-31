\ What the kernel does for the settings program (user/settings.fs): it changes the scale, and writes settings.txt,
\ which the loader reads at the next start (kernel/boot/settings.c).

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

\ The file

create settings-text 256 allot
: add-setting ( text length -- ) settings-text append-text ;
: end-setting ( -- ) 10 settings-text append-char ;
: write-settings ( name length -- )
  s" # Read when the system starts. It decides about what is missing here." settings-text place-text  end-setting
  chosen-scale if s" scale=" add-setting  chosen-scale n>text add-setting end-setting then
  chosen-width if
    s" resolution=" add-setting  chosen-width n>text add-setting
    s" x" add-setting  chosen-height n>text add-setting end-setting
  then
  settings-text count 2swap write-file ;

\ The disk of the system is protected, except while this writes to it.
create settings-path 32 allot
: settings-name ( -- text length )
  s" 0:settings.txt" settings-path place-text  system-volume [char] 1 + settings-path 1+ c!  settings-path count ;
: save-settings ( -- )
  { | allowed before }
  settings-name fat-path 2drop  volume-drive @ drive drive-allowed to allowed  allowed @ to before
  true allowed !  settings-name ['] write-settings catch  before allowed !
  dup if nip nip throw then drop
  saved to settings-state ;

\ Services. Writing takes a while, so the first task does it.

1 0 service choose-scale
2 0 service choose-resolution
: state-for ( -- n ) settings-state ;
: saved-state ( -- n ) settings-state ;
0 1 ' state-for service-by saved-state
: keep-settings ( -- )
  busy? if ." A command is still running." cr else ['] save-settings job ! then ;
0 0 service keep-settings
: restart-soon ( -- ) ['] reboot start-command ;
0 0 service restart-soon

export choose-scale choose-resolution save-settings
