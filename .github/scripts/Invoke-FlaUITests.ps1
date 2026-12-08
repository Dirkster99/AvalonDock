<#
.SYNOPSIS
    Runs the FlaUI UI tests for one target framework and retries the tests that failed.

.DESCRIPTION
    UI automation drives a real TestApp through the desktop, so a test can fail because of the
    machine rather than the code: a popup that opens a moment too late, a window that takes the
    foreground. This script runs the FlaUI tests once and then reruns only the tests that failed,
    up to -MaxRetries times, each rerun in a fresh dotnet test process and therefore with a freshly
    launched TestApp. A test that has once ended up in a bad state cannot recover inside the same
    app, which is why the NUnit [Retry] attribute is not used for this.

    The step fails when a test still fails after the last retry, or when the first run failed
    without reporting any failed test (a build error or a crashed test host). Tests that only
    passed on a retry are reported as GitHub warnings, so flaky tests stay visible.

.PARAMETER Framework
    Target framework to test, e.g. net10.0-windows.

.PARAMETER ResultsPrefix
    Prefix of the TRX files, e.g. flaui-net10-test-results. Retries add "-retry<n>".

.PARAMETER MaxRetries
    How often the failed tests are rerun. Defaults to 3.

.PARAMETER Solution
    The solution or project to test.

.PARAMETER ResultsDirectory
    Where the TRX files go.

.PARAMETER DotNet
    The dotnet executable. Only meant for testing this script.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Framework,
    [Parameter(Mandatory)] [string] $ResultsPrefix,
    [ValidateRange(0, 10)] [int] $MaxRetries = 3,
    [string] $Solution = 'source/AvalonDock.sln',
    [string] $ResultsDirectory = 'TestResults',
    [string] $DotNet = 'dotnet'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$baseFilter = 'Category=FlaUI'

function Invoke-TestRun {
    param([string] $Filter, [string] $Prefix)

    New-Item -ItemType Directory -Force -Path $ResultsDirectory | Out-Null
    $before = @(Get-ChildItem -Path $ResultsDirectory -Filter '*.trx' -ErrorAction SilentlyContinue |
        ForEach-Object FullName)

    & $DotNet test $Solution `
        --configuration Release `
        --no-restore `
        --filter $Filter `
        --framework $Framework `
        --logger "trx;LogFilePrefix=$Prefix" `
        --results-directory $ResultsDirectory `
        -m:1 | Out-Host
    $exitCode = $LASTEXITCODE

    # Only the TRX files this run wrote: a solution with several test projects writes one each.
    $trx = @(Get-ChildItem -Path $ResultsDirectory -Filter "$Prefix*.trx" -ErrorAction SilentlyContinue |
        Where-Object { $before -notcontains $_.FullName } |
        ForEach-Object FullName)

    [pscustomobject]@{ ExitCode = $exitCode; Trx = $trx }
}

function Get-FailedTests {
    param([string[]] $TrxFiles)

    $failed = [System.Collections.Generic.List[string]]::new()
    foreach ($file in $TrxFiles) {
        [xml] $doc = Get-Content -LiteralPath $file -Raw
        $ns = [System.Xml.XmlNamespaceManager]::new($doc.NameTable)
        $ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')

        $methods = @{}
        foreach ($test in $doc.SelectNodes('//t:TestDefinitions/t:UnitTest', $ns)) {
            $method = $test.SelectSingleNode('t:TestMethod', $ns)
            # className can carry the assembly after a comma.
            $className = ($method.GetAttribute('className') -split ',')[0].Trim()
            $methods[$test.GetAttribute('id')] = "$className.$($method.GetAttribute('name'))"
        }

        foreach ($result in $doc.SelectNodes('//t:Results/t:UnitTestResult', $ns)) {
            if ($result.GetAttribute('outcome') -ne 'Failed') { continue }
            $name = $methods[$result.GetAttribute('testId')]
            if ($name -and -not $failed.Contains($name)) { $failed.Add($name) }
        }
    }

    , $failed.ToArray()
}

function ConvertTo-FilterValue {
    param([string] $Value)

    # Characters with a meaning in a dotnet test filter have to be escaped with a backslash.
    [regex]::Replace($Value, '[\\()&|=!~]', { param($m) '\' + $m.Value })
}

function New-RetryFilter {
    param([string[]] $Tests)

    $names = $Tests | ForEach-Object { 'FullyQualifiedName=' + (ConvertTo-FilterValue $_) }
    "$baseFilter&(" + ($names -join '|') + ')'
}

$run = Invoke-TestRun -Filter $baseFilter -Prefix $ResultsPrefix
if ($run.ExitCode -eq 0) { exit 0 }

$failing = Get-FailedTests -TrxFiles $run.Trx
if ($failing.Count -eq 0) {
    Write-Host "::error::The FlaUI tests for $Framework failed without reporting a failed test (exit code $($run.ExitCode)); not retrying."
    exit $run.ExitCode
}

$initiallyFailing = $failing
for ($attempt = 1; $attempt -le $MaxRetries -and $failing.Count -gt 0; $attempt++) {
    Write-Host "Retry $attempt of $MaxRetries for $($failing.Count) failed FlaUI test(s) on ${Framework}:"
    $failing | ForEach-Object { Write-Host "  $_" }

    $retry = Invoke-TestRun -Filter (New-RetryFilter $failing) -Prefix "$ResultsPrefix-retry$attempt"
    if ($retry.ExitCode -eq 0) {
        $failing = @()
        break
    }

    $stillFailing = Get-FailedTests -TrxFiles $retry.Trx
    if ($stillFailing.Count -eq 0) {
        Write-Host "::error::Retry $attempt for $Framework failed without reporting a failed test (exit code $($retry.ExitCode))."
        exit $retry.ExitCode
    }

    $failing = $stillFailing
}

foreach ($test in $initiallyFailing | Where-Object { $failing -notcontains $_ }) {
    Write-Host "::warning::Flaky FlaUI test on ${Framework}: $test failed, then passed on a retry."
}

if ($failing.Count -gt 0) {
    foreach ($test in $failing) {
        Write-Host "::error::FlaUI test on ${Framework} still failing after $MaxRetries retries: $test"
    }
    exit 1
}

exit 0
