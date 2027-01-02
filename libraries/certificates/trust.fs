\ Whether a server is the one that it claims to be: its certificate is for this name and for today, and was signed by an authority that is
\ trusted here, or by somebody to whom such an authority has given that right.
\
\   forget-sent                                    \ before the first certificate
\   address length add-sent                        \ each certificate that the server sends. The first one is its own
\   name length check-server                       \ an error if there is any doubt
\   0 nth-sent                                     \ the certificate of the server, for its key
\
\ The texts of the certificates have to stay in memory until then.

\ ---- The authorities. The file has one certificate after the other. Only the one with the right name is read completely.

0 value authorities  0 value authorities-length
: use-authorities ( address length -- ) to authorities-length to authorities ;
: need-authorities ( -- )
  authorities 0= if s" authorities/authorities.der" on-system read-file use-authorities then ;

\ ---- What the server has sent

8 certificate-size table: nth-sent
0 value sent-count
: forget-sent ( -- ) 0 to sent-count ;
: unusable ( -- ) true abort" the server sent a certificate that cannot be read" ;
: add-sent { address length -- }
  sent-count 20 = abort" the server sent too many certificates"
  address length  sent-count ['] nth-sent need-entry  read-certificate
  \ Others than the first one may be superfluous, so they are only left out.
  if 1 +to sent-count else sent-count 0= if unusable then then ;

\ ---- Times. The clock of a computer can show the local time, and that of a certificate is UTC, so one day more is allowed.

0 value earliest  0 value latest
: as-time ( year month day -- n ) >r swap 100 * + 100 * r> + 1000000 * ;
: month-days { year month -- n }
  month 2 = if year 4 mod 0= year 100 mod 0<> and year 400 mod 0= or if 29 else 28 then exit then
  month 4 = month 6 = or month 9 = or month 11 = or if 30 else 31 then ;
: day-before { year month day -- year month day }
  day 1 > if year month day 1- exit then
  month 1 > if year month 1- 2dup month-days else year 1- 12 31 then ;
: day-after { year month day -- year month day }
  day year month month-days < if year month day 1+ exit then
  month 12 < if year month 1+ 1 else year 1+ 1 1 then ;
: set-times { seconds minutes hours day month year -- }
  hours 100 * minutes + 100 * seconds +
  year month day day-before as-time over + to earliest
  year month day day-after as-time + to latest ;
: too-early? ( certificate -- flag ) cert-from @ latest > ;
: too-late? ( certificate -- flag ) cert-until @ earliest < ;
: in-time? ( certificate -- flag ) dup too-early? swap too-late? or 0= ;

\ ---- Names. A star stands for exactly one part at the beginning, and two other parts have to follow.

: dots { text length -- n } 0 length 0 ?do text i + c@ [char] . = if 1+ then loop ;
: after-dot ( text length -- text length ) begin dup while over c@ [char] . <> while 1- swap 1+ swap repeat then ;
: fits? { name length wanted wanted-length -- flag }
  wanted-length 0= if false exit then
  length 2 > if name c@ [char] * = name 1+ c@ [char] . = and if
    wanted c@ [char] . = if false exit then
    wanted wanted-length after-dot  name 1+ length 1-  2over 2over text= >r 2drop dots 1 > r> and exit
  then then
  name length wanted wanted-length text= ;

130 constant name-of-site                $87 constant name-in-numbers
create address-bytes 4 allot
: has-name? { certificate name length | numbers? next end -- flag }
  name length text>address to numbers?  numbers? if address-bytes net-l! then
  certificate cert-names pair@ over + to end to next
  begin next end < while
    next end over - use-elements  next-kind dup element  der-at to next
    rot dup name-of-site = if drop numbers? 0= if name length fits? else 2drop false then
    else name-in-numbers = numbers? and if address-bytes 4 same-data? else 2drop false then then
    if true exit then
  repeat false ;

\ ---- The way to an authority

\ Checking a signature takes time, so a server cannot ask for any number of them.
60 constant most-checks
0 value checks
: signed-it? { certificate issuer -- flag }
  certificate cert-issuer pair@ issuer cert-subject pair@ same-data? 0= if false exit then
  1 +to checks  checks most-checks > if false exit then
  certificate issuer signed-by? ;
\ DEPTH is how many authorities are already below this one.
: may-sign? { issuer depth -- flag }
  issuer cert-authority @ 0= issuer cert-strange @ or issuer cert-for-servers @ 0= or if false exit then
  issuer in-time? 0= if false exit then
  issuer cert-below @ dup 0< swap depth >= or ;

certificate-size buffer: authority
\ The next certificate of the list, if it can be used. Very old ones may have a form that cannot be read here.
: trusted-issuer? { certificate depth | here next end -- flag }
  authorities to next  next authorities-length + to end
  begin next end < while
    next to here  next end over - use-elements  der-sequence element 2drop  der-at to next
    here next over - authority read-certificate if
      certificate authority signed-it? if authority depth may-sign? if true exit then then
    then
  repeat false ;

: leads-to-trust? { certificate depth -- flag } \ also through the certificates that the server has sent
  certificate depth trusted-issuer? if true exit then
  depth sent-count >= if false exit then
  sent-count 1 ?do
    certificate i nth-sent signed-it? if
      i nth-sent depth may-sign? if
        i nth-sent depth 1+ recurse if true exit then
      then
    then
  loop false ;

: check-server { name length | site -- }
  sent-count 0= if unusable then  need-authorities
  time&date set-times  0 to checks  0 nth-sent to site
  site name length has-name? 0= abort" the certificate of the server is for other names"
  site too-early? abort" the certificate of the server is not valid yet, or the clock of this computer is wrong"
  site too-late? abort" the certificate of the server has expired, or the clock of this computer is wrong"
  site cert-strange @ site cert-for-servers @ 0= or abort" the certificate is not meant for a server"
  site 0 leads-to-trust? 0= abort" the certificate of the server does not come from an authority that is trusted here" ;

export forget-sent add-sent nth-sent check-server use-authorities
