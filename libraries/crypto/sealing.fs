\ ChaCha20 and Poly1305 together (RFC 8439, 2.8): nobody else can read a sealed text, or change it without being noticed.
\
\   key nonce extra extra-length text length seal               -- encrypts TEXT, and writes a tag of TAG-SIZE bytes after it
\   key nonce extra extra-length text length unseal             -- true if nothing was changed. Only then is TEXT decrypted
\
\ EXTRA is not encrypted, but the tag protects it, too. LENGTH does not include the tag.

32 buffer: tag-key
16 buffer: both-lengths
tag-size buffer: right-tag

: find-tag { key nonce extra extra-length text length result -- }
  tag-key 32 erase  key nonce 0 start-cipher  tag-key 32 mix-with-cipher
  tag-key start-tag  tag-key 32 erase
  extra extra-length add-to-tag  text length add-to-tag
  extra-length both-lengths !  length both-lengths 8 + !  both-lengths 16 add-to-tag
  result finish-tag ;

\ TEXT= would treat some bytes as equal, as if they were upper and lower case. All bytes are compared, also after a difference. Otherwise the time would show how many bytes of a guess are right.
: same-bytes? { a b length -- flag } 0 length 0 ?do a i + c@ b i + c@ xor or loop 0= ;

: seal { key nonce extra extra-length text length -- }
  key nonce 1 start-cipher  text length mix-with-cipher
  key nonce extra extra-length text length  text length +  find-tag  clear-cipher ;

: unseal { key nonce extra extra-length text length | good -- flag }
  key nonce extra extra-length text length right-tag find-tag
  right-tag text length + tag-size same-bytes? to good
  good if key nonce 1 start-cipher  text length mix-with-cipher then
  clear-cipher  right-tag tag-size erase  good ;

export seal unseal tag-size same-bytes?
