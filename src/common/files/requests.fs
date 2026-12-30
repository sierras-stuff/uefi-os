\ Requests to the server for files. The code of a message says which one it is. Its text begins with
\ numbers, 8 bytes each, and then has the path of the file or folder. The answer has a text and a number in
\ place of the code.

0 enum: files-find files-read files-list files-write files-delete files-wait
6 enum: files-attributes files-set files-query
9 constant file-requests
-2 constant any-file                     \ for FILES-WRITE; other numbers are stamps

255 constant max-path                    \ the longest name of a file on any disk
\ How much of a file is read with one request, in memory that is shared with the server. It is a multiple
\ of the largest clusters, which have 64 KiB.
1048576 constant file-part

\ An entry in the list of a folder: the size of the file, whether it is a folder, and its name
structure
  cell: listed-size
  cell: listed-folder?
  0 bytes: listed-name
drop
