\ The library for TLS. The servers are those of tools/test_tls.py, which use OpenSSL.
new
include libraries/binary/binary.fs
include libraries/crypto/main.fs
include libraries/certificates/main.fs
include libraries/tls/main.fs
default-words
net-words internals system-words internals
test-network
look-inside net-words internals crypto-words internals certificate-words internals tls-words internals
s" shared:certificates/authorities.der" read-file use-authorities

: gate ( -- address ) s" gate.test" find-address ;
variable secure
: wait-ready ( -- ) uptime begin secure @ tls-ready? 0= while uptime over - 5000 > abort" not ready" 1 ms repeat drop ;
: open-as { name length port | connection -- }
  gate port open-tcp to connection
  name length connection start-tls secure !
  ['] wait-ready catch ?dup if secure @ close-tls throw then ;
: open-secure ( port -- ) s" gate.test" rot open-as ;
\ After the handshake, OpenSSL sends tickets for later connections, which are of no use here.
: open-echo ( -- ) 448 open-secure  50 secure @ receive-tls abort" a text that nobody has sent" ;
: done ( -- ) secure @ close-tls ;
: say ( text length -- ) secure @ send-tls ;
: hear ( -- text length ) 5000 secure @ receive-tls 0= abort" no answer" ;

\ A page, in many records, until the server says that this was all
create line-end 13 c, 10 c,
: ask-page ( text length -- ) s" GET " say say s"  HTTP/1.0" say line-end 2 say s" Host: gate.test" say line-end 2 say line-end 2 say ;
variable heard  variable last-part
: hear-all ( -- ) 0 heard ! begin hear dup while dup heard +! + 5 - @ $ffffffffff and last-part ! repeat 2drop ;
443 open-secure s" /plain" ask-page
T{ hear drop 15 s" HTTP/1.0 200 OK" text= hear nip -> true 0 }T
\ After the end, there is nothing more.
T{ hear nip done -> 0 }T
443 open-secure s" /long" ask-page hear-all done
T{ heard @ 400003 > last-part @ $2064726f77 = -> true true }T

\ Sending more than one record can hold, and getting it back. Nothing is there before.
40000 buffer: much  40000 buffer: back
: fill-much ( -- ) 40000 0 do i 7 * i 8 rshift xor much i + c! loop ;
fill-much
: get-back ( -- ) 0 begin dup 40000 < while hear dup 0= abort" ended" rot 2dup + >r back + swap move r> repeat drop ;
: echoed? ( -- flag ) back 40000 erase  much 40000 say get-back  much 40000 back 40000 text= ;
open-echo
T{ 0 secure @ receive-tls s" " say echoed? echoed? -> false true true }T

\ ---- Messages that OpenSSL does not send by itself. They are sealed here with the keys of the server, and put where TCP leaves its data.
traffic-size buffer: real-keys
100 buffer: forged
: forge { text length type -- }
  secure @ to tls
  forged put-at  type-text put-c $0303 put-w  length 1+ tag-size + put-w  text length put-bytes  type put-c
  tls tls-reading make-nonce  -1 tls tls-reading traffic-count +!
  tls tls-reading traffic-key nonce forged 5 forged 5 + length 1+ seal
  forged tls tls-arrived !  length 1+ tag-size + 5 + tls tls-arrived-length ! ;
: keep-keys ( -- ) secure @ tls-reading real-keys traffic-size move ;
: old-keys ( -- ) real-keys secure @ tls-reading traffic-size move ;
\ New keys: the answer really goes to OpenSSL, which then only understands this side with the right new keys.
create renew-both message-renew c, 0 c, 0 c, 1 c, 1 c,
create renew-one message-renew c, 0 c, 0 c, 1 c, 0 c,
keep-keys renew-both 5 type-handshake forge
T{ 0 secure @ receive-tls  secure @ tls-reading traffic-count @  old-keys echoed? -> false 0 true }T
keep-keys renew-one 5 type-handshake forge
T{ 0 secure @ receive-tls old-keys echoed? -> false true }T
\ Zeros behind the text are not a part of it. A text can be empty.
: forge-long ( -- ) s" abc" type-text forge ;
keep-keys s" hi" type-text forge
T{ hear s" hi" text= old-keys -> true }T
create padded char h c, char i c, type-text c, 0 c, 0 c,
keep-keys padded 5 0 forge
T{ hear s" hi" text= old-keys -> true }T
keep-keys s" " type-text forge
T{ 0 secure @ receive-tls old-keys -> false }T
create zeros 8 allot zeros 8 erase
: nonsense ( text length type -- ) keep-keys forge  0 secure @ ['] receive-tls catch  old-keys throw ;
: refused? ( text length type -- flag ) depth { before } ['] nonsense catch 0<> begin depth before 2 - > while nip repeat ;
T{ zeros 4 0 refused? -> true }T
T{ s" x" 99 refused? -> true }T
T{ change-text 1 type-change refused? -> true }T
\ A message of the first phase, when that is over
create again message-finish c, 0 c, 0 c, 0 c,
T{ again 4 type-handshake refused? -> true }T
\ Two messages in one record, although the first one changes the keys
create twice message-renew c, 0 c, 0 c, 1 c, 0 c, message-renew c, 0 c, 0 c, 1 c, 0 c,
done open-echo
T{ twice 10 type-handshake refused? -> true }T
\ A text between the two parts of a message
done open-echo
keep-keys renew-one 4 type-handshake forge
T{ 0 secure @ receive-tls old-keys -> false }T
T{ s" x" type-text refused? -> true }T
\ An alert ends the connection, with or without an error.
done open-echo
create alert 2 c, 50 c,
alert 2 type-alert nonsense
\ expect: error: the server has refused the encrypted connection
keep-keys end-text 2 type-alert forge
T{ hear nip old-keys hear nip done -> 0 0 }T

\ The first answer of a server, damaged at each byte, and cut at each length. Nothing of it may be used beyond its end.
create server-secret 32 allot  server-secret 32 1 fill
create good-answer 200 allot  0 value answer-length
create bad-answer 300 allot
: make-answer ( -- )
  good-answer put-at  message-answer put-c 0 put-c 86 32 + put-w  $0303 put-w  32 put-zeros
  32 put-c tls tls-session 32 put-bytes  chacha20-sha256 put-w  0 put-c  46 put-w
  about-versions put-w 2 put-w $0304 put-w  about-keys put-w 36 put-w group-x25519 put-w 32 put-w
  server-secret put-place public-key 32 +to put-place  good-answer put-length to answer-length ;
: start-again ( -- )
  0 tls tls-step !  0 tls tls-messages-length !  0 tls tls-reading traffic-sealed l!  tls tls-own-secret 32 7 fill ;
: answered ( length -- ) bad-answer swap add-messages read-messages ;
: accepted? ( length -- flag ) start-again ['] answered catch if drop false else true then ;
: damaged ( -- n ) \ how many of the changes cause no error
  0 answer-length 0 do
    good-answer bad-answer answer-length move  bad-answer i + dup c@ 255 xor swap c!
    answer-length accepted? if 1+ then
  loop ;
: shortened ( -- n )
  0 answer-length 4 do
    good-answer bad-answer answer-length move  i 4 - bad-answer 2 + net-w!  i accepted? if 1+ then
  loop ;
open-echo  secure @ to tls  make-answer
\ The random bytes and the key can be anything, and the version is not looked at. With a larger length, more has to come.
T{ good-answer bad-answer answer-length move answer-length accepted? tls tls-step @ tls-extensions = -> true true }T
\ allow: error: the server sent an encrypted message that makes no sense
\ allow: error: the server sent a message that is too long
\ allow: error: the server has no encryption method that is known here
T{ answer-length damaged shortened -> 122 68 0 }T
done

\ ---- Servers that cannot be used. Each error closes the connection.
444 open-secure
\ expect: error: the server does not have TLS 1.3
445 open-secure
\ expect: error: the server has no encryption method that is known here
449 open-secure
\ expect: error: the server wants to know who is asking, which is not possible here
450 open-secure
\ expect: error: the server does not answer with TLS
: visit ( name length -- ) 443 open-as done ;
\ Certificates in order: with an issuer in between, with RSA and a star, directly from an authority, and with superfluous ones
s" gate.test" visit  s" star.gate.test" visit  s" other.gate.test" visit  s" big.test" visit  s" long.test" visit
\ And those that prove nothing
s" old.test" visit
\ expect: error: the certificate of the server has expired, or the clock of this computer is wrong
s" later.test" visit
\ expect: error: the certificate of the server is not valid yet, or the clock of this computer is wrong
s" wrong.test" visit
\ expect: error: the certificate of the server is for other names
s" nameless.test" visit
\ expect: error: the certificate of the server is for other names
s" mail.test" visit
\ expect: error: the certificate is not meant for a server
s" strange.test" visit
\ expect: error: the certificate is not meant for a server
s" self.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" unknown.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" false.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" between.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" below.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" nosigner.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" past.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
s" oldroot.test" visit
\ expect: error: the certificate of the server does not come from an authority that is trusted here
\ One part too many for the star
s" a.b.gate.test" 443 open-as
\ expect: error: the server does not know this name
s" other.test" 443 open-as
\ expect: error: the server does not know this name
446 open-secure  hear
\ expect: error: the encrypted data were changed on the way
done
447 open-secure  T{ hear s" hello" text= -> true }T
hear
\ expect: error: the server has ended the connection too early
done
\ ---- A bad network: segments get lost, arrive twice, damaged, or in another order.
0 value s  0 open-udp to s
: get ( -- text length ) 2000 s receive-udp if 2drop else s" nothing" then ;
: order ( text length -- text length ) gateway 9 s send-udp get ;
T{ s" tcp-trouble 2" order 2drop  448 open-secure echoed? done  s" tcp-trouble 0" order 2drop -> true }T
\ All memory comes back, and no connection is left.
: open-and-close ( -- ) 443 open-secure s" /plain" ask-page hear 2drop done ;
open-and-close
: lost-pages ( -- n ) pages-free  5 0 do open-and-close loop  pages-free - ;
T{ lost-pages 20 < -> true }T
normal-network
