\ Commands for the network

: .mac ( address -- )
  base @ >r hex
  6 0 do dup i + c@ dup 16 < if [char] 0 emit then 0 .r  i 5 < if [char] : emit then loop drop
  r> base ! ;
: .place ( address text length -- ) cr type ?dup if .address else ." none" then ;
: network ( -- )
  network-status { address mask gateway name-server mac }
  address s" address       " .place  mask s" network mask  " .place
  gateway s" gateway       " .place  name-server s" name server   " .place
  cr ." network card  " mac .mac cr ;

: host-name ( "name" -- text length )
  parse-name dup 0= abort" say which computer: its name or address" ;
: host ( "name" -- ) host-name find-address cr .address cr ;
: ping ( "name" -- ) \ asks a computer four times for an answer
  host-name find-address { address }
  4 0 do
    cr address .address ." : "
    address echo if ?dup if . ." ms" else ." less than 1 ms" then else ." no answer" then
    i 3 < if 200 ms then
  loop cr ;

export network ping host
