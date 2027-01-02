\ The commands NETWORK, HOST, PING and DIG. They run in a process of their own, as do all commands of applications. So
\ whatever another computer sends is only read there.

default-words system-words internals net-words internals
part network-commands

include applications/internet/network/commands.fs
include applications/internet/network/dig.fs
