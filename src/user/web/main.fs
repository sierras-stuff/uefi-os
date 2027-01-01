\ Getting pages and files from web servers. There is no encryption, so only addresses with http work.
\ The page viewer is an application (web.app).

default-words file-words internals ui-words internals gui-words internals
part web-words

include user/web/addresses.fs
include user/web/fetch.fs
include user/web/download.fs
include user/web/command.fs
