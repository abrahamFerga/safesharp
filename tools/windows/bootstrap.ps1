# Prepares the pinned tools for Windows x64, on the laptop and on GitHub Actions runners
# (docs/decisions/ADR-0022-continuous-integration.md, ADR-0029, 2.4).
#
#   pwsh tools/windows/bootstrap.ps1 sdk          downloads the .NET SDK of global.json, checks it, and prints its folder
#   pwsh tools/windows/bootstrap.ps1              checks the LLVM pack and prints the variable to set
#   pwsh tools/windows/bootstrap.ps1 test [args]  the same, then `dotnet test SafeSharp.slnx [args]` with that variable
#
# `dotnet restore` of tools/windows/llvm-pack downloads the NuGet package that docs/toolchain-lock.json records (llvm) into
# the NuGet cache. This script checks the package against the SHA-512 of the NuGet catalog, copies opt.exe and llc.exe into
# artifacts/, which git ignores, and checks the SHA-256 of
# each copy before it runs them. The compiler finds the copies through SAFESHARP_LLVM_BIN, or without it if the compiler is
# in this repository; it searches neither the NuGet cache nor the packs of a .NET SDK, whose copies are not checked.
#
# Needs PowerShell 7 and, except for `sdk`, the .NET SDK of global.json as `dotnet`. Changes nothing outside the repository and the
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

$root = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$pins = Get-Content -Raw -LiteralPath (Join-Path $root 'docs' 'toolchain-lock.json') | ConvertFrom-Json

# The SDK from its zip, into a new folder of artifacts/. A folder that is complete already is not checked again.
if ($arguments.Count -gt 0 -and $arguments[0] -ceq 'sdk') {
    $pin = $pins.dotnetSdkWindows
    $wanted = (Get-Content -Raw -LiteralPath (Join-Path $root 'global.json') | ConvertFrom-Json).sdk.version
    if ($pin.version -cne $wanted) {
        Stop-Bootstrap "global.json pins the .NET SDK $wanted, docs/toolchain-lock.json $($pin.version)"
    }
    $sdk = Join-Path $root 'artifacts' "dotnet-$wanted"
    if (-not (Test-Path -LiteralPath $sdk)) {
        $zip = "$sdk.zip"
        $partial = "$sdk.partial"
        New-Item -ItemType Directory -Path (Join-Path $root 'artifacts') -Force | Out-Null
        try {
            if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
            & "$env:SystemRoot\System32\curl.exe" -fsSL --retry 3 --connect-timeout 20 -o $zip $pin.url
            if ($LASTEXITCODE -ne 0) { Stop-Bootstrap "could not download $($pin.url)" }
            $actual = (Get-FileHash -LiteralPath $zip -Algorithm SHA512).Hash
            if ($actual -cne $pin.sha512.ToUpperInvariant()) {
                Stop-Bootstrap "the .NET SDK has the SHA-512 $actual, not the one in docs/toolchain-lock.json"
            }
            New-Item -ItemType Directory -Path $partial | Out-Null
            & "$env:SystemRoot\System32\tar.exe" -xf $zip -C $partial
            if ($LASTEXITCODE -ne 0) { Stop-Bootstrap 'could not unpack the .NET SDK' }
            Move-Item -LiteralPath $partial -Destination $sdk
        }
        finally {
            if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
            if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
        }
    }
    [Console]::Error.WriteLine('bootstrap: put this folder in front of PATH and set DOTNET_ROOT to it')
    $sdk
    exit 0
}

if (-not (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue)) {
    Stop-Bootstrap 'dotnet is not on PATH; run tools/windows/bootstrap.ps1 sdk'
}

$lock = $pins.llvm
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
$id = $Package.ToLowerInvariant()
$package = Join-Path $line.Substring($prefix.Length).Trim() $id $Version
if (-not (Test-Path -LiteralPath $package -PathType Container)) {
    Stop-Bootstrap "the pack is not in $package"
}

# The package as NuGet downloaded it: the .nupkg itself, the hash that NuGet recorded next to it, and the build it names.
$nupkg = Join-Path $package "$id.$Version.nupkg"
$sha512 = [Convert]::ToBase64String([Convert]::FromHexString((Get-FileHash -LiteralPath $nupkg -Algorithm SHA512).Hash))
if ($sha512 -cne $lock.catalogSha512) {
    Stop-Bootstrap "the SHA-512 of $id.$Version.nupkg is $sha512, not the one in docs/toolchain-lock.json"
}
if ((Get-Content -Raw -LiteralPath "$nupkg.sha512").TrimEnd("`r", "`n") -cne $lock.catalogSha512) {
    Stop-Bootstrap 'NuGet recorded another SHA-512 for the package than docs/toolchain-lock.json'
}
$versions = ((Get-Content -LiteralPath (Join-Path $package 'Microsoft.NETCore.App.MonoCrossAOT.versions.txt')) -join ' ').TrimEnd()
if ($versions -cne $lock.versionsFile) {
    Stop-Bootstrap "Microsoft.NETCore.App.MonoCrossAOT.versions.txt is '$versions', not '$($lock.versionsFile)'"
}

# A fresh copy with only the checked files, in a folder that this script creates anew. The partial copy is removed however
# the script ends; after the rename it no longer exists. Every file is checked before the script stops on a mismatch.
$destination = Join-Path $root 'artifacts' 'llvm-win-x64' $Version
$partial = "$destination.partial"
$bin = Join-Path $destination 'bin'
try {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $partial 'bin') | Out-Null
    $mismatches = @()
    foreach ($file in $Files) {
        $copy = Join-Path $partial 'bin' $file
        Copy-Item -LiteralPath (Join-Path $package 'tools' $file) -Destination $copy
        $expected = $lock.sha256.PSObject.Properties[$file]
        $actual = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash
        if ($null -eq $expected -or $actual -cne $expected.Value.ToUpperInvariant()) {
            $mismatches += "the SHA-256 of $file is $actual, not '$($expected ? $expected.Value : '')' as in docs/toolchain-lock.json (llvm)"
        }
    }
    if ($mismatches) {
        Stop-Bootstrap ($mismatches -join "`nbootstrap: ")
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
