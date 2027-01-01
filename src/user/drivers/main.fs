\ What drivers need, and what they share with other servers. It is loaded before the first drivers start, as their processes only have the words
\ that exist at that time.

default-words system-words internals driver-words internals
include user/drivers/registers.fs
include user/drivers/partitions.fs
include user/drivers/network-cards.fs
