\ Memory for the contents of files, for the server and for those who ask it

: file-pages ( bytes -- n ) 4095 + 4096 / 1 max ;
: file-memory ( bytes -- address )
  file-pages pages dup 0= abort" there is not enough memory" ;
: free-file ( text length -- ) file-pages free-pages ;
