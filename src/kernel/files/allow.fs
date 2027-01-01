\ Allows changes to a disk until the system restarts or the disk is removed. The user has to ask for this, because an
\ unknown disk can belong to another system.
: allow-writing ( "name" -- )
  alone file-name  2dup [char] : scan nip 0= abort" there is no disk of that name"
  2dup data-name? if 2drop exit then     \ It always can be changed.
  volume-of listed-drive @ allow-drive ;

export allow-writing
