\ The application Photos: shows one image in a window, and goes on to the others in the same folder. The libraries images,
\ deflate and binary decode the files.

default-words file-words internals ui-words internals gui-words internals image-words
part photo-words

include applications/photos/folder.fs
include applications/photos/view.fs
include applications/photos/window.fs
