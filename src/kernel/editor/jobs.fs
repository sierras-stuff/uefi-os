\ What needs the user or another process is a job for the first task. The process asks for it by number,
\ and COMMANDS.FS fills in the words.
create file-jobs 0 , 0 ,
0 enum: job-open job-save-as
0 value file-editor                      \ which one has asked
: start-file-job ( n -- )
  dup 2 u< 0= abort" there is no such job"
  caller-editor to file-editor  cells file-jobs + @ job ! ;
1 0 service start-file-job
0 1 service busy?
