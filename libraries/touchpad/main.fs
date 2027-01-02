\ Touchpads that report where each finger is. The system turns that into what a mouse would do, as such a touchpad leaves
\ everything to it. The driver only fetches the reports, so this works for any bus.

default-words hid-words
part touchpad-words

include libraries/touchpad/reports.fs
include libraries/touchpad/fingers.fs
