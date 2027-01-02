\ Requests to the server for files. The code of a message says which one it is. Its text begins with
\ numbers, 8 bytes each, and then has the path of the file or folder. The answer has a text and a number in
\ place of the code.

0 enum: files-find files-read files-list files-write files-delete files-wait
6 enum: files-attributes files-set files-query
9 enum: files-volumes files-volume files-places files-format
13 constant file-requests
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

\ A volume of a FAT disk. Volumes are counted from 0, and their numbers in names of files from 1.
structure
  cell: listed-drive                     \ the number of its disk
  cell: listed-sectors
  cell: listed-changeable?               \ whether FAT-WRITE.FS can change this kind
  cell: listed-shared?                   \ whether it has the shared folder
  cell: listed-system?                   \ whether the system started from it
  16 bytes: listed-label                 \ up to 11 characters
end-structure listed-volume-size

\ A place for a data disk. The server makes a list of these (user/files/new-data.fs), and the kernel a copy.
structure
  cell: place-drive                      \ the number of the disk
  cell: place-first                      \ where the partition begins, or 0 for the whole disk
  cell: place-sectors
  cell: place-empty
end-structure place-size
2048 constant mega-sectors               \ a MiB
16 place-size table: nth-place
0 value place-count
