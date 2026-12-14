#!/usr/bin/env bash
# Tests for client/osu.Desktop/Updater/ritsu-mac-update.sh.
#
# Runs on Git Bash (Windows) or macOS. Archives are built with Python because
# zip may be missing. `open` and `mv` are replaced by fakes on PATH, so no
# application is launched and a failing move can be forced portably.
# Every scenario works in its own directory under a temporary root that is
# removed on exit.

set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SCRIPT="$ROOT/client/osu.Desktop/Updater/ritsu-mac-update.sh"

if python -c 'import zipfile' >/dev/null 2>&1; then
    PY=python
elif python3 -c 'import zipfile' >/dev/null 2>&1; then
    PY=python3
else
    echo "test-mac-update: Python 3 is required to build the test archives" >&2
    exit 2
fi

WORK="$(mktemp -d "${TMPDIR:-/tmp}/ritsu-mac-test.XXXXXX")" || exit 2
SLEEP_PID=
cleanup() {
    if [ -n "$SLEEP_PID" ]; then
        kill "$SLEEP_PID" 2>/dev/null
        wait "$SLEEP_PID" 2>/dev/null
    fi
    rm -rf -- "$WORK"
}
trap cleanup EXIT

FAKEBIN="$WORK/fakebin"
OPEN_LOG="$WORK/open.log"
CHMOD_LOG="$WORK/chmod.log"
REAL_MV="$(command -v mv)"
REAL_CHMOD="$(command -v chmod)"
mkdir -p "$FAKEBIN"

# Fake open: records its arguments instead of launching anything.
cat > "$FAKEBIN/open" <<'FAKE'
#!/bin/bash
printf -- '--open--\n' >> "$RITSU_TEST_OPEN_LOG"
for a in "$@"; do printf '%s\n' "$a" >> "$RITSU_TEST_OPEN_LOG"; done
FAKE

# Fake mv: fails when a source or destination contains RITSU_TEST_FAIL_MV.
cat > "$FAKEBIN/mv" <<'FAKE'
#!/bin/bash
if [ -n "${RITSU_TEST_FAIL_MV:-}" ]; then
    for a in "$@"; do
        case "$a" in
            *"$RITSU_TEST_FAIL_MV"*) echo "fake mv: refusing $a" >&2; exit 1 ;;
        esac
    done
fi
exec "$RITSU_TEST_REAL_MV" "$@"
FAKE

# Fake chmod: logs its arguments, then runs the real chmod. Git Bash on NTFS
# does not expose the execute bit set by chmod, so the log is the evidence.
cat > "$FAKEBIN/chmod" <<'FAKE'
#!/bin/bash
printf '%s\n' "$*" >> "$RITSU_TEST_CHMOD_LOG"
exec "$RITSU_TEST_REAL_CHMOD" "$@"
FAKE
chmod +x "$FAKEBIN/open" "$FAKEBIN/mv" "$FAKEBIN/chmod"

PASS=0
FAILS=0

check() { # description, command...
    local desc="$1"
    shift
    if "$@"; then
        PASS=$((PASS + 1))
        echo "ok   - $desc"
    else
        FAILS=$((FAILS + 1))
        echo "FAIL - $desc"
    fi
}

# make_archive <zip> <mode: good|noapp>
make_archive() {
    (cd "$(dirname -- "$1")" && "$PY" - "$(basename -- "$1")" "$2") <<'PY'
import sys
import zipfile

out, kind = sys.argv[1], sys.argv[2]
base = 'Ritsu-9.9.9-osx-x64'
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
    if kind == 'noapp':
        zf.writestr(base + '/README.txt', 'no application in this archive')
    else:
        plist = b'<?xml version="1.0"?><plist version="1.0"><dict></dict></plist>'
        # Mode 0644 on purpose: the script itself must make the binary executable.
        binary = zipfile.ZipInfo(base + '/Ritsu.app/Contents/MacOS/ritsu')
        binary.external_attr = 0o100644 << 16
        zf.writestr(binary, b'#!/bin/sh\necho NEW BINARY\n')
        zf.writestr(base + '/Ritsu.app/Contents/Info.plist', plist)
        zf.writestr(base + '/README.txt', 'archive used by the tests')
PY
}

# truncate_file <zip>: keep only the first half of the archive.
truncate_file() {
    (cd "$(dirname -- "$1")" && "$PY" - "$(basename -- "$1")") <<'PY'
import sys
path = sys.argv[1]
data = open(path, 'rb').read()
open(path, 'wb').write(data[:len(data) // 2])
PY
}

# make_app <Ritsu.app dir>: an installed application whose binary says OLD.
make_app() {
    mkdir -p "$1/Contents/MacOS"
    printf '#!/bin/sh\necho OLD BINARY\n' > "$1/Contents/MacOS/ritsu"
    printf 'old plist' > "$1/Contents/Info.plist"
    chmod 644 "$1/Contents/MacOS/ritsu"
}

# run_update <pid> <archive> <app>: run the script with the fakes first on PATH.
run_update() {
    : > "$OPEN_LOG"
    : > "$CHMOD_LOG"
    PATH="$FAKEBIN:$PATH" \
        RITSU_TEST_REAL_MV="$REAL_MV" \
        RITSU_TEST_REAL_CHMOD="$REAL_CHMOD" \
        RITSU_TEST_CHMOD_LOG="$CHMOD_LOG" \
        RITSU_TEST_OPEN_LOG="$OPEN_LOG" \
        RITSU_TEST_FAIL_MV="${FAIL_MV:-}" \
        bash "$SCRIPT" "$@" 2>"$WORK/stderr.txt"
}

dead_pid() {
    sleep 0 &
    local pid=$!
    wait "$pid" 2>/dev/null
    echo "$pid"
}

is_old() { grep -q 'echo OLD BINARY' "$1/Contents/MacOS/ritsu" 2>/dev/null; }
is_new() { grep -q 'echo NEW BINARY' "$1/Contents/MacOS/ritsu" 2>/dev/null; }
no_leftovers() { # parent directory: no .previous, no temporary update directory
    [ ! -e "$1/Ritsu.app.previous" ] && [ -z "$(ls -A "$1" | grep '^\.ritsu-update\.')" ]
}
open_called_with() { # app path: exactly one open call, with that path
    [ "$(grep -c '^--open--$' "$OPEN_LOG")" -eq 1 ] && grep -Fxq -- "$1" "$OPEN_LOG"
}
open_not_called() { [ ! -s "$OPEN_LOG" ]; }
exits_nonzero() { [ "$1" -ne 0 ]; }

if [ ! -f "$SCRIPT" ]; then
    echo "test-mac-update: script not found: $SCRIPT"
fi

# (a) successful replacement
D="$WORK/a"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" good
DEAD="$(dead_pid)"
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "a: exit 0 on success" [ "$RC" -eq 0 ]
check "a: new binary installed" is_new "$D/Ritsu.app"
check "a: chmod +x applied to the new binary" grep -q '^+x .*Contents/MacOS/ritsu$' "$CHMOD_LOG"
if [ "$(uname -s)" = Darwin ]; then
    check "a: installed binary is executable (macOS)" [ -x "$D/Ritsu.app/Contents/MacOS/ritsu" ]
fi
check "a: no .previous or temporary directory left" no_leftovers "$D"
check "a: open called once on the app" open_called_with "$D/Ritsu.app"

# (b) truncated archive: old application untouched and not relaunched
D="$WORK/b"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" good; truncate_file "$D/update.zip"
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "b: truncated archive gives non-zero exit" exits_nonzero "$RC"
check "b: old application intact" is_old "$D/Ritsu.app"
check "b: no .previous or temporary directory left" no_leftovers "$D"
check "b: open not called" open_not_called

# (c) archive without Ritsu.app
D="$WORK/c"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" noapp
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "c: archive without Ritsu.app gives non-zero exit" exits_nonzero "$RC"
check "c: old application intact" is_old "$D/Ritsu.app"
check "c: no .previous or temporary directory left" no_leftovers "$D"
check "c: open not called" open_not_called

# (d) path with a space and an apostrophe
D="$WORK/Jeux d'Ana"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" good
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "d: exit 0 with space and apostrophe in path" [ "$RC" -eq 0 ]
check "d: new binary installed" is_new "$D/Ritsu.app"
check "d: no .previous or temporary directory left" no_leftovers "$D"
check "d: open called on the app" open_called_with "$D/Ritsu.app"

# (e) the move of the new application fails: old one is restored
D="$WORK/e"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" good
FAIL_MV=/extract/ run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
FAIL_MV=
check "e: non-zero exit when the move fails" exits_nonzero "$RC"
check "e: old application restored" is_old "$D/Ritsu.app"
check "e: no .previous or temporary directory left" no_leftovers "$D"
check "e: open not called" open_not_called

# (f) an existing .previous is never deleted or overwritten
D="$WORK/f"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_app "$D/Ritsu.app.previous"
printf 'keep me' > "$D/Ritsu.app.previous/Contents/Info.plist"
make_archive "$D/update.zip" good
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "f: non-zero exit when .previous exists" exits_nonzero "$RC"
check "f: old application intact" is_old "$D/Ritsu.app"
check "f: existing .previous untouched" [ "$(cat "$D/Ritsu.app.previous/Contents/Info.plist")" = "keep me" ]
check "f: open not called" open_not_called

# (g) the application still runs after the bounded wait: nothing is touched
D="$WORK/g"; mkdir -p "$D"; make_app "$D/Ritsu.app"; make_archive "$D/update.zip" good
sleep 30 &
SLEEP_PID=$!
RITSU_MAC_WAIT_LIMIT=2 run_update "$SLEEP_PID" "$D/update.zip" "$D/Ritsu.app"; RC=$?
kill "$SLEEP_PID" 2>/dev/null; wait "$SLEEP_PID" 2>/dev/null; SLEEP_PID=
check "g: non-zero exit when the process does not quit" exits_nonzero "$RC"
check "g: the script reports the wait timeout" grep -q 'did not quit' "$WORK/stderr.txt"
check "g: old application intact" is_old "$D/Ritsu.app"
check "g: no .previous or temporary directory left" no_leftovers "$D"
check "g: open not called" open_not_called

# (h) application missing: the new one is installed, nothing is renamed
D="$WORK/h"; mkdir -p "$D"; make_archive "$D/update.zip" good
run_update "$DEAD" "$D/update.zip" "$D/Ritsu.app"; RC=$?
check "h: exit 0 when the application was missing" [ "$RC" -eq 0 ]
check "h: new binary installed" is_new "$D/Ritsu.app"
check "h: open called on the app" open_called_with "$D/Ritsu.app"

# (i) bad arguments
D="$WORK/i"; mkdir -p "$D"
run_update "$DEAD" "$D/missing.zip" "$D/Ritsu.app"; RC=$?
check "i: missing archive gives non-zero exit" exits_nonzero "$RC"
run_update "not-a-pid" "$D/missing.zip" "$D/Ritsu.app"; RC=$?
check "i: invalid pid gives non-zero exit" exits_nonzero "$RC"

echo
echo "$PASS passed, $FAILS failed"
[ "$FAILS" -eq 0 ]
