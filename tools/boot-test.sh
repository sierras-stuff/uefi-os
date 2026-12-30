#!/bin/sh
# Boots the OS without a display and checks that it reaches the end of
# kernel_main. Usage: boot-test.sh LOG QEMU-FLAGS...
log=$1
shift
rm -f "$log"

"${QEMU:-qemu-system-x86_64}" "$@" -display none -monitor none \
    -serial "file:$log" &
qemu=$!
trap 'kill $qemu 2>/dev/null' EXIT

tries=0
while [ $tries -lt 60 ]; do
    if grep -q '^Ready\.' "$log" 2>/dev/null; then
        echo "PASS: booted to the kernel"
        exit 0
    fi
    # An exception report ends with this line.
    if grep -q '^System halted' "$log" 2>/dev/null; then
        break
    fi
    kill -0 $qemu 2>/dev/null || break
    sleep 0.5
    tries=$((tries + 1))
done

echo "FAIL: the kernel did not report ready. Serial output:"
cat "$log"
exit 1
