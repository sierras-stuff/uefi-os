\ The network. The kernel has the card, a server in user mode the protocols (user/net), and what others use
\ is in common/net. All of it has one list of words.
\
\ Nothing is sent before a word needs the network.

default-words system-words internals
part net-words

include common/net/frames.fs
include kernel/net/card.fs
include kernel/net/frames.fs
