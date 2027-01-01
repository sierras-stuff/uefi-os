\ What drivers share with other servers. It is loaded before the first drivers start, as their processes only have the words
\ that exist at that time.

default-words system-words internals driver-words internals
include user/drivers/network-cards.fs
