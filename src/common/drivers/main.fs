\ What the clock driver has in common with the words that use it. The drivers themselves are in the folder drivers/, and
\ kernel/system/drivers.fs loads the ones whose hardware the computer has.

default-words system-words internals driver-words internals
include common/drivers/clock.fs
