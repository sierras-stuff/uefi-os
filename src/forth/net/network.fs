\ The network as others use it: the task that deals with what arrives, and commands.

\ ---- The task. It looks for frames whenever it is its turn, and at least every
\ millisecond, so the card needs no interrupts. It only looks at memory for that.

: handle-frame { frame length -- }
  length frame-header < if exit then
  frame frame-from to from-mac
  frame length frame-header /string      \ what is in it
  frame frame-kind net-w@ case
    kind-arp of handle-arp endof
    kind-ip of open-packet case
      protocol-icmp of handle-icmp endof
      protocol-udp of handle-udp endof
      protocol-tcp of handle-tcp endof
    endcase endof
    nip nip
  endcase ;
: next-one ( -- ) alone frame-waiting? if next-frame handle-frame frame-done then ;
: network-loop ( -- )
  forth                                  \ so that any other list can be forgotten
  begin
    queue-length 0 do next-one loop      \ more could keep the others waiting
    serve-connections
    wait-turn
  again ;

0 value network-task
: network-alive? ( -- flag ) network-task dup if task-exists? then ;
: start-network ( -- )
  undisturbed start-card
  network-alive? 0= if ['] network-loop start-task to network-task then ;

\ ---- For programs. All of them start the network if that has not happened.

: need-network ( -- ) start-network need-address ;
\ Without DHCP: the address of the OS, which bits are common to its network, who passes on what is
\ for other networks, and who knows names. The last two can be 0.
: set-address ( address mask gateway name-server -- )
  undisturbed to name-server to gateway to our-mask to our-address
  0 to renew-at  0 to lease-end ;
: use-address ( address mask gateway name-server -- ) start-network set-address ;

: find-address ( text length -- address )
  2dup text>address if nip nip exit then  need-network look-up ;
: send-udp ( text length address port socket -- )
  need-network  3 pick check-message  check-open  2 pick mac-for send-message ;
: open-tcp ( address port -- connection ) need-network connect ;
: send-tcp ( text length connection -- ) send-text ;

\ ---- Commands

: .mac ( address -- )
  base @ >r hex
  6 0 do dup i + c@ dup 16 < if [char] 0 emit then 0 .r  i 5 < if [char] : emit then loop drop
  r> base ! ;
: .place ( address text length -- ) cr type ?dup if .address else ." none" then ;
: network ( -- )
  need-network
  our-address s" our address   " .place  our-mask s" network mask  " .place
  gateway     s" gateway       " .place  name-server s" name server   " .place
  cr ." network card  " our-mac .mac cr ;

: host-name ( "name" -- text length )
  parse-name dup 0= abort" say which computer: its name or address" ;
: host ( "name" -- ) host-name find-address cr .address cr ;
: ping ( "name" -- ) \ asks a computer four times for an answer
  host-name find-address need-network { address }
  4 0 do
    cr address .address ." : "
    address echo if ?dup if . ." ms" else ." less than 1 ms" then else ." no answer" then
    i 3 < if 200 ms then
  loop cr ;

public need-network use-address find-address text>address .address
public open-udp close-udp send-udp receive-udp
public open-tcp close-tcp send-tcp receive-tcp network ping host
