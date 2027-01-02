\ Checking that a key has made a signature

most-digest buffer: signed-digest

\ A signature with ECDSA consists of two numbers in DER.
: two-numbers ( address length -- r length s length )
  use-elements der-sequence element no-more use-elements  positive positive no-more ;
: check-ecdsa { digest hash signature length key -- flag }
  digest hash hash-bytes  signature length two-numbers  key cert-key pair@
  key cert-key-kind @ p256-key = if p256 else p384 then ecdsa-signed? ;

\ KEY is the certificate with the key of the one who has signed. Forms of RSA signatures are RSA-SIGNED? and RSA-PSS-SIGNED?.
: check-rsa { digest hash signature length key form -- flag }
  key cert-key pair@ key cert-exponent pair@ use-rsa-key 0= if false exit then
  digest hash signature length form execute ;

: curve-key? ( certificate -- flag ) cert-key-kind @ dup p256-key = swap p384-key = or ;
: signed-by-key? { certificate issuer -- flag }
  certificate cert-signed pair@ signed-digest certificate cert-hash @ hash-with
  signed-digest certificate cert-hash @  certificate cert-signature pair@  issuer
  certificate cert-signature-kind @ case
    rsa-signature of issuer cert-key-kind @ rsa-key = if ['] rsa-signed? check-rsa exit then endof
    ecdsa-signature of issuer curve-key? if check-ecdsa exit then endof
  endcase
  2drop 2drop drop false ;
: signed-by? ( certificate issuer -- flag )
  ['] signed-by-key? catch ?dup if refused? drop 2drop false then ;

export signed-by?
