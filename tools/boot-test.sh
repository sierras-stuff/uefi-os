#!/bin/sh
# Boots the OS without a display, types tests into it over the serial port, and
# checks what comes back, and shuts it down. A second start checks that saved
# files are still there.
# Usage: boot-test.sh LOG QEMU-FLAGS...
directory=$(dirname "$0")/../tests
first_log=$1
shift
qemu=

# Waits up to 30 seconds for a line that matches a pattern.
wait_for() {
    tries=0
    while ! grep -q "$1" "$log"; do
        # Exception reports and kernel panics end with this line.
        grep -q '^System halted\|^[0-9]* *TESTS FAILED' "$log" && return 1
        [ $tries -lt 300 ] || return 1
        sleep 0.1
        tries=$((tries + 1))
    done
}

type_tests() {
    wait_for '^Forth is ready' || return
    # The desktop comes first. The tests are for the text prompt.
    printf 'cr ." starts with the desktop:" canvas? .\n'
    printf 'console\n'
    cat "$tests"
    wait_for '^[0-9]* tests passed\|TESTS FAILED' || return
    # Ctrl-C has to stop an endless loop.
    printf ': spin begin again ;\nspin\n'
    sleep 0.5
    printf '\003'
    wait_for '^stopped' || return
    printf 'cr ." still alive"\n'
    wait_for '^still alive' || return
    # And one in machine code, which never gets back to the interpreter.
    printf 'code hang .x: jmp .x end-code\n: hang2 hang ; code hang3 call hang2 ret end-code\nhang3\n'
    sleep 0.5
    printf '\003'
    printf 'cr ." and again"\n'
    wait_for '^and again' || return
    # A task that lets no other one run is stopped as well.
    printf ': hog alone begin again ;\n'"' hog start-task drop pause"'\n'
    sleep 0.5
    printf '\003'
    printf 'cr ." the hog has gone"\n'
    wait_for '^the hog has gone' || return
    # From here on, a busy task is in the background. It must survive Ctrl-C.
    printf "' spin start-task constant spinner\n spin\n"
    sleep 0.5
    printf '\003'
    printf 'cr spinner task-exists? . ." is the background task"\n'
    wait_for '^-1 is the background task' || return
    # Ctrl-C in the desktop does not end it.
    printf 'gui\n'
    printf 'cr ." the desktop answers"\n'
    wait_for '^the desktop answers' || return
    # Ctrl-C stops a command there, too.
    printf 'spin\n'
    sleep 0.5
    printf '\003'
    printf 'cr ." the window answers"\n'
    wait_for '^the window answers' || return
    sleep 1
    # Not even if it comes between KEY? and KEY of a window, as these always let it.
    printf 'variable drawn\n'
    printf ': slow-window 1 drawn +! 200 ms key? if 300 ms key pass-key then ;\n'
    printf "' slow-window open-window\n"
    sleep 0.5
    # It sees this within 200 ms, and takes it 300 ms after that.
    printf 'x'
    sleep 0.25
    printf '\003'
    sleep 1
    printf '\bcr drawn @ 600 ms drawn @ <> . ." is the open window"\n'
    wait_for '^-1 is the open window' || return
    printf '\033\003'
    sleep 0.5
    printf 'cr ." the desktop is still there:" canvas? .\n'
    printf 'new\nshutdown\n'
}

stop() {
    [ -z "$qemu" ] || { kill "$qemu"; wait "$qemu"; } 2>/dev/null
    qemu=
}
trap stop EXIT

fail() {
    echo "FAIL: $tests: $1. Full output: $log"
    tail -n 20 "$log"
    exit 1
}

# run TESTS LOG QEMU-FLAGS...
run() {
    tests=$1
    log=$2
    shift 2
    : >"$log"

    type_tests | "${QEMU:-qemu-system-x86_64}" "$@" -display none \
        -monitor none -serial stdio >"$log" 2>"$log.errors" &
    qemu=$!

    wait_for '^Forth is ready' || fail "did not boot"
    wait_for '^[0-9]* tests passed' || fail "Forth tests did not pass"
    sed -n 's/^\\ expect: //p' "$tests" | while IFS= read -r expected; do
        tr -d '\r' <"$log" | grep -qxF -- "$expected" ||
            { echo "missing: $expected"; exit 1; }
    done || fail "an expected line did not appear"
    # An error that nobody expected may have skipped the rest of a test.
    [ "$(grep -c '^error: ' "$log")" = \
      "$(grep -c '^\\ expect: error: \|^\\ expect some error' "$tests")" ] ||
        fail "there were unexpected errors: $(grep '^error: ' "$log")"
    wait_for '^still alive' || fail "Ctrl-C did not stop a loop"

    wait_for '^starts with the desktop:-1' || fail "it did not start the desktop"
    wait_for '^and again' || fail "Ctrl-C did not stop machine code"
    wait_for '^the hog has gone' || fail "Ctrl-C did not stop a greedy task"
    wait_for '^-1 is the background task' || fail "Ctrl-C hit the wrong task"
    wait_for '^the desktop answers' || fail "the desktop did not answer"
    wait_for '^the window answers' || fail "Ctrl-C did not stop a command there"
    wait_for '^-1 is the open window' || fail "Ctrl-C closed a window"
    wait_for '^the desktop is still there:-1' || fail "Ctrl-C ended the desktop"

    # QEMU ends by itself when the OS turns the computer off.
    (sleep 10; kill "$qemu") >/dev/null 2>&1 &
    watchdog=$!
    wait "$qemu" || fail "it did not shut down"
    kill $watchdog
    qemu=
    echo "PASS: $(basename "$tests"):" \
         "$(tr -d '\r' <"$log" | grep '^[0-9]* tests passed')"
}

run "$directory/forth.fs" "$first_log" "$@"
run "$directory/restart.fs" "$first_log.restart" "$@"
