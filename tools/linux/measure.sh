#!/bin/bash
# Measures whole processes on Linux x64: SafeSharp at O3, Rust and .NET with the same source, for the programs of
# tests/SafeSharp.Benchmarks/programs that are named (docs/benchmarks.md).
#
#   tools/linux/measure.sh [runs] program...     for example: tools/linux/measure.sh 15 TextJoins TextCopies
#
# Prints a line for each program and side with the median, the smallest and the largest time in milliseconds. The sides
# alternate. Every run must end with status 42. Build src/SafeSharp.Cli for Release first, and set SAFESHARP_LLVM_BIN
# (bootstrap.sh). SAFESHARP_CLI can name another build of the compiler. Needs rustc and the .NET SDK of global.json.

set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cli=${SAFESHARP_CLI:-$root/src/SafeSharp.Cli/bin/Release/net11.0/safesharp.dll}
runs=15
if [[ ${1:-} =~ ^[0-9]+$ ]]; then runs=$1; shift; fi

work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
fail() { echo "measure: $*" >&2; exit 1; }

find_source() {
    for file in "$root/tests/SafeSharp.Benchmarks/programs/$1" "$root/examples/m4/$1"; do
        if [[ -f $file ]]; then echo "$file"; return; fi
    done
    fail "no $1"
}

cp "$root/global.json" "$work/"
for program in "$@"; do
    source=$(find_source "$program.cs")
    folder=$work/$program; mkdir -p "$folder/net"
    dotnet "$cli" build "$source" --opt 3 -o "$folder/safesharp" >/dev/null
    { cat "$(find_source "$program.rs")"; echo 'fn main() { std::process::exit(program()); }'; } > "$folder/program.rs"
    rustc --edition 2024 -C opt-level=3 --cap-lints allow -o "$folder/rust" "$folder/program.rs"
    cp "$source" "$folder/net/Program.cs"
    cat > "$folder/net/app.csproj" <<'PROJECT'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable><InvariantGlobalization>true</InvariantGlobalization></PropertyGroup>
</Project>
PROJECT
    (cd "$folder/net" && dotnet build -c Release -o out --nologo -v q >/dev/null) || fail "$program does not build with .NET"

    for ((run = 0; run < runs; run++)); do
        for side in safesharp rust net; do
            command=("$folder/$side"); [[ $side == net ]] && command=("$folder/net/out/app")
            begin=$(date +%s%N); status=0; DOTNET_ROOT=$(dirname "$(readlink -f "$(command -v dotnet)")") "${command[@]}" || status=$?; end=$(date +%s%N)
            [[ $status == 42 ]] || fail "$program, $side: status $status"
            echo $(((end - begin) / 1000)) >> "$folder/$side.times"
        done
    done

    for side in safesharp rust net; do
        sort -n "$folder/$side.times" | awk -v name="$program $side" \
            '{ t[NR] = $1 / 1000 } END { printf "%-24s median %8.1f   min %8.1f   max %8.1f\n", name, t[int((NR + 1) / 2)], t[1], t[NR] }'
    done
done
