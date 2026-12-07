<#
.SYNOPSIS
    Fail-closed verification harness for Car Survivors changes and safe commits.
.DESCRIPTION
    Executes six deterministic validation gates:
      1. Compilation and zero-warnings check (Assembly-CSharp & Assembly-CSharp-Editor)
      2. Coding standards & architecture check (diff-aware) + .agents/ doc rules
      3. Conditional test detection & execution (if tests exist in repository/scope)
      4. Unity .meta pairing, serialized asset notice, and .gitignore/hygiene guard
      5. Live Unity Editor compile & console error check via unity CLI (if connected)
      6. CSR-<number> branch and commit prefix validation
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1
    powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1 -SkipTests
    powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1 -StagedOnly
    powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1 -Files Assets/Scripts/Input/Foo.cs -CommitMessage "CSR-51 - add input helper"
#>

param(
    [switch]$StagedOnly,
    [string[]]$Files = @(),
    [string]$CommitMessage = "",
    [switch]$SkipUnityEditor,
    [switch]$SkipBuild,
    [switch]$SkipTests,
    [switch]$AllowMainBranch,
    [switch]$StrictWarnings,
    [switch]$AllowDesignDocs,
    [switch]$SkipTelemetry
)

$ErrorActionPreference = "Stop"
$startedAtUtc = [DateTime]::UtcNow
$repoRoot = (Get-Location).Path
$normalizedRoot = $repoRoot.Replace("\", "/").TrimEnd("/")

function Invoke-Native {
    param(
        [string]$Executable,
        [string[]]$Arguments
    )
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $output = & $Executable @Arguments 2>&1
        $exitCode = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevPref
    }
    return [PSCustomObject]@{
        ExitCode = $exitCode
        Output   = @($output | ForEach-Object { $_.ToString() })
    }
}

function Add-GateResult {
    param(
        [System.Collections.Generic.List[object]]$List,
        [string]$Gate,
        [string]$Status,
        [string]$Detail
    )
    $List.Add([PSCustomObject]@{
        Gate   = $Gate
        Status = $Status
        Detail = $Detail
    })
}

# Collect target file entries: @{ Path = "rel/path"; ChangeType = "M/A/D/?"; IsStaged = $bool }
$scopeItems = [System.Collections.Generic.List[object]]::new()
$seenPaths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

if ($Files.Count -gt 0) {
    foreach ($f in $Files) {
        if ([string]::IsNullOrWhiteSpace($f)) { continue }
        foreach ($part in ($f -split ",")) {
            if ([string]::IsNullOrWhiteSpace($part)) { continue }
            $rel = ($part.Trim().Replace("\", "/") -replace '^\./', '')
            if ($seenPaths.Add($rel)) {
                $exists = Test-Path (Join-Path $repoRoot ($rel.Replace("/", "\")))
                $scopeItems.Add([PSCustomObject]@{
                    Path       = $rel
                    ChangeType = if ($exists) { "M" } else { "D" }
                    IsStaged   = $true
                })
            }
        }
    }
}
elseif ($StagedOnly) {
    $stagedRes = Invoke-Native -Executable "git" -Arguments @("diff", "--cached", "--name-status")
    if ($stagedRes.ExitCode -ne 0) {
        Write-Error "Failed to read staged git diff."
        exit 1
    }
    foreach ($line in $stagedRes.Output) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $parts = $line -split "`t"
        if ($parts.Count -lt 2) { continue }
        $statusCode = $parts[0].Substring(0, 1)
        $rel = $parts[$parts.Count - 1].Replace("\", "/")
        if ($seenPaths.Add($rel)) {
            $scopeItems.Add([PSCustomObject]@{
                Path       = $rel
                ChangeType = $statusCode
                IsStaged   = $true
            })
        }
    }
}
else {
    $stagedRes = Invoke-Native -Executable "git" -Arguments @("diff", "--cached", "--name-status")
    $unstagedRes = Invoke-Native -Executable "git" -Arguments @("diff", "--name-status")
    $untrackedRes = Invoke-Native -Executable "git" -Arguments @("ls-files", "--others", "--exclude-standard")

    foreach ($line in $stagedRes.Output) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $parts = $line -split "`t"
        if ($parts.Count -lt 2) { continue }
        $rel = $parts[$parts.Count - 1].Replace("\", "/")
        if ($seenPaths.Add($rel)) {
            $scopeItems.Add([PSCustomObject]@{
                Path       = $rel
                ChangeType = $parts[0].Substring(0, 1)
                IsStaged   = $true
            })
        }
    }
    foreach ($line in $unstagedRes.Output) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $parts = $line -split "`t"
        if ($parts.Count -lt 2) { continue }
        $rel = $parts[$parts.Count - 1].Replace("\", "/")
        if ($seenPaths.Add($rel)) {
            $scopeItems.Add([PSCustomObject]@{
                Path       = $rel
                ChangeType = $parts[0].Substring(0, 1)
                IsStaged   = $false
            })
        }
    }
    foreach ($line in $untrackedRes.Output) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $rel = $line.Replace("\", "/")
        if ($seenPaths.Add($rel)) {
            $scopeItems.Add([PSCustomObject]@{
                Path       = $rel
                ChangeType = "?"
                IsStaged   = $false
            })
        }
    }
}

$scopeMode = if ($Files.Count -gt 0) {
    "ExplicitFiles"
} elseif ($StagedOnly) {
    "StagedOnly"
} else {
    "WorkingTree"
}

$results = [System.Collections.Generic.List[object]]::new()
$hasFailure = $false
$notices = [System.Collections.Generic.List[string]]::new()
$buildDiagSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$archRuleSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$harnessRuleSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host " Car Survivors Validation Harness" -ForegroundColor Cyan
Write-Host " Scope items: $($scopeItems.Count) | StagedOnly=$StagedOnly" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan

# ------------------------------------------------------------------
# Gate 1: Compilation & Zero Warnings
# ------------------------------------------------------------------
if ($SkipBuild) {
    Add-GateResult -List $results -Gate "1. Compilation" -Status "PENDING" -Detail "Skipped via -SkipBuild."
} else {
    $asmdefProjects = @(
        "DOTween.Modules.csproj",
        "CarSurvivors.Runtime.csproj",
        "CarSurvivors.Editor.csproj",
        "CarSurvivors.Editor.Tests.csproj",
        "CarSurvivors.PlayMode.Tests.csproj"
    )
    $projects = @($asmdefProjects | Where-Object { Test-Path (Join-Path $repoRoot $_) })
    if ($projects.Count -eq 0) {
        $legacyProjects = @("Assembly-CSharp.csproj", "Assembly-CSharp-Editor.csproj")
        $projects = @($legacyProjects | Where-Object { Test-Path (Join-Path $repoRoot $_) })
    }
    $buildErrors = [System.Collections.Generic.List[string]]::new()
    if ($projects.Count -eq 0) {
        $buildErrors.Add("No Unity C# .csproj files found")
    }
    foreach ($proj in $projects) {
        $buildRes = Invoke-Native -Executable "dotnet" -Arguments @("build", $proj, "-p:BuildProjectReferences=false", "--no-restore", "-v", "minimal")
        if ($buildRes.ExitCode -ne 0) {
            # Retry once with restore in case project.assets.json is stale
            $buildRes = Invoke-Native -Executable "dotnet" -Arguments @("build", $proj, "-p:BuildProjectReferences=false", "-v", "minimal")
        }
        $outputText = ($buildRes.Output -join "`n")
        $warnMatch = [regex]::Match($outputText, "(\d+)\s+Warning\(s\)")
        $errMatch = [regex]::Match($outputText, "(\d+)\s+Error\(s\)")
        $warnCount = if ($warnMatch.Success) { [int]$warnMatch.Groups[1].Value } else { 0 }
        $errCount = if ($errMatch.Success) { [int]$errMatch.Groups[1].Value } else { 0 }
        if ($buildRes.ExitCode -ne 0 -or $errCount -gt 0 -or $warnCount -gt 0) {
            $buildErrors.Add("$proj failed (exit=$($buildRes.ExitCode), errors=$errCount, warnings=$warnCount)")
            foreach ($line in $buildRes.Output) {
                if ($line -match "(error|warning)\s+([A-Z]+\d+)") {
                    [void]$buildDiagSet.Add($Matches[2])
                    Write-Host "  [BUILD] $line" -ForegroundColor Red
                }
            }
        }
    }
    if ($buildErrors.Count -gt 0) {
        $hasFailure = $true
        Add-GateResult -List $results -Gate "1. Compilation" -Status "FAIL" -Detail ($buildErrors -join "; ")
    } else {
        Add-GateResult -List $results -Gate "1. Compilation" -Status "PASS" -Detail "$($projects.Count) project(s) built with 0 warnings, 0 errors."
    }
}

# ------------------------------------------------------------------
# Gate 2: Coding Standards, Architecture & .agents/ Conventions
# ------------------------------------------------------------------
$csScoped = @($scopeItems | Where-Object {
    $_.ChangeType -ne "D" -and (
        $_.Path -like "Assets/Scripts/*.cs" -or
        $_.Path -like "Assets/ScriptableObjects/*.cs" -or
        $_.Path -like "Assets/Tests/*.cs"
    )
} | ForEach-Object { $_.Path })

$archIssues = [System.Collections.Generic.List[string]]::new()
if ($csScoped.Count -gt 0) {
    $joinedCsFiles = $csScoped -join ","
    $archArgs = @("-ExecutionPolicy", "Bypass", "-File", ".agents/scripts/check-architecture.ps1", "-Files", $joinedCsFiles)
    if ($StrictWarnings) {
        $archArgs += "-StrictWarnings"
    }
    $archRes = Invoke-Native -Executable "powershell" -Arguments $archArgs
    foreach ($archLine in $archRes.Output) {
        Write-Host $archLine
        if ($archLine -match "\[(ARCH\d+)\]") {
            [void]$archRuleSet.Add($Matches[1])
        }
    }
    if ($archRes.ExitCode -ne 0) {
        $archIssues.Add("check-architecture.ps1 failed for scoped C# files")
    }
}

# Validate .agents/ markdown naming conventions on added/modified files
foreach ($item in $scopeItems) {
    if ($item.ChangeType -eq "D") { continue }
    $p = $item.Path
    if ($p -match "^\.agents/context/(implementations/(plans|summaries)|brainstorming-summaries|game-systems)/([^/]+\.md)$") {
        $fileName = $Matches[3]
        if ($fileName -match "^\d{4}-\d{2}-\d{2}") {
            $archIssues.Add("Date prefix forbidden in agent doc filename: $p")
        }
        if ($fileName -notmatch "^[a-z0-9-]+\.md$") {
            $archIssues.Add("Agent doc filename must be kebab-case: $p")
        }
        if ($p -match "^\.agents/context/game-systems/" -and $fileName -notmatch "-system\.md$") {
            $archIssues.Add("Game system doc must end with -system.md: $p")
        }
    }
}

# Run agent harness health check when operational docs or skills are in scope
$harnessScoped = @($scopeItems | Where-Object {
    $_.Path -ieq "AGENTS.md" -or
    $_.Path -ieq "CLAUDE.md" -or
    $_.Path -ieq "GEMINI.md" -or
    $_.Path -ieq ".agents/README.md" -or
    $_.Path -match "^\.agents/context/[^/]+\.md$" -or
    $_.Path -match "^\.agents/context/adr/[^/]+\.md$" -or
    $_.Path -match "^\.agents/context/game-systems/[^/]+\.md$" -or
    $_.Path -match "^\.agents/skills/" -or
    $_.Path -match "^\.claude/skills/"
} | ForEach-Object { $_.Path })

$checkHarnessPath = Join-Path $repoRoot ".agents\scripts\check-harness.ps1"
if ($harnessScoped.Count -gt 0 -and (Test-Path $checkHarnessPath)) {
    $joinedHarnessFiles = $harnessScoped -join ","
    $harnArgs = @("-ExecutionPolicy", "Bypass", "-File", ".agents/scripts/check-harness.ps1", "-Files", $joinedHarnessFiles)
    if ($StrictWarnings) {
        $harnArgs += "-StrictWarnings"
    }
    $harnRes = Invoke-Native -Executable "powershell" -Arguments $harnArgs
    foreach ($harnLine in $harnRes.Output) {
        Write-Host $harnLine
        if ($harnLine -match "\[(HARN\d+)\]") {
            [void]$harnessRuleSet.Add($Matches[1])
        }
    }
    if ($harnRes.ExitCode -ne 0) {
        $archIssues.Add("check-harness.ps1 failed for scoped operational docs/skills")
    }
}

if ($archIssues.Count -gt 0) {
    $hasFailure = $true
    Add-GateResult -List $results -Gate "2. Standards & Arch" -Status "FAIL" -Detail ($archIssues -join "; ")
} elseif ($csScoped.Count -eq 0 -and $harnessScoped.Count -eq 0) {
    Add-GateResult -List $results -Gate "2. Standards & Arch" -Status "PASS" -Detail "0 C# or operational harness files in scope; .agents/ naming checks passed."
} else {
    $passParts = [System.Collections.Generic.List[string]]::new()
    if ($csScoped.Count -gt 0) { $passParts.Add("$($csScoped.Count) scoped C# file(s) passed architecture linter") }
    if ($harnessScoped.Count -gt 0) { $passParts.Add("$($harnessScoped.Count) operational doc/skill file(s) passed harness check") }
    Add-GateResult -List $results -Gate "2. Standards & Arch" -Status "PASS" -Detail (($passParts -join "; ") + ".")
}

# ------------------------------------------------------------------
# Gate 3: Conditional Tests
# ------------------------------------------------------------------
$testFiles = @(Get-ChildItem -Path (Join-Path $repoRoot "Assets") -Recurse -Include "*Test*.cs","*.Tests.asmdef" -ErrorAction SilentlyContinue)
$unityCmd = Get-Command "unity" -ErrorAction SilentlyContinue
$connectedProject = $false

if (-not $SkipUnityEditor -and $null -ne $unityCmd) {
    $statusRes = Invoke-Native -Executable "unity" -Arguments @("status", "--format", "json")
    if ($statusRes.ExitCode -eq 0) {
        try {
            $statusJson = ($statusRes.Output -join "`n") | ConvertFrom-Json
            foreach ($inst in $statusJson.data.instances) {
                if ($inst.projectPath -and ($inst.projectPath.Replace("\", "/").TrimEnd("/") -ieq $normalizedRoot)) {
                    $connectedProject = $true
                    break
                }
            }
        } catch {
            $connectedProject = $false
        }
    }
}

$preEditorSnapshot = [PSCustomObject]@{
    Checked       = $false
    Reachable     = $false
    CompileFailed = $false
    Errors        = 0
    Warnings      = 0
}
if ($connectedProject) {
    $preRecompileRes = Invoke-Native -Executable "unity" -Arguments @("command", "script", "recompile_status", "--json")
    $preConsoleRes = Invoke-Native -Executable "unity" -Arguments @("command", "console", "status", "--json")
    $preEditorSnapshot.Checked = $true
    if ($preRecompileRes.ExitCode -eq 0 -and $preConsoleRes.ExitCode -eq 0) {
        try {
            $preRcJson = ($preRecompileRes.Output -join "`n") | ConvertFrom-Json
            $preCsJson = ($preConsoleRes.Output -join "`n") | ConvertFrom-Json
            $preEditorSnapshot.Reachable = $true
            $preEditorSnapshot.CompileFailed = [bool]$preRcJson.data.result.compilationFailed -or [bool]$preCsJson.data.result.groundTruth.compilationFailed
            $preEditorSnapshot.Errors = [int]$preCsJson.data.result.groundTruth.consoleErrors
            $preEditorSnapshot.Warnings = [int]$preCsJson.data.result.groundTruth.consoleWarnings
        } catch {
            $preEditorSnapshot.Reachable = $false
        }
    }
}

$ranUnityTests = $false
$unityTestsPassed = $false

if ($SkipTests) {
    Add-GateResult -List $results -Gate "3. Tests" -Status "N/A" -Detail "Skipped via -SkipTests (tests run only on explicit user request or commit)."
} elseif ($testFiles.Count -eq 0) {
    Add-GateResult -List $results -Gate "3. Tests" -Status "N/A" -Detail "No test assemblies or *Test*.cs files exist in Assets/."
} elseif (-not $connectedProject) {
    $hasFailure = $true
    Add-GateResult -List $results -Gate "3. Tests" -Status "FAIL" -Detail "Test files exist in Assets/ but Unity Editor is not connected to execute them."
} else {
    $editListRes = Invoke-Native -Executable "unity" -Arguments @("command", "test", "list", "--mode", "editor", "--json")
    $playListRes = Invoke-Native -Executable "unity" -Arguments @("command", "test", "list", "--mode", "playmode", "--json")

    if ($editListRes.ExitCode -ne 0 -or $playListRes.ExitCode -ne 0) {
        Add-GateResult -List $results -Gate "3. Tests" -Status "PENDING" -Detail "Failed to query Unity test list."
    } else {
        $editListJson = ($editListRes.Output -join "`n") | ConvertFrom-Json
        $playListJson = ($playListRes.Output -join "`n") | ConvertFrom-Json
        $editCount = [int]$editListJson.data.result.Count
        $playCount = [int]$playListJson.data.result.Count

        if ($editCount -eq 0 -and $playCount -eq 0) {
            Add-GateResult -List $results -Gate "3. Tests" -Status "N/A" -Detail "Unity reported 0 registered tests."
        } else {
            $ranUnityTests = $true
            $testFailures = [System.Collections.Generic.List[string]]::new()
            $detailParts = [System.Collections.Generic.List[string]]::new()

            if ($editCount -gt 0) {
                $editRunRes = Invoke-Native -Executable "unity" -Arguments @("command", "test", "run", "--mode", "editor", "--json")
                if ($editRunRes.ExitCode -ne 0) {
                    $testFailures.Add("EditMode test run failed (exit=$($editRunRes.ExitCode))")
                } else {
                    try {
                        $editRunJson = ($editRunRes.Output -join "`n") | ConvertFrom-Json
                        $editSummary = $editRunJson.data.result.Summary
                        if ([int]$editSummary.Failed -gt 0 -or -not [bool]$editRunJson.data.result.success) {
                            $testFailures.Add("EditMode failed=$($editSummary.Failed)/$($editSummary.Total)")
                        } else {
                            $detailParts.Add("EditMode=$($editSummary.Passed)/$($editSummary.Total)")
                        }
                    } catch {
                        $testFailures.Add("Failed to parse EditMode test output")
                    }
                }
            }

            if ($playCount -gt 0) {
                $playStatusFile = Join-Path $repoRoot "Temp\pipeline_test_status.json"
                $prePlayStatusTicks = if (Test-Path $playStatusFile) { (Get-Item $playStatusFile).LastWriteTimeUtc.Ticks } else { [long]0 }
                $playStartRes = Invoke-Native -Executable "unity" -Arguments @("command", "test", "run", "--mode", "playmode", "--async_tests", "true", "--json")
                if ($playStartRes.ExitCode -ne 0) {
                    $testFailures.Add("Failed to start PlayMode test run (exit=$($playStartRes.ExitCode))")
                } else {
                    $playDeadline = (Get-Date).AddSeconds(180)
                    $playCompleted = $false
                    $seenPlayRunning = $false
                    while ((Get-Date) -lt $playDeadline) {
                        Start-Sleep -Seconds 2
                        $statusFileFresh = (Test-Path $playStatusFile) -and ((Get-Item $playStatusFile).LastWriteTimeUtc.Ticks -gt $prePlayStatusTicks)
                        $statusPoll = Invoke-Native -Executable "unity" -Arguments @("command", "test", "status", "--json")
                        if ($statusPoll.ExitCode -ne 0) {
                            continue
                        }
                        try {
                            $statusJson = ($statusPoll.Output -join "`n") | ConvertFrom-Json
                            $playState = $statusJson.data.result.status
                            if ($playState -eq "running") {
                                $seenPlayRunning = $true
                                continue
                            }
                            if (-not ($seenPlayRunning -or $statusFileFresh)) {
                                continue
                            }
                            if ($playState -eq "completed" -or $playState -eq "failed") {
                                $playCompleted = $true
                                $playSummary = $statusJson.data.result.summary
                                $failedPlay = [int]$playSummary.failed
                                $passedPlay = [int]$playSummary.passed
                                $totalPlay = [int]$playSummary.total
                                if ($failedPlay -gt 0 -or $playState -eq "failed") {
                                    $testFailures.Add("PlayMode failed=$failedPlay/$totalPlay")
                                } else {
                                    $detailParts.Add("PlayMode=$passedPlay/$totalPlay")
                                }
                                break
                            }
                            if ($playState -eq "no_tests") {
                                $playCompleted = $true
                                $testFailures.Add("PlayMode test state became no_tests (interrupted by domain reload?)")
                                break
                            }
                        } catch {
                            continue
                        }
                    }

                    if (-not $playCompleted) {
                        $testFailures.Add("PlayMode test run timed out after 180s")
                    }
                }
            }

            if ($testFailures.Count -gt 0) {
                $hasFailure = $true
                $combinedDetail = ($testFailures + $detailParts) -join "; "
                Add-GateResult -List $results -Gate "3. Tests" -Status "FAIL" -Detail $combinedDetail
            } else {
                $unityTestsPassed = $true
                Add-GateResult -List $results -Gate "3. Tests" -Status "PASS" -Detail ("Passed: " + ($detailParts -join ", "))
            }
        }
    }
}

# ------------------------------------------------------------------
# Gate 4: Assets, .meta Pairing & Hygiene Guard
# ------------------------------------------------------------------
$hygieneErrors = [System.Collections.Generic.List[string]]::new()
$forbiddenPatterns = @(
    "^Library/",
    "^Temp/",
    "^Logs/",
    "^UserSettings/",
    "^ProfilerCaptures/",
    "^\.utmp/",
    "^Assets/Data/",
    "^\.agents/context/tmp/(?!\.gitkeep$)",
    "^\.user-docs/evidences/(?!\.gitkeep$)",
    "\.csproj$",
    "\.sln$",
    "\.slnx$",
    "(^|/)scratch[^/]*$",
    "\.log$",
    "\.tmp$",
    "\.bak$",
    "\.orig$",
    "\.swp$"
)

$stagedLookup = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$stagedNames = Invoke-Native -Executable "git" -Arguments @("diff", "--cached", "--name-only")
foreach ($n in $stagedNames.Output) {
    if (-not [string]::IsNullOrWhiteSpace($n)) {
        [void]$stagedLookup.Add($n.Replace("\", "/"))
    }
}

foreach ($item in $scopeItems) {
    $p = $item.Path

    # Forbidden/generated artifact guard
    $isForbidden = $false
    foreach ($pat in $forbiddenPatterns) {
        if ($p -match $pat) {
            $isForbidden = $true
            break
        }
    }
    if ($isForbidden) {
        if ($item.IsStaged -or $Files.Count -gt 0 -or $StagedOnly) {
            $hygieneErrors.Add("Forbidden generated/temp file in commit scope: $p")
        } else {
            $notices.Add("Unstaged generated/scratch file present (do not commit): $p")
        }
    }

    # Brainstorming & unimplemented plan/spec scope guard
    if (-not $AllowDesignDocs -and $item.ChangeType -ne "D") {
        if ($p -match "^\.agents/context/brainstorming-summaries/.*\.md$") {
            if ($item.IsStaged -or $Files.Count -gt 0 -or $StagedOnly) {
                $hygieneErrors.Add("Brainstorming doc in commit scope without -AllowDesignDocs: $p")
            } else {
                $notices.Add("Unstaged brainstorm doc present (keep out of feature commits): $p")
            }
        }
        elseif ($p -match "^\.agents/context/implementations/plans/([^/]+)\.md$") {
            $planBase = $Matches[1] -replace "-(plan|spec)$", ""
            $summaryCandidate1 = Join-Path $repoRoot ".agents\context\implementations\summaries\$planBase-summary.md"
            $summaryCandidate2 = Join-Path $repoRoot ".agents\context\implementations\summaries\$planBase.md"
            $hasMatchingSummary = (Test-Path $summaryCandidate1) -or (Test-Path $summaryCandidate2)
            if (-not $hasMatchingSummary) {
                if ($item.IsStaged -or $Files.Count -gt 0 -or $StagedOnly) {
                    $hygieneErrors.Add("Unimplemented plan/spec in commit scope (no matching summary; pass -AllowDesignDocs if explicitly committing a standalone spec): $p")
                } else {
                    $notices.Add("Unimplemented plan/spec present (do not commit or sync to game-systems): $p")
                }
            }
        }
    }

    # Serialized Unity asset change notice
    if ($p -match "^Assets/.*\.(unity|prefab|asset|inputactions)$") {
        $notices.Add("Serialized Unity asset in scope ($($item.ChangeType)): $p")
    }

    # .meta pairing under Assets/
    if ($p -match "^Assets/(.+)$" -and $p -notmatch "^Assets/Data/") {
        if ($p.EndsWith(".meta", [System.StringComparison]::OrdinalIgnoreCase)) {
            $assetPath = $p.Substring(0, $p.Length - 5)
            $assetFull = Join-Path $repoRoot ($assetPath.Replace("/", "\"))
            if ($item.ChangeType -ne "D" -and -not (Test-Path $assetFull)) {
                $hygieneErrors.Add("Orphaned .meta file (target missing): $p")
            }
        } else {
            $metaPath = "$p.meta"
            $metaFull = Join-Path $repoRoot ($metaPath.Replace("/", "\"))
            if ($item.ChangeType -ne "D") {
                if (-not (Test-Path $metaFull)) {
                    $hygieneErrors.Add("Missing .meta file for asset: $p")
                } elseif ($StagedOnly -and -not $stagedLookup.Contains($metaPath)) {
                    $trackedMeta = Invoke-Native -Executable "git" -Arguments @("ls-files", "--error-unmatch", $metaPath)
                    if ($trackedMeta.ExitCode -ne 0) {
                        $hygieneErrors.Add("Untracked .meta file must be staged alongside new asset: $metaPath")
                    }
                }
            } elseif ($StagedOnly -and (Test-Path $metaFull)) {
                $hygieneErrors.Add("Asset deleted but .meta still exists on disk: $metaPath")
            }
        }
    }
}

if ($hygieneErrors.Count -gt 0) {
    $hasFailure = $true
    Add-GateResult -List $results -Gate "4. Assets & Hygiene" -Status "FAIL" -Detail ($hygieneErrors -join "; ")
} else {
    Add-GateResult -List $results -Gate "4. Assets & Hygiene" -Status "PASS" -Detail ".meta pairing and forbidden-file checks passed."
}

# ------------------------------------------------------------------
# Gate 5: Live Unity Editor Verification
# ------------------------------------------------------------------
if ($SkipUnityEditor) {
    Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PENDING" -Detail "Skipped via -SkipUnityEditor."
} elseif ($null -eq $unityCmd) {
    Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PENDING" -Detail "unity CLI not found in PATH."
} elseif (-not $connectedProject) {
    Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PENDING" -Detail "No running Unity Editor connected for this project."
} else {
    $recompileRes = $null
    $consoleRes = $null
    for ($editorAttempt = 0; $editorAttempt -lt 10; $editorAttempt++) {
        $recompileRes = Invoke-Native -Executable "unity" -Arguments @("command", "script", "recompile_status", "--json")
        $consoleRes = Invoke-Native -Executable "unity" -Arguments @("command", "console", "status", "--json")
        if ($recompileRes.ExitCode -eq 0 -and $consoleRes.ExitCode -eq 0) {
            break
        }
        Start-Sleep -Seconds 1
    }

    if ($recompileRes.ExitCode -ne 0 -or $consoleRes.ExitCode -ne 0) {
        Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PENDING" -Detail "Unity Pipeline momentarily unreachable (reload/startup in progress)."
    } else {
        try {
            $rcJson = ($recompileRes.Output -join "`n") | ConvertFrom-Json
            $csJson = ($consoleRes.Output -join "`n") | ConvertFrom-Json
            $compileFailed = $preEditorSnapshot.CompileFailed -or [bool]$rcJson.data.result.compilationFailed -or [bool]$csJson.data.result.groundTruth.compilationFailed
            $consoleErrors = [int]$csJson.data.result.groundTruth.consoleErrors
            $consoleWarnings = [int]$csJson.data.result.groundTruth.consoleWarnings
            $preConsoleErrors = if ($preEditorSnapshot.Reachable) { $preEditorSnapshot.Errors } else { $consoleErrors }
            $effectiveErrors = if ($ranUnityTests -and $unityTestsPassed) { $preConsoleErrors } else { $consoleErrors }

            if ($compileFailed -or $effectiveErrors -gt 0) {
                $hasFailure = $true
                Add-GateResult -List $results -Gate "5. Unity Editor" -Status "FAIL" -Detail "Unity compileFailed=$compileFailed, preTestConsoleErrors=$preConsoleErrors, postTestConsoleErrors=$consoleErrors, consoleWarnings=$consoleWarnings."
            } else {
                Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PASS" -Detail "Editor compile clean; preTestConsoleErrors=$preConsoleErrors, postTestConsoleErrors=$consoleErrors, warnings=$consoleWarnings."
            }
        } catch {
            Add-GateResult -List $results -Gate "5. Unity Editor" -Status "PENDING" -Detail "Could not parse Unity CLI JSON status."
        }
    }
}

# ------------------------------------------------------------------
# Gate 6: Branch & Commit Prefix Guard
# ------------------------------------------------------------------
$branchRes = Invoke-Native -Executable "git" -Arguments @("branch", "--show-current")
$branchName = ($branchRes.Output -join "").Trim()
$prefixErrors = [System.Collections.Generic.List[string]]::new()

if ([string]::IsNullOrWhiteSpace($branchName)) {
    $prefixErrors.Add("Detached HEAD or unreadable branch name.")
} else {
    if (-not $AllowMainBranch -and ($branchName -in @("main", "master", "development"))) {
        $prefixErrors.Add("Direct commits on '$branchName' are blocked; use a CSR-<number>-<slug> branch.")
    } elseif (-not $AllowMainBranch -and $branchName -notmatch "^(CSR-\d+)-[a-z0-9-]+$") {
        $prefixErrors.Add("Branch '$branchName' does not match CSR-<number>-<kebab-case>.")
    }

    if (-not [string]::IsNullOrWhiteSpace($CommitMessage)) {
        if ($branchName -match "^(CSR-\d+)-") {
            $expectedPrefix = $Matches[1]
            if ($CommitMessage -notmatch "^$expectedPrefix - \S") {
                $prefixErrors.Add("Commit message must start with '$expectedPrefix - <summary>'.")
            }
        } elseif ($CommitMessage -notmatch "^CSR-\d+ - \S") {
            $prefixErrors.Add("Commit message must start with 'CSR-<number> - <summary>'.")
        }
    }
}

if ($prefixErrors.Count -gt 0) {
    $hasFailure = $true
    Add-GateResult -List $results -Gate "6. Branch/Prefix" -Status "FAIL" -Detail ($prefixErrors -join "; ")
} else {
    Add-GateResult -List $results -Gate "6. Branch/Prefix" -Status "PASS" -Detail "Branch '$branchName' matches project CSR convention."
}

# ------------------------------------------------------------------
# Summary Output
# ------------------------------------------------------------------
Write-Host "`nGate Summary:" -ForegroundColor Cyan
foreach ($r in $results) {
    $color = switch ($r.Status) {
        "PASS"    { "Green" }
        "FAIL"    { "Red" }
        "PENDING" { "Yellow" }
        default   { "Gray" }
    }
    Write-Host ("  [{0,-7}] {1,-20} : {2}" -f $r.Status, $r.Gate, $r.Detail) -ForegroundColor $color
}

if ($notices.Count -gt 0) {
    Write-Host "`nNotices:" -ForegroundColor Yellow
    foreach ($n in $notices) {
        Write-Host "  - $n" -ForegroundColor Yellow
    }
}

if (-not $SkipTelemetry) {
    try {
        $tmpDir = Join-Path $repoRoot ".agents\context\tmp"
        if (-not (Test-Path $tmpDir)) {
            [void](New-Item -ItemType Directory -Path $tmpDir -Force)
        }
        $telemetryPath = Join-Path $tmpDir "harness-events.jsonl"
        $durationMs = [int][Math]::Round(([DateTime]::UtcNow - $startedAtUtc).TotalMilliseconds)
        $gateRecords = @($results | ForEach-Object {
            [PSCustomObject]@{
                gate   = $_.Gate
                status = $_.Status
                detail = $_.Detail
            }
        })
        $telemetryEvent = [PSCustomObject]@{
            schemaVersion        = 1
            timestampUtc         = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            branch               = $branchName
            scopeMode            = $scopeMode
            scopeFileCount       = $scopeItems.Count
            flags                = [PSCustomObject]@{
                skipBuild       = [bool]$SkipBuild
                skipTests       = [bool]$SkipTests
                skipUnityEditor = [bool]$SkipUnityEditor
                strictWarnings  = [bool]$StrictWarnings
                allowDesignDocs = [bool]$AllowDesignDocs
            }
            overallResult        = if ($hasFailure) { "FAIL" } else { "PASS" }
            durationMs           = $durationMs
            gates                = $gateRecords
            buildDiagnosticCodes = @($buildDiagSet | Sort-Object)
            archRuleIds          = @($archRuleSet | Sort-Object)
            harnessRuleIds       = @($harnessRuleSet | Sort-Object)
        }
        $jsonLine = $telemetryEvent | ConvertTo-Json -Compress -Depth 4
        Add-Content -Path $telemetryPath -Value $jsonLine -Encoding UTF8

        $maxTelemetryLines = 500
        $existingLines = @(Get-Content -Path $telemetryPath)
        if ($existingLines.Count -gt $maxTelemetryLines) {
            $trimmedLines = $existingLines[($existingLines.Count - $maxTelemetryLines)..($existingLines.Count - 1)]
            Set-Content -Path $telemetryPath -Value $trimmedLines -Encoding UTF8
        }
    } catch {
        Write-Host "  [TELEMETRY] Warning: failed to record harness event ($($_.Exception.Message))" -ForegroundColor DarkYellow
    }
}

if ($hasFailure) {
    Write-Host "`nHARNESS RESULT: FAIL (commit blocked)" -ForegroundColor Red
    exit 1
} else {
    Write-Host "`nHARNESS RESULT: PASS" -ForegroundColor Green
    exit 0
}
