\ The network, from the card up to connections, and the commands for it.
\
\ Nothing is sent before a word needs the network (see network.fs).

default-words system-words internals
part net-words

include kernel/net/card.fs
include kernel/net/messages.fs
include kernel/net/ethernet.fs
include kernel/net/ip.fs
include kernel/net/udp.fs
include kernel/net/dhcp.fs
include kernel/net/dns.fs
include kernel/net/tcp.fs
include kernel/net/tcp-send.fs
include kernel/net/tcp-receive.fs
include kernel/net/connect.fs
include kernel/net/network.fs
include kernel/net/dig.fs
