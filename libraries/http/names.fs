\ The names of files that are saved from a web server

create download-name max-path 1+ allot
: name-in-address ( address length -- name length ) \ its last part, which can be empty
  split-url  url-path  url-path url-path-length [char] ? first-of  without-folder ;
\ The name can be missing, or be only a folder. Then the address has to end with one. An existing file is an error.
: name-for-file { address length name size -- } \ sets DOWNLOAD-NAME
  name size folder-name? if
    address length name-in-address dup 0= abort" the address does not end with a name, so the file needs one"
    name size in-folder 2swap 2drop to size to name
  then
  name size check-name check-writable  2dup file-exists? abort" that file exists already"
  download-name place-text ;

export name-in-address name-for-file download-name
