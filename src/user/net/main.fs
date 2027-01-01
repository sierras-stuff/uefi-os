\ The network, as a server in user mode, which has the protocols from frames up to connections. All
\ that comes from outside is read here. Whoever uses the network sends messages to it (common/net/network.fs). It uses the driver of
\ the network card (common/drivers/network-cards.fs).
\ All files about the network have one list of words.
\
\ Nothing is sent before a word needs the network.

default-words driver-words internals system-words internals
part net-words

include common/net/requests.fs
include user/net/messages.fs
include user/net/frames.fs
include user/net/ethernet.fs
include user/net/ip.fs
include user/net/handles.fs
include user/net/udp.fs
include user/net/dhcp.fs
include user/net/dns.fs
include user/net/tcp.fs
include user/net/tcp-send.fs
include user/net/tcp-receive.fs
include user/net/connect.fs
include user/net/server.fs
