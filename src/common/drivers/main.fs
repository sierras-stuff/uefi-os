\ What drivers have in common with those who use them. The drivers themselves are in the folder drivers/, and
\ kernel/system/drivers.fs loads the ones whose hardware the computer has.

default-words system-words internals driver-words internals
include common/drivers/partitions.fs
include common/drivers/network-cards.fs
include common/drivers/clock.fs
