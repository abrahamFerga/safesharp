#!/bin/bash
# Prepares a Claude Code cloud VM (Ubuntu 24.04 x64) for SafeSharp. It is safe to run more than once.
#
# Two ways to run it:
# - As the setup script of a cloud environment on claude.ai/code: open the environment, select the "Setup script"
#   row and choose this file. It runs as root before each new session, and the VM is cached afterwards. It needs
#   nothing from the repository, which may not be there yet.
# - From the SessionStart hook in .claude/settings.json, with --session. That only happens in the cloud
#   (CLAUDE_CODE_REMOTE=true). It installs whatever the setup script did not, restores the NuGet packages, passes
#   PATH and DOTNET_ROOT to Claude's shell through CLAUDE_ENV_FILE, and prints a summary that Claude reads.
#
# Pinned versions (docs/toolchain-lock.json): .NET SDK 10.0.401 (global.json) and rustc 1.92.0 (RustOracleTests).
# The SDK comes from builds.dotnet.microsoft.com, which is not on the default network allowlist. Add it under
# Network access > Limited > Allowed domains, and keep "Allow package managers" checked.
#
# This only prepares the VM; tools/linux/bootstrap.sh test runs the tests. Steps 2 to 9 of ADR-0015 are merged into
# main. The last full run on a Claude Code cloud VM, with the pinned SDK and rustc, was on 2026-12-22 on b9574d1, the
# merge of M7 and M8, to which b0590d4 adds only docs and a comment: the unit and integration tests passed, apart from
# the Windows-only tests, which were skipped. docs/STATUS.md records the runs of later commits.

set -uo pipefail

SDK_VERSION=10.0.401
SDK_URL="https://builds.dotnet.microsoft.com/dotnet/Sdk/$SDK_VERSION/dotnet-sdk-$SDK_VERSION-linux-x64.tar.gz"
# From https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json, also in docs/toolchain-lock.json.
SDK_SHA512=51c8b999af9e8dd9998c9edc5944e19a90788862068acd38694e098889054ce8c23d4f0c5cccfa16bf187d044562359e5ee69a9f8ad0bbe913ba90311fbce25b
RUST_VERSION=1.92.0

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

session=false
[ "${1:-}" = --session ] && session=true
if $session && [ "${CLAUDE_CODE_REMOTE:-}" != true ]; then
  exit 0 # Local sessions use the machine's own toolchain.
fi

problems=()
log() { echo "safesharp-setup: $*" >&2; }
problem() { log "$*"; problems+=("$*"); }

if [ "$(uname -s)/$(uname -m)" != Linux/x86_64 ]; then
  problem "this script supports Linux x64 only, not $(uname -s)/$(uname -m)"
fi

# An SDK directory that has exactly the pinned version, or nothing.
find_sdk() {
  local dir
  for dir in /opt/dotnet-$SDK_VERSION "$HOME/.local/share/safesharp/dotnet-$SDK_VERSION"; do
    if [ -x "$dir/dotnet" ] && "$dir/dotnet" --list-sdks 2>/dev/null | grep -c "^$SDK_VERSION " >/dev/null; then
      echo "$dir"
      return 0
    fi
  done
  return 1
}

install_sdk() {
  local target tmp
  if [ "$(id -u)" -eq 0 ]; then
    target=/opt/dotnet-$SDK_VERSION
  else
    target=$HOME/.local/share/safesharp/dotnet-$SDK_VERSION
  fi
  tmp=$(mktemp -d) || return 1
  log "downloading .NET SDK $SDK_VERSION"
  if ! curl -fsSL --retry 3 --connect-timeout 20 -o "$tmp/sdk.tar.gz" "$SDK_URL"; then
    rm -rf "$tmp"
    problem "could not download the .NET SDK from builds.dotnet.microsoft.com. Allow that host in the environment's network settings (Limited > Allowed domains)."
    return 1
  fi
  if ! echo "$SDK_SHA512  $tmp/sdk.tar.gz" | sha512sum --check --status; then
    rm -rf "$tmp"
    problem "the downloaded .NET SDK does not have the pinned SHA-512; nothing was installed"
    return 1
  fi
  rm -rf "$target.partial"
  mkdir -p "$target.partial" && tar -xzf "$tmp/sdk.tar.gz" -C "$target.partial" || {
    rm -rf "$tmp" "$target.partial"
    problem "could not unpack the .NET SDK into $target"
    return 1
  }
  rm -rf "$tmp" "$target"
  mv "$target.partial" "$target"
}

# .NET needs ICU unless it runs in invariant mode; Ubuntu 24.04 has libicu74. grep -c, not grep -q, reads all of the
# list: grep -q stops at the first match, ldconfig then dies of SIGPIPE, and pipefail made the test fail in some runs
# (between 2 % and 12 % on a cloud VM).
if ! ldconfig -p 2>/dev/null | grep -c 'libicuuc\.so\.' >/dev/null; then
  if [ "$(id -u)" -eq 0 ]; then
    log "installing libicu74"
    { apt-get update -qq && DEBIAN_FRONTEND=noninteractive apt-get install -y -qq libicu74 >/dev/null; } \
      || problem "could not install libicu74, which .NET needs"
  else
    problem "libicu is missing and this script is not root"
  fi
fi

sdk=$(find_sdk) || { install_sdk && sdk=$(find_sdk); } || sdk=""
if [ -n "$sdk" ] && [ "$(id -u)" -eq 0 ]; then
  ln -sfn "$sdk/dotnet" /usr/local/bin/dotnet
  # Lets apphosts such as `safesharp` find the runtime without DOTNET_ROOT.
  mkdir -p /etc/dotnet && echo "$sdk" > /etc/dotnet/install_location_x64
fi

# rustc only judges Rust programs in tests, and those tests require exactly this version.
rust=$(rustc --version 2>/dev/null | awk '{print $2}')
if [ "$rust" != "$RUST_VERSION" ]; then
  if command -v rustup >/dev/null; then
    log "installing rustc $RUST_VERSION with rustup (found '${rust:-none}')"
    if rustup toolchain install "$RUST_VERSION" --profile minimal >/dev/null 2>&1 && rustup default "$RUST_VERSION" >/dev/null 2>&1; then
      rust=$(rustc --version 2>/dev/null | awk '{print $2}')
    else
      problem "rustup could not install rustc $RUST_VERSION"
    fi
  else
    problem "rustc is '${rust:-missing}' and there is no rustup to install $RUST_VERSION; the Rust oracle tests need $RUST_VERSION"
  fi
fi

if $session; then
  if [ -n "$sdk" ] && [ -n "${CLAUDE_ENV_FILE:-}" ]; then
    {
      echo "export DOTNET_ROOT='$sdk'"
      echo "export PATH='$sdk':\"\$PATH\""
      echo "export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1"
    } >> "$CLAUDE_ENV_FILE"
  fi
  if [ -n "$sdk" ] && [ -n "${CLAUDE_PROJECT_DIR:-}" ]; then
    if ! (cd "$CLAUDE_PROJECT_DIR" && "$sdk/dotnet" restore SafeSharp.slnx --locked-mode -v quiet >/dev/null 2>&1); then
      problem "dotnet restore --locked-mode failed; run it to see why"
    fi
  fi

  if [ -n "$sdk" ]; then sdk_text="$SDK_VERSION at $sdk"; else sdk_text=missing; fi
  echo "SafeSharp cloud setup: .NET SDK $sdk_text; rustc ${rust:-missing}."
  echo "Steps 2 to 9 of ADR-0015 are merged into main. On a cloud VM like this one, with .NET SDK $SDK_VERSION, rustc $RUST_VERSION and no setup problem below, the unit and integration tests passed in the last full run, on 2026-12-22 on b9574d1, the merge of M7 and M8, apart from the Windows-only tests, which were skipped; docs/STATUS.md records the runs of later commits. Run tools/linux/bootstrap.sh test for the suite here, and the full suite on Windows."
  for p in "${problems[@]}"; do echo "Setup problem: $p"; done
fi

# A setup script that fails stops the session from starting, so problems are reported instead.
exit 0
