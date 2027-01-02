\ HMAC (RFC 2104), a hash that only those who know a key can calculate, and HKDF (RFC 5869), which makes keys from a secret.
\
\   key length start-hmac  address length add-to-hmac ...  result finish-hmac
\   salt length secret length result extract-key    -- a key of 32 bytes from a secret, whose bits need not all be random
\   key info length result size expand-key          -- as many bytes as needed from such a key. INFO says what they are for

hash-size buffer: inner-hash             \ of the key and the text
hash-size buffer: outer-hash             \ of the key and the result of the other
hash-block buffer: hmac-key
digest-size buffer: inner-digest

: change-key ( byte -- ) hash-block 0 do dup hmac-key i + c@ xor hmac-key i + c! loop drop ;

: start-hmac { key length -- }
  hmac-key hash-block erase
  length hash-block > if key length hmac-key sha256 else key hmac-key length move then
  $36 change-key  inner-hash start-hash  hmac-key hash-block inner-hash add-to-hash
  $36 $5c xor change-key  outer-hash start-hash  hmac-key hash-block outer-hash add-to-hash
  hmac-key hash-block erase ;

: add-to-hmac ( address length -- ) inner-hash add-to-hash ;

: finish-hmac ( result -- )
  inner-hash inner-digest finish-hash
  inner-digest digest-size outer-hash add-to-hash
  outer-hash swap finish-hash ;

: extract-key { salt salt-length secret length result -- }
  salt salt-length start-hmac  secret length add-to-hmac  result finish-hmac ;

digest-size buffer: key-piece
variable piece-number

\ Each piece of 32 bytes depends on the one before it. The number of a piece is a byte, so there can be 255.
: expand-key { key info length result size | part -- }
  size 255 digest-size * > abort" too many bytes for one key"
  0 piece-number !
  begin size 0> while
    key digest-size start-hmac
    piece-number @ if key-piece digest-size add-to-hmac then
    info length add-to-hmac
    1 piece-number +!  piece-number 1 add-to-hmac
    key-piece finish-hmac
    size digest-size min to part
    key-piece result part move
    result part + to result  size part - to size
  repeat
  key-piece digest-size erase ;

export start-hmac add-to-hmac finish-hmac extract-key expand-key
