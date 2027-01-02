\ The secrets of a connection (RFC 8446, 7.1). Each follows from the one before it, a label, and the hash of all messages until then.
\ So both sides only get the same keys if they have seen the same messages.

\ The information for EXPAND-KEY: the size of the result, the label, and the hash
digest-size 64 + buffer: info
: expand-label { secret label length context context-length result size -- }
  info put-at  size put-w  length 6 + put-c  s" tls13 " put-bytes  label length put-bytes
  context-length put-c  context context-length put-bytes
  secret info info put-length result size expand-key ;

digest-size buffer: messages-hash
: hash-messages ( -- ) tls tls-hash messages-hash finish-hash ;
: messages-secret { secret label length result -- } \ one that depends on the messages
  secret label length messages-hash digest-size result digest-size expand-label ;

\ Keys for one direction, whose secret is already there
: new-keys { traffic -- }
  traffic traffic-secret s" key" nonce 0 traffic traffic-key 32 expand-label
  traffic traffic-secret s" iv" nonce 0 traffic traffic-nonce 12 expand-label
  0 traffic traffic-count !  1 traffic traffic-sealed l! ;

digest-size buffer: no-secret            \ zeros
digest-size buffer: next-salt
digest-size buffer: shared

: next-secret ( secret -- ) \ turns the main secret into the next one, together with this
  messages-hash digest-size erase  no-secret 0 messages-hash sha256
  tls tls-main-secret s" derived" messages-hash digest-size next-salt digest-size expand-label
  next-salt digest-size rot digest-size tls tls-main-secret extract-key  next-salt digest-size erase ;

\ After the first answer of the server. SHARED has what X25519 has returned.
: handshake-secrets ( -- )
  no-secret digest-size no-secret digest-size tls tls-main-secret extract-key
  shared next-secret  shared digest-size erase
  hash-messages
  tls tls-main-secret s" c hs traffic" tls tls-writing traffic-secret messages-secret
  tls tls-main-secret s" s hs traffic" tls tls-reading traffic-secret messages-secret
  tls tls-reading new-keys ;

\ After the last message of the server. The keys for sending change only after the answer to that.
digest-size buffer: writing-secret
: text-secrets ( -- )
  no-secret next-secret  hash-messages
  tls tls-main-secret s" c ap traffic" writing-secret messages-secret
  tls tls-main-secret s" s ap traffic" tls tls-reading traffic-secret messages-secret
  tls tls-main-secret digest-size erase
  tls tls-reading new-keys ;
: start-sending ( -- )
  writing-secret tls tls-writing traffic-secret digest-size move  writing-secret digest-size erase  tls tls-writing new-keys ;

\ Long connections get new keys now and then.
: renew-keys { traffic -- }
  traffic traffic-secret s" traffic upd" nonce 0 traffic traffic-secret digest-size expand-label  traffic new-keys ;

\ What proves that a side has seen the same messages, and knows the secret
digest-size buffer: finish-key
: finish-code { traffic result -- }
  hash-messages
  traffic traffic-secret s" finished" nonce 0 finish-key digest-size expand-label
  finish-key digest-size start-hmac  messages-hash digest-size add-to-hmac  result finish-hmac ;
