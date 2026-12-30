\ The server for the network, from frames up to connections. All that comes from outside is read here, in
\ user mode. Whoever uses the network sends messages to it (common/net/network.fs).

default-words system-words internals net-words internals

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
