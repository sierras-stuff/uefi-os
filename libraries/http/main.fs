\ Getting pages and files from web servers. Addresses with https use encrypted connections of the library tls.
\
\   s" example.com/notes.txt" set-target  begin-fetch
\   fetch-done?       in each frame, until it returns true
\   read-head         WEB-CODE then has the number that says how it went, and RAW-BODY is where the contents begin

default-words file-words internals ui-words internals tls-words
part http-words

include libraries/http/addresses.fs
include libraries/http/fetch.fs
include libraries/http/names.fs
