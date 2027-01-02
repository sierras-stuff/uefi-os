\ HELP and HELP-ABOUT print parts of the word reference. The window for the same text is in applications/help/help.

default-words reference-words internals
part reference-commands

: show-entries { name size -- } \ without a name, all subjects
  size 0= if s" subjects" to size to name then
  name size ['] .entries in-help 0= if name size s" is not in the word reference" error-about then ;
: show-mentions { text size -- }
  size 0= abort" help-about needs a text to look for"
  text size ['] .mentions in-help 0= if text size s" is not mentioned in the word reference" error-about then ;

export show-entries show-mentions
