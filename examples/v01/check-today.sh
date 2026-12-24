#!/usr/bin/env bash
# Runs 'safesharp check' on the flagship, in the three rounds that DIAGNOSTICS.md describes, and prints every diagnostic
# with its place in the original file (round 1) or in the changed copy (rounds 2 and 3).
#   ./check-today.sh <safesharp.dll>
# 'check' takes one file today, so the files of the tool and the stand-in for SafeSharp.Core are joined into one. Every
# line keeps its content and its order, except that all 'using' lines move to line 1, and 'namespace N;' becomes
# 'namespace N {', which is closed on the last line of the file. Needs bash, awk and patch.
set -euo pipefail
safesharp=$(realpath "$1")
cd "$(dirname "${BASH_SOURCE[0]}")"
work=$PWD/../../artifacts/v01/today
rm -rf "$work"
mkdir -p "$work"
cp -r JsonFormat SafeSharp.Core "$work"

check() {
    local files=(JsonFormat/*.cs SafeSharp.Core/*.cs) file map= offset=1 status=0
    {
        grep -h '^using ' "${files[@]}" | sort -u | tr '\n' ' '
        echo
        for file in "${files[@]}"; do
            sed -e 's/^using .*//' -e 's/^\(namespace .*\);$/\1 {/' -e '$s/$/ }/' "$file"
        done
    } >joined.cs
    for file in "${files[@]}"; do
        map+="$offset $file"$'\n'
        offset=$((offset + $(wc -l <"$file")))
    done

    dotnet "$safesharp" check joined.cs 2>diagnostics.txt || status=$?
    awk -v map="$map" '
        BEGIN {
            n = split(map, entries, "\n") - 1
            for (i = 1; i <= n; i++) { split(entries[i], e, " "); before[i] = e[1]; name[i] = e[2] }
        }
        match($0, /\([0-9]+,[0-9]+\): /) {
            split(substr($0, RSTART + 1, RLENGTH - 4), at, ",")
            for (i = n; i > 1 && before[i] >= at[1]; i--) { }
            print name[i] "(" at[1] - before[i] "," at[2] "): " substr($0, RSTART + RLENGTH)
            next
        }
        { print }' diagnostics.txt
    echo "exit code $status"
}

today=$PWD/today
cd "$work"
echo "== Round 1: the flagship as it is"
check
echo "== Round 2: with stand-ins for everything that round 1 rejects"
patch -s -p0 <"$today/1-stand-ins.patch"
check
echo "== Round 3: and with other properties"
patch -s -p0 <"$today/2-properties.patch"
check
