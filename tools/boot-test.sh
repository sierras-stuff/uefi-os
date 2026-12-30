#!/bin/sh
# Boots the OS without a display, types tests/forth.fs into it over the serial
# port, and checks what comes back. Usage: boot-test.sh LOG QEMU-FLAGS...
tests=$(dirname "$0")/../tests/forth.fs
log=$1
shift
: >"$log"

# Waits up to 30 seconds for a line that matches a pattern.
wait_for() {
    tries=0
    while ! grep -q "$1" "$log"; do
        # Exception reports and kernel panics end with this line.
        grep -q '^System halted' "$log" && return 1
        [ $tries -lt 300 ] || return 1
        sleep 0.1
        tries=$((tries + 1))
    done
}

type_tests() {
    wait_for '^Forth is ready' || return
    cat "$tests"
    wait_for '^[0-9]* \(tests passed\|TESTS FAILED\)' || return
    # Ctrl-C has to stop an endless loop.
    printf ': spin begin again ;\nspin\n'
    sleep 0.5
    printf '\003'
    wait_for '^stopped' || return
    printf 'cr ." still alive"\n'
    wait_for '^still alive'
}

fail() {
    echo "FAIL: $1. Full output: $log"
    tail -n 20 "$log"
    exit 1
}

type_tests | "${QEMU:-qemu-system-x86_64}" "$@" -display none -monitor none \
    -serial stdio >"$log" 2>"$log.errors" &
qemu=$!
trap 'kill $qemu 2>/dev/null' EXIT

wait_for '^Forth is ready' || fail "did not boot"
wait_for '^[0-9]* tests passed' || fail "Forth tests did not pass"
sed -n 's/^\\ expect: //p' "$tests" | while IFS= read -r expected; do
    tr -d '\r' <"$log" | grep -qxF -- "$expected" ||
        { echo "missing: $expected"; exit 1; }
done || fail "an expected line did not appear"
# An error that nobody expected may have skipped the rest of a test.
[ "$(grep -c '^error: ' "$log")" = "$(grep -c '^\\ expect: error: ' "$tests")" ] ||
    fail "there were unexpected errors: $(grep '^error: ' "$log")"
wait_for '^still alive' || fail "Ctrl-C did not stop a loop"

echo "PASS: $(tr -d '\r' <"$log" | grep '^[0-9]* tests passed')," \
     "errors and Ctrl-C handled"
