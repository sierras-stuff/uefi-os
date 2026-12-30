\ The network, from the card up to connections, and the commands for it.
\
\ Nothing is sent before a word needs the network (see network.fs).

default-words system-words internals
part net-words

include net/card.fs
include net/messages.fs
include net/ethernet.fs
include net/ip.fs
include net/udp.fs
include net/dhcp.fs
include net/dns.fs
include net/tcp.fs
include net/tcp-send.fs
include net/tcp-receive.fs
include net/connect.fs
include net/network.fs
include net/dig.fs
