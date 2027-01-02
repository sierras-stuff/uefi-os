\ Commands for the settings: they change the scale, and write settings.txt. At the next start, the loader reads what it says about
\ the screen (kernel/boot/settings.c), and READ-SETTINGS the rest. The settings program (applications/system/settings/settings.fs) enters the same commands.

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

: choose-scale ( n -- ) \ 0 for the one that the loader would choose
  dup dup 0= if drop automatic-scale then set-scale
  to chosen-scale  not-saved to settings-state ;
: choose-resolution ( width height -- ) \ from the next start on. Both are 0 if the loader is to choose.
  2dup or if 2dup offered? 0= abort" the screen has no such resolution" then
  to chosen-height to chosen-width  not-saved to settings-state ;

\ The image behind the windows (kernel/gui/background.fs)
create background-name max-path 1+ allot  0 background-name c!       \ its file, or empty

\ The file

1024 buffer: settings-text
0 value settings-length
: add-setting { text length -- }
  text settings-text settings-length + length move  length +to settings-length ;
: end-setting ( -- ) 10 settings-text settings-length + c!  1 +to settings-length ;
\ The disk of the system can have another name at the next start, so a picture from there is saved without the disk.
: save-background { name length -- }
  length 0= if exit then
  name length on-system? if s" system-background=" add-setting  name length [char] : split 2drop add-setting
  else s" background=" add-setting  name length add-setting then end-setting ;
: write-settings { file file-length -- }
  0 to settings-length
  s" # Read when the system starts. The system decides about settings that are missing here." add-setting  end-setting
  chosen-scale if s" scale=" add-setting  chosen-scale n>text add-setting end-setting then
  chosen-width if
    s" resolution=" add-setting  chosen-width n>text add-setting
    s" x" add-setting  chosen-height n>text add-setting end-setting
  then
  option-count 0 ?do
    i nth-option dup option-choice over option-usual @ = if drop else
      dup option-name count add-setting  s" =" add-setting  dup option-choice swap choice-name add-setting  end-setting
    then
  loop
  background-name count save-background
  settings-text settings-length file file-length write-file ;

\ The disk of the system is protected, except while this writes to it.
: settings-name ( -- text length ) s" settings.txt" on-system ;
: save-settings ( -- )
  { | allowed before }
  settings-name volume-of listed-drive @ drive drive-allowed to allowed  allowed @ to before
  true allowed !  settings-name ['] write-settings catch  before allowed !
  dup if nip nip throw then drop
  saved to settings-state ;
create setting-key 32 allot
: read-option { text length option | n -- } \ Anything that is missing or unknown is as usual.
  option option-name count setting-key place-text  s" =" setting-key append-text
  text length setting-key count value-of-key option find-choice to n
  n 0< if option option-usual @ else n then  option set-option ;
\ Runs once all settings are defined (kernel/gui/background.fs).
: read-settings ( -- )
  find-system 0< if exit then  settings-name file-exists? 0= if exit then
  settings-name read-file { text length }
  text length s" background=" value-of-key max-path min background-name place-text
  text length s" system-background=" value-of-key dup if 200 min on-system background-name place-text else 2drop then
  option-count 0 ?do text length i nth-option read-option loop
  text length free-file ;

\ The settings program shows these.
publish chosen-scale  publish chosen-width  publish chosen-height

export choose-scale choose-resolution save-settings

\ What the settings program shows about the computer
: system-facts ( -- processors free-pages disks milliseconds ) processor-count pages-free drives uptime ;
0 4 service system-facts
