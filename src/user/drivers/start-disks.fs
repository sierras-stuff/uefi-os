\ Starts the drivers for disks and USB, and adds the disks that they find to the list. These words run in the kernel. The order
\ decides which numbers the disks get.

: use-sata ( -- ) $010601 find-device dup 0< if drop exit then  sata-disk swap sata-driver add-disk-driver ;
: use-usb { | server -- }
  usb-controllers 0 ?do
    usb-drivers i cells + @ to server
    server i usb-controller usb-server !  usb-disk i usb-controller usb-pci @ server add-disk-driver
  loop ;
: use-nvme { | device n -- }
  -1 to device
  begin device next-device to device  device 0< 0=  n max-nvme < and while
    device device-class $010802 = if nvme-disk device nvme-drivers n cells + @ add-disk-driver  1 +to n then
  repeat ;
\ A driver of USB has more to do than to answer messages.
: watch-usb ( -- ) usb-controllers 0 ?do i usb-controller usb-server @ watch-server loop ;
use-sata use-usb use-nvme
watch-usb find-disks
