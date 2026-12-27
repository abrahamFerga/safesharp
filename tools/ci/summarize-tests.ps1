# Summarizes the TRX files of `dotnet test SafeSharp.slnx --logger trx` in Markdown: passed, failed, skipped and any
# other outcome, per test project and per class, with the time (docs/decisions/ADR-0022-continuous-integration.md).
#
#   pwsh tools/ci/summarize-tests.ps1 <title>
#
# Prints the summary and appends it to $env:GITHUB_STEP_SUMMARY when that is set. Skipped tests are never counted as
# passed. Exits with 1 if a test project of tests/ has no TRX file, more than one, or no results, so that a run that
# tested nothing cannot look complete; failed tests are left to the exit status of `dotnet test`.

param([Parameter(Mandatory)] [string] $Title)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$namespace = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'
$problems = [System.Collections.Generic.List[string]]::new()
$lines = [System.Collections.Generic.List[string]]::new()

function Format-Minutes([timespan] $Value) { $Value.TotalMinutes.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) }
function Format-Count([int] $Value) { $Value.ToString('N0', [Globalization.CultureInfo]::InvariantCulture) }

# The test projects: the projects in tests/ that use xunit.
$projects = Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Directory |
    Where-Object { Get-ChildItem -LiteralPath $_.FullName -Filter '*.csproj' | Select-String -Pattern 'xunit' -SimpleMatch -Quiet } |
    Sort-Object Name

$lines.Add("## $Title")
$lines.Add('')
$lines.Add('| Project | Passed | Failed | Skipped | Other | Total |')
$lines.Add('| --- | ---: | ---: | ---: | ---: | ---: |')

$details = [System.Collections.Generic.List[string]]::new()
foreach ($project in $projects) {
    $files = @(Get-ChildItem -LiteralPath (Join-Path $project.FullName 'TestResults') -Filter '*.trx' -File -ErrorAction SilentlyContinue)
    if ($files.Count -ne 1) {
        $problems.Add("$($project.Name): expected one TRX file in TestResults, found $($files.Count)")
        $lines.Add("| $($project.Name) | no results | | | | |")
        continue
    }

    [xml] $trx = Get-Content -Raw -LiteralPath $files[0].FullName
    $manager = [System.Xml.XmlNamespaceManager]::new($trx.NameTable)
    $manager.AddNamespace('t', $namespace)
    $classes = @{}
    foreach ($test in $trx.SelectNodes('//t:TestDefinitions/t:UnitTest', $manager)) {
        $classes[$test.id] = $test.TestMethod.className
    }

    $results = @($trx.SelectNodes('//t:Results/t:UnitTestResult', $manager))
    if ($results.Count -eq 0) {
        $problems.Add("$($project.Name): the TRX file has no test results")
    }

    $byClass = [ordered]@{}
    $total = @{ Passed = 0; Failed = 0; NotExecuted = 0; Other = 0 }
    $failedNames = [System.Collections.Generic.List[string]]::new()
    $otherNames = [System.Collections.Generic.List[string]]::new()
    foreach ($result in ($results | Sort-Object { $classes[$_.testId] }, testName)) {
        $class = $classes[$result.testId]
        if (-not $class) { $class = '(unknown class)' }
        if (-not $byClass.Contains($class)) { $byClass[$class] = @{ Passed = 0; Failed = 0; NotExecuted = 0; Other = 0; Time = [timespan]::Zero } }
        $outcome = switch ($result.outcome) { 'Passed' { 'Passed' } 'Failed' { 'Failed' } 'NotExecuted' { 'NotExecuted' } default { 'Other' } }
        $byClass[$class][$outcome]++
        $duration = $result.GetAttribute('duration')
        if ($duration) { $byClass[$class].Time += [timespan]::Parse($duration, [Globalization.CultureInfo]::InvariantCulture) }
        $total[$outcome]++
        if ($outcome -eq 'Failed') { $failedNames.Add($result.testName) }
        if ($outcome -eq 'Other') { $otherNames.Add("$($result.testName): $($result.outcome)") }
    }

    $count = $results.Count
    $lines.Add("| $($project.Name) | $(Format-Count $total.Passed) | $(Format-Count $total.Failed) | $(Format-Count $total.NotExecuted) | $(Format-Count $total.Other) | $(Format-Count $count) |")

    # The counters that the test platform wrote itself, as a check of the counts above.
    $counters = $trx.SelectSingleNode('//t:ResultSummary/t:Counters', $manager)
    if ($null -ne $counters -and ([int]$counters.passed -ne $total.Passed -or [int]$counters.failed -ne $total.Failed -or [int]$counters.total -ne $count)) {
        $problems.Add("$($project.Name): the TRX counters (total $($counters.total), passed $($counters.passed), failed $($counters.failed)) differ from its results")
    }

    $details.Add('')
    $details.Add("<details><summary>$($project.Name) by class</summary>")
    $details.Add('')
    $details.Add('| Class | Passed | Failed | Skipped | Other | Minutes |')
    $details.Add('| --- | ---: | ---: | ---: | ---: | ---: |')
    foreach ($entry in $byClass.GetEnumerator()) {
        $c = $entry.Value
        $details.Add("| $($entry.Key) | $(Format-Count $c.Passed) | $(Format-Count $c.Failed) | $(Format-Count $c.NotExecuted) | $(Format-Count $c.Other) | $(Format-Minutes $c.Time) |")
    }
    $details.Add('')
    $details.Add('</details>')
    foreach ($group in @(@{ Name = 'Failed'; Items = $failedNames }, @{ Name = 'Other outcomes'; Items = $otherNames })) {
        if ($group.Items.Count -eq 0) { continue }
        $shown = 100
        $details.Add('')
        $details.Add("<details><summary>$($project.Name): $($group.Name.ToLowerInvariant()) ($(Format-Count $group.Items.Count))</summary>")
        $details.Add('')
        foreach ($name in ($group.Items | Select-Object -First $shown)) { $details.Add("- ``$($name -replace '`', "'")``") }
        if ($group.Items.Count -gt $shown) { $details.Add("- and $(Format-Count ($group.Items.Count - $shown)) more; see the TRX artifact") }
        $details.Add('')
        $details.Add('</details>')
    }
}

if ($projects.Count -eq 0) {
    $problems.Add('no test project was found in tests/')
}

$lines.Add('')
$lines.Add('Skipped tests are not counted as passed. "Other" is any outcome but passed, failed and skipped (not executed).')
$lines.Add('"Minutes" adds up the tests of a class, which run one after the other while other classes run at the same time.')
$lines.AddRange($details)
foreach ($problem in $problems) {
    $lines.Add('')
    $lines.Add("**Problem:** $problem")
}

$text = ($lines -join "`n") + "`n"
Write-Output $text
if ($env:GITHUB_STEP_SUMMARY) {
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $text -Encoding utf8
}
foreach ($problem in $problems) {
    [Console]::Error.WriteLine("summarize-tests: $problem")
}
exit ($problems.Count -eq 0 ? 0 : 1)
