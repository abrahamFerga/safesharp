# Prepares LLVM 19.1.0 for Windows x64 on a machine without the .NET SDK workload pack, such as a GitHub Actions runner
# (docs/decisions/ADR-0022-continuous-integration.md).
#
#   pwsh tools/windows/bootstrap.ps1              checks the LLVM pack and prints the variable to set
#   pwsh tools/windows/bootstrap.ps1 test [args]  the same, then `dotnet test SafeSharp.slnx [args]` with that variable
#
# `dotnet restore` of tools/windows/llvm-pack downloads the NuGet package of the workload pack that docs/toolchain-lock.json
# records (llvm) into the NuGet cache. This script copies opt.exe and llc.exe into artifacts/, which git ignores, and
# checks the SHA-256 of each copy against docs/toolchain-lock.json before it runs them. The compiler finds the copies
# through SAFESHARP_LLVM_BIN; it never searches the NuGet cache, whose copy is not checked.
#
# Needs PowerShell 7 and the .NET SDK of global.json as `dotnet`. Changes nothing outside the repository and the
# NuGet cache.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$Package = 'Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-arm'
$Version = '10.0.12'
$LlvmVersion = '19.1.0'
$Files = 'opt.exe', 'llc.exe'
$arguments = @($args)

function Stop-Bootstrap([string] $Message) {
    [Console]::Error.WriteLine("bootstrap: $Message")
    exit 1
}

$architecture = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture
if (-not $IsWindows -or $architecture -ne 'X64') {
    Stop-Bootstrap "only Windows x64 is supported, not $([System.Runtime.InteropServices.RuntimeInformation]::OSDescription) $architecture"
}
if (-not (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue)) {
    Stop-Bootstrap 'dotnet is not on PATH; install the .NET SDK of global.json'
}

$root = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$lock = (Get-Content -Raw -LiteralPath (Join-Path $root 'docs' 'toolchain-lock.json') | ConvertFrom-Json).llvm

# The Windows section of the lock file describes the laptop: this LLVM version, from this package version.
if ($lock.version -cne $LlvmVersion) {
    Stop-Bootstrap "docs/toolchain-lock.json records LLVM $($lock.version), not $LlvmVersion"
}
if (-not $lock.origin.StartsWith("$Package $Version ", [StringComparison]::Ordinal)) {
    Stop-Bootstrap "docs/toolchain-lock.json records LLVM from '$($lock.origin)', not from $Package $Version"
}

# The download. The tools project has no code and is not part of SafeSharp.slnx.
& dotnet restore (Join-Path $root 'tools' 'windows' 'llvm-pack' 'llvm-pack.csproj') --locked-mode -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) {
    Stop-Bootstrap 'dotnet restore of tools/windows/llvm-pack failed; run it to see why'
}
$prefix = 'global-packages: '
$line = & dotnet nuget locals global-packages --list | Where-Object { $_.StartsWith($prefix, [StringComparison]::Ordinal) } |
    Select-Object -First 1
if (-not $line) {
    Stop-Bootstrap 'could not find the NuGet global packages folder'
}
$package = Join-Path $line.Substring($prefix.Length).Trim() $Package.ToLowerInvariant() $Version
if (-not (Test-Path -LiteralPath $package -PathType Container)) {
    Stop-Bootstrap "the pack is not in $package"
}

# A fresh copy with only the checked files, in a folder that this script creates anew. The partial copy is removed however
# the script ends; after the rename it no longer exists.
$destination = Join-Path $root 'artifacts' 'llvm-win-x64' $Version
$partial = "$destination.partial"
$bin = Join-Path $destination 'bin'
try {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $partial 'bin') | Out-Null
    foreach ($file in $Files) {
        $copy = Join-Path $partial 'bin' $file
        Copy-Item -LiteralPath (Join-Path $package 'tools' $file) -Destination $copy
        $expected = $lock.sha256.PSObject.Properties[$file]
        if ($null -eq $expected) {
            Stop-Bootstrap "docs/toolchain-lock.json has no SHA-256 for $file"
        }
        $actual = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash
        if ($actual -cne $expected.Value.ToUpperInvariant()) {
            Stop-Bootstrap "the SHA-256 of $file is $actual, not $($expected.Value) as in docs/toolchain-lock.json"
        }
    }
    if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
    Move-Item -LiteralPath $partial -Destination $destination
}
finally {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
}

foreach ($tool in $Files) {
    $output = & (Join-Path $bin $tool) --version | Out-String
    if ($LASTEXITCODE -ne 0) {
        Stop-Bootstrap "$tool does not run (exit status $LASTEXITCODE)"
    }
    if ($output -notmatch "(?m)^\s*LLVM version $([regex]::Escape($LlvmVersion))\s*$") {
        Stop-Bootstrap "$tool is not LLVM $LlvmVersion"
    }
}
if ($output -notmatch '(?m)^\s*x86-64\s') {
    Stop-Bootstrap 'llc.exe does not include the x86-64 target'
}

if ($arguments.Count -gt 0 -and $arguments[0] -ceq 'test') {
    $env:SAFESHARP_LLVM_BIN = $bin
    Set-Location -LiteralPath $root
    $rest = @($arguments | Select-Object -Skip 1)
    & dotnet test SafeSharp.slnx @rest
    exit $LASTEXITCODE
}

"`$env:SAFESHARP_LLVM_BIN = '$bin'"
