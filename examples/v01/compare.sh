#!/usr/bin/env bash
# Runs the formatter on every input in cases/ and compares its output and exit code with what is expected.
#   ./compare.sh                 builds the tool and runs it on .NET
#   ./compare.sh <command>...    runs another build of it, for example a native executable
# Exits with 0 if every case passes. Needs bash and diff; on Windows, Git Bash has both.
set -uo pipefail
caller=$PWD
cd "$(dirname "${BASH_SOURCE[0]}")"

# The same environment everywhere. See README.md, "Text".
export LC_ALL=C.UTF-8

if [ $# -eq 0 ]; then
    dotnet build JsonFormat/JsonFormat.csproj -c Release -m:2 --nologo -v quiet || exit 2
    set -- dotnet "$PWD/../../artifacts/v01/bin/JsonFormat/release/JsonFormat.dll"
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
passed=0
failed=0

# check <name> <expected exit code> <input> <expected output> <command>...
check() {
    local name=$1 code=$2 input=$3 expected=$4
    shift 4
    (cd "$caller" && "$@") <"$input" >"$work/output" 2>"$work/errors"
    local actual=$?
    # The tool writes the line ends of the system, so those of Windows are not a difference.
    if [ $actual -eq "$code" ] && [ ! -s "$work/errors" ] && diff --strip-trailing-cr -u "$expected" "$work/output" >"$work/diff"; then
        passed=$((passed + 1))
    else
        failed=$((failed + 1))
        echo "FAILED $name: exit code $actual, expected $code"
        cat "$work/diff" "$work/errors" 2>/dev/null
    fi
    : >"$work/diff"
}

for input in cases/valid/*.json; do
    input=$PWD/$input
    check "$input" 0 "$input" "${input%.json}.expected" "$@"
    # Formatting a formatted text changes nothing.
    check "$input (again)" 0 "${input%.json}.expected" "${input%.json}.expected" "$@"
done

for input in cases/invalid/*.json; do
    input=$PWD/$input
    check "$input" 1 "$input" "${input%.json}.expected" "$@"
done

# The deepest input that is allowed. cases/invalid/too_deep.json has one level more.
levels=512
printf '%*s' $levels '' | tr ' ' '[' >"$work/deep"
printf '%*s' $levels '' | tr ' ' ']' >>"$work/deep"
for ((i = 0; i < levels - 1; i++)); do printf '%*s[\n' $((2 * i)) ''; done >"$work/deep.expected"
printf '%*s[]\n' $((2 * (levels - 1))) '' >>"$work/deep.expected"
for ((i = levels - 2; i >= 0; i--)); do printf '%*s]\n' $((2 * i)) ''; done >>"$work/deep.expected"
check "$levels levels" 0 "$work/deep" "$work/deep.expected" "$@"

echo "$passed passed, $failed failed"
[ $failed -eq 0 ]
