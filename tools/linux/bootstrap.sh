#!/bin/bash
# Prepares LLVM 19.1.0 for the Linux x64 target of ADR-0015 (docs/decisions/ADR-0015-linux-x64-target.md).
#
#   tools/linux/bootstrap.sh              checks the LLVM pack and prints the variables to set
#   tools/linux/bootstrap.sh test [args]  the same, then `dotnet test SafeSharp.slnx [args]` with a core file size
#                                         limit of 1 byte, so that crashing tests leave no core dumps
#
# `dotnet restore` of tools/linux/llvm-pack downloads the pack into the NuGet cache. Before anything uses it, this script
# checks the package against the SHA-512 of the NuGet catalog, copies opt, llc and their libc++ into artifacts/, which git
# ignores, and checks the SHA-256 of each copy. The values come from docs/toolchain-lock.json (linuxX64). The compiler
# finds the tools through SAFESHARP_LLVM_BIN, or without it if the compiler is in this repository; it never searches the
# NuGet cache, whose copy is not checked.
#
# Needs the .NET SDK of global.json as `dotnet` (tools/cloud/setup.sh installs it on a cloud VM), coreutils, grep, sed
# and the system's libz.so.1, which opt and llc load; `test` also needs prlimit of util-linux. Changes nothing outside
# the repository and the NuGet cache.

set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

PACKAGE=microsoft.netcore.app.runtime.aot.linux-x64.cross.android-arm
VERSION=10.0.12
LLVM_VERSION=19.1.0
FILES=(opt llc libc++.so.1 libc++abi.so.1)

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
lock=$root/docs/toolchain-lock.json
destination=$root/artifacts/llvm-linux-x64/$VERSION

fail() { echo "bootstrap: $*" >&2; exit 1; }

[ "$(uname -s)/$(uname -m)" = Linux/x86_64 ] || fail "only Linux x64 is supported, not $(uname -s)/$(uname -m)"
command -v dotnet >/dev/null || fail "dotnet is not on PATH; install the .NET SDK of global.json (tools/cloud/setup.sh does on a cloud VM)"

# A value of the lock file. Each of these keys occurs exactly once in it, in the linuxX64 section.
lock_value() {
  local matches
  matches=$(grep -o "\"$1\": *\"[^\"]*\"" "$lock" || true)
  [ "$(printf '%s\n' "$matches" | grep -c .)" = 1 ] || fail "docs/toolchain-lock.json must contain \"$1\" exactly once"
  printf '%s\n' "$matches" | sed -E 's/^"[^"]*": *"([^"]*)"$/\1/'
}

lower() { tr '[:upper:]' '[:lower:]'; }

package_sha512=$(lock_value packageSha512)
versions_txt=$(lock_value versionsTxt)

# The download. The tools project has no code and is not part of SafeSharp.slnx.
dotnet restore "$root/tools/linux/llvm-pack/llvm-pack.csproj" --locked-mode -v quiet >/dev/null \
  || fail "dotnet restore of tools/linux/llvm-pack failed; run it to see why"
packages=$(dotnet nuget locals global-packages --list | sed -n 's/^global-packages: //p')
[ -n "$packages" ] || fail "could not find the NuGet global packages folder"
package=${packages%/}/$PACKAGE/$VERSION
[ -d "$package" ] || fail "the pack is not in $package"

# The package as NuGet downloaded it: the .nupkg itself and the hash that NuGet recorded next to it.
expected_hex=$(printf '%s' "$package_sha512" | base64 -d | od -An -v -tx1 | tr -d ' \n')
actual_hex=$(sha512sum "$package/$PACKAGE.$VERSION.nupkg" | cut -d' ' -f1)
[ "$actual_hex" = "$expected_hex" ] || fail "the SHA-512 of $PACKAGE.$VERSION.nupkg is not the one in docs/toolchain-lock.json"
[ "$(cat "$package/$PACKAGE.$VERSION.nupkg.sha512")" = "$package_sha512" ] \
  || fail "NuGet recorded another SHA-512 for the package than docs/toolchain-lock.json"
[ "$(tr '\n' ' ' < "$package/Microsoft.NETCore.App.MonoCrossAOT.versions.txt" | sed 's/ *$//')" = "$versions_txt" ] \
  || fail "Microsoft.NETCore.App.MonoCrossAOT.versions.txt is not '$versions_txt'"

# A fresh copy with only the checked files. opt and llc search their RUNPATH, $ORIGIN:$ORIGIN/../lib, for libraries,
# so the copy lives in bin/ of a folder that this script creates anew, and nothing else is in either place.
# The partial copy is removed however the script ends; after the rename it no longer exists. A build that starts
# between rm and mv finds no tools and fails with SS300.
rm -rf "$destination.partial"
trap 'rm -rf "$destination.partial"' EXIT
mkdir -p "$destination.partial/bin"
for file in "${FILES[@]}"; do
  mode=0644
  case $file in opt | llc) mode=0755 ;; esac
  install -m "$mode" "$package/tools/$file" "$destination.partial/bin/$file"
  expected=$(lock_value "$file" | lower)
  actual=$(sha256sum "$destination.partial/bin/$file" | cut -d' ' -f1)
  [ "$actual" = "$expected" ] || fail "the SHA-256 of $file is not the one in docs/toolchain-lock.json"
done
rm -rf "$destination"
mv "$destination.partial" "$destination"
bin=$destination/bin

# The tools run as the compiler runs them: without the caller's environment.
for tool in opt llc; do
  output=$(cd "$destination" && env -i PATH=/usr/bin:/bin LC_ALL=C "$bin/$tool" --version 2>&1) \
    || fail "$tool does not run: $output"
  grep -qx " *LLVM version $LLVM_VERSION" <<<"$output" || fail "$tool is not LLVM $LLVM_VERSION"
done
grep -q '^ *x86-64 ' <<<"$output" || fail "llc does not include the x86-64 target"

# The apphost of the command line finds the runtime through DOTNET_ROOT, unless the SDK is in a default location.
dotnet_root=${DOTNET_ROOT:-$(dirname "$(readlink -f "$(command -v dotnet)")")}

if [ "${1:-}" = test ]; then
  shift
  # Some tests crash programs on purpose; their core dumps must not pile up on the test host. A limit of 0 is not
  # enough: when core_pattern is a pipe to a helper, such as |/wsl-capture-crash on the WSL kernel that Docker Desktop
  # uses, the kernel ignores the limit, except that exactly 1 byte makes it abort the dump (fs/coredump.c). With a
  # plain pattern such as `core`, 1 byte is below the page that the ELF dumper needs at least, so no file is written
  # either. bash's ulimit -c counts in blocks of 1024 or 512 bytes and cannot set 1 byte; prlimit of util-linux can.
  # Soft and hard, so that no unprivileged process started by the tests can raise it again. A process with
  # CAP_SYS_RESOURCE, such as root on a cloud VM, still could; nothing in the tests does, since they set only the stack,
  # address-space and data limits. Without that capability a hard limit of 0 cannot be raised to 1 either, and then the
  # tests do not run.
  command -v prlimit >/dev/null || fail "prlimit (util-linux) is needed to set the core file size limit to 1 byte"
  prlimit --pid $$ --core=1:1 \
    || fail "cannot set the core file size limit to 1 byte; a hard limit below 1 cannot be raised, and a piped core_pattern ignores 0"
  core_limit=$(prlimit --pid $$ --core --output SOFT,HARD --noheadings | tr -s ' ' | sed 's/^ //; s/ $//')
  [ "$core_limit" = "1 1" ] || fail "the core file size limit is '$core_limit' (soft, hard), not 1 byte"
  core_pattern=$(cat /proc/sys/kernel/core_pattern)
  echo "bootstrap: core_pattern is '$core_pattern', core file size limit $core_limit bytes (soft, hard)" >&2
  # Newer kernels also send a dump to a socket, for a pattern '@/path' (fs/coredump.c of the mainline), and the limit of
  # 1 byte stops a dump only for a file or a pipe. Older kernels read such a pattern as the name of a file, which the
  # limit does stop, so there the warning is needless. The tests run either way, since the dumps waste space but do not
  # change a result; the warning says that they may appear.
  case "$core_pattern" in
    @*) echo "bootstrap: warning: core_pattern starts with '@', which newer kernels read as a socket, and the limit of 1 byte does not stop core dumps to a socket; crashing tests may leave dumps" >&2 ;;
  esac
  export SAFESHARP_LLVM_BIN=$bin DOTNET_ROOT=$dotnet_root
  cd "$root"
  exec dotnet test SafeSharp.slnx "$@"
fi

echo "export SAFESHARP_LLVM_BIN='$bin'"
echo "export DOTNET_ROOT='$dotnet_root'"
