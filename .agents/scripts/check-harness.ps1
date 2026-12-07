<#
.SYNOPSIS
    Operational Harness Health, Dead-Path, and Anti-Bloat Validator for Car Survivors.
.DESCRIPTION
    Validates agent operational files (AGENTS.md, CLAUDE.md, GEMINI.md, .agents/README.md,
    .agents/context/*.md, .agents/context/adr/*.md, .agents/context/game-systems/*.md,
    .agents/skills/*/SKILL.md, and generated .claude/skills/*/SKILL.md stubs) against
    seven deterministic rules:
      HARN001 (Error)   - Dead repository path reference
      HARN002 (Error)   - Skill frontmatter and "Use when:" trigger contract
      HARN003 (Error)   - Skill Codex descriptor (agents/openai.yaml) parity
      HARN004 (Warning) - AGENTS.md skill registry parity
      HARN005 (Warning) - Context bloat line-budget guard
      HARN006 (Warning) - Game-system doc plain-text path formatting convention
      HARN007 (Error)   - Claude Code skill stub (.claude/skills/) parity
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1
    powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1 -ChangedOnly -StrictWarnings
    powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1 -Json
#>

param(
    [switch]$ChangedOnly,
    [string[]]$Files = @(),
    [switch]$StrictWarnings,
    [switch]$SkipSizeBudgets,
    [switch]$Json
)

$ErrorActionPreference = "Stop"
$repoRoot = (Get-Location).Path

function Invoke-GitLines {
    param([string[]]$GitArgs)
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $output = & git @GitArgs 2>$null
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevPref
    }
    if ($code -ne 0) {
        return $null
    }
    return @($output)
}

function Normalize-RelPath {
    param([string]$PathValue)
    return ($PathValue.Trim().Replace("\", "/") -replace '^\./', '')
}

function Test-IsEligibleOperationalDoc {
    param([string]$RelPath)
    if ($RelPath -ieq "AGENTS.md" -or $RelPath -ieq "CLAUDE.md" -or $RelPath -ieq "GEMINI.md" -or $RelPath -ieq ".agents/README.md") {
        return $true
    }
    if ($RelPath -match "^\.claude/skills/[^/]+/SKILL\.md$") {
        return $true
    }
    if ($RelPath -match "^\.agents/context/[^/]+\.md$") {
        return $true
    }
    if ($RelPath -match "^\.agents/context/adr/[^/]+\.md$") {
        return $true
    }
    if ($RelPath -match "^\.agents/context/game-systems/[^/]+\.md$") {
        return $true
    }
    if ($RelPath -match "^\.agents/skills/[^/]+/SKILL\.md$") {
        return $true
    }
    return $false
}

function Get-AllEligibleOperationalDocs {
    $list = [System.Collections.Generic.List[string]]::new()
    foreach ($rootDoc in @("AGENTS.md", "CLAUDE.md", "GEMINI.md", ".agents/README.md")) {
        if (Test-Path (Join-Path $repoRoot ($rootDoc.Replace("/", "\")))) {
            $list.Add($rootDoc)
        }
    }
    foreach ($dirSpec in @(
        @{ Dir = ".agents/context"; Filter = "*.md"; Recurse = $false },
        @{ Dir = ".agents/context/adr"; Filter = "*.md"; Recurse = $false },
        @{ Dir = ".agents/context/game-systems"; Filter = "*.md"; Recurse = $false }
    )) {
        $fullDir = Join-Path $repoRoot ($dirSpec.Dir.Replace("/", "\"))
        if (Test-Path $fullDir) {
            foreach ($item in (Get-ChildItem -Path $fullDir -Filter $dirSpec.Filter -File)) {
                $rel = Normalize-RelPath ($item.FullName.Substring($repoRoot.Length + 1))
                $list.Add($rel)
            }
        }
    }
    $skillsRoot = Join-Path $repoRoot ".agents\skills"
    if (Test-Path $skillsRoot) {
        foreach ($skillDir in (Get-ChildItem -Path $skillsRoot -Directory)) {
            $skillMd = Join-Path $skillDir.FullName "SKILL.md"
            if (Test-Path $skillMd) {
                $rel = Normalize-RelPath ($skillMd.Substring($repoRoot.Length + 1))
                $list.Add($rel)
            }
        }
    }
    return @($list | Sort-Object -Unique)
}

function Resolve-TargetOperationalDocs {
    param(
        [switch]$UseChanged,
        [string[]]$ExplicitFiles
    )

    if ($ExplicitFiles -and $ExplicitFiles.Count -gt 0) {
        $candidates = [System.Collections.Generic.List[string]]::new()
        foreach ($entry in $ExplicitFiles) {
            if ([string]::IsNullOrWhiteSpace($entry)) { continue }
            foreach ($part in ($entry -split ",")) {
                if ([string]::IsNullOrWhiteSpace($part)) { continue }
                $rel = Normalize-RelPath $part
                if ((Test-IsEligibleOperationalDoc $rel) -and (Test-Path (Join-Path $repoRoot ($rel.Replace("/", "\"))))) {
                    $candidates.Add($rel)
                }
            }
        }
        return @($candidates | Sort-Object -Unique)
    }

    if ($UseChanged) {
        $candidates = [System.Collections.Generic.List[string]]::new()
        $trackedDiff = Invoke-GitLines -GitArgs @("diff", "--name-only", "--diff-filter=ACMR", "HEAD")
        $stagedDiff = Invoke-GitLines -GitArgs @("diff", "--cached", "--name-only", "--diff-filter=ACMR")
        $untracked = Invoke-GitLines -GitArgs @("ls-files", "--others", "--exclude-standard")
        foreach ($group in @($trackedDiff, $stagedDiff, $untracked)) {
            if ($null -eq $group) { continue }
            foreach ($line in $group) {
                if ([string]::IsNullOrWhiteSpace($line)) { continue }
                $rel = Normalize-RelPath $line
                if ((Test-IsEligibleOperationalDoc $rel) -and (Test-Path (Join-Path $repoRoot ($rel.Replace("/", "\"))))) {
                    $candidates.Add($rel)
                }
            }
        }
        return @($candidates | Sort-Object -Unique)
    }

    return Get-AllEligibleOperationalDocs
}

$findings = [System.Collections.Generic.List[object]]::new()

function Add-Finding {
    param(
        [string]$RuleId,
        [string]$Severity,
        [string]$RuleName,
        [string]$FilePath,
        [int]$LineNumber,
        [string]$Snippet,
        [string]$Note
    )
    $findings.Add([PSCustomObject]@{
        ruleId   = $RuleId
        severity = $Severity
        name     = $RuleName
        file     = $FilePath
        line     = $LineNumber
        snippet  = $Snippet
        note     = $Note
    })
}

function Test-IsPlaceholderOrRuntimePath {
    param([string]$Candidate)

    if ([string]::IsNullOrWhiteSpace($Candidate)) { return $true }

    # Glob, template, variable, or ellipsis syntax
    if ($Candidate -match '[\*\?<>\[\]\{\}\$]' -or $Candidate -like '*...*') {
        return $true
    }

    # Runtime-generated or gitignored folders whose internal files do not exist on clean checkouts
    if ($Candidate -match '^\.agents/context/tmp/.+' -and $Candidate -ine '.agents/context/tmp/.gitkeep') {
        return $true
    }
    if ($Candidate -match '^\.user-docs/evidences/.+' -and $Candidate -ine '.user-docs/evidences/.gitkeep') {
        return $true
    }
    if ($Candidate -match '^Assets/Data/.+') {
        return $true
    }
    # Per-developer, gitignored Claude Code settings
    if ($Candidate -ieq '.claude/settings.local.json') {
        return $true
    }

    # Illustrative sample names
    if ($Candidate -match '(^|/)(Foo|Bar|Baz|Example|MyFeature|MySystem|YourScript|NewFile|ModifiedFile|DeletedFile|AnotherFile|SomeFile)(\.[A-Za-z0-9]+)?$' -or
        $Candidate -match '(^|/)Path/To/') {
        return $true
    }

    return $false
}

function Get-LineBudget {
    param([string]$RelPath)

    if ($RelPath -ieq "AGENTS.md") { return 280 }
    if ($RelPath -ieq "GEMINI.md") { return 80 }
    if ($RelPath -ieq "CLAUDE.md") { return 80 }
    if ($RelPath -ieq ".agents/README.md") { return 80 }
    if ($RelPath -ieq ".agents/context/project-scripts-folder-map.md") { return 400 }
    if ($RelPath -match "^\.agents/context/[^/]+\.md$") { return 260 }
    if ($RelPath -match "^\.agents/context/adr/[^/]+\.md$") { return 200 }
    if ($RelPath -match "^\.agents/context/game-systems/[^/]+\.md$") { return 420 }
    if ($RelPath -match "^\.agents/skills/([^/]+)/SKILL\.md$") {
        $skillName = $Matches[1]
        $overrides = @{
            "unity-testing"      = 520
            "code-testing"       = 400
            "test-anti-patterns" = 320
        }
        if ($overrides.ContainsKey($skillName)) {
            return $overrides[$skillName]
        }
        return 220
    }
    return 0
}

$targetDocs = Resolve-TargetOperationalDocs -UseChanged:$ChangedOnly -ExplicitFiles:$Files
$isScopedRun = $ChangedOnly -or ($Files -and $Files.Count -gt 0)
$shouldRunRegistryChecks = (-not $isScopedRun)

if ($isScopedRun) {
    $rawScopeList = [System.Collections.Generic.List[string]]::new()
    if ($Files -and $Files.Count -gt 0) {
        foreach ($entry in $Files) {
            if ([string]::IsNullOrWhiteSpace($entry)) { continue }
            foreach ($part in ($entry -split ",")) {
                if (-not [string]::IsNullOrWhiteSpace($part)) {
                    $rawScopeList.Add((Normalize-RelPath $part))
                }
            }
        }
    } else {
        foreach ($d in $targetDocs) { $rawScopeList.Add($d) }
    }
    foreach ($p in $rawScopeList) {
        if ($p -ieq "AGENTS.md" -or $p -like ".agents/skills/*" -or $p -like ".claude/skills/*") {
            $shouldRunRegistryChecks = $true
            break
        }
    }
}

$pathPattern = '(?<![A-Za-z0-9_./:\\-])((?:Assets|\.agents|\.claude|\.githooks|\.github|Packages|ProjectSettings)/[A-Za-z0-9_./*\-\[\]<>{}?\$&]+|AGENTS\.md|CLAUDE\.md|GEMINI\.md)'
$mdLinkPattern = '\[[^\]]+\]\((?:file:///)?(?:Assets|\.agents)/[^)]+\)'
$backtickPathPattern = '`(?:Assets|\.agents)/[^`\s]+`'

# ------------------------------------------------------------------
# Per-File Rules: HARN001 (Dead Paths), HARN005 (Line Budget), HARN006 (Formatting)
# ------------------------------------------------------------------
foreach ($relPath in $targetDocs) {
    $fullPath = Join-Path $repoRoot ($relPath.Replace("/", "\"))
    if (-not (Test-Path $fullPath)) { continue }

    $lines = @(Get-Content -Path $fullPath)
    $lineCount = $lines.Count

    # HARN005: Line-Budget Guard
    if (-not $SkipSizeBudgets) {
        $budget = Get-LineBudget -RelPath $relPath
        if ($budget -gt 0 -and $lineCount -gt $budget) {
            Add-Finding -RuleId "HARN005" -Severity "Warning" -RuleName "Context Bloat Line-Budget Exceeded" `
                -FilePath $relPath -LineNumber 1 -Snippet "$lineCount lines (budget: $budget)" `
                -Note "Operational file exceeds its soft line budget ($lineCount > $budget). Trim, deduplicate, or graduate prose rules into deterministic scripts."
        }
    }

    $inCodeFence = $false
    $isGameSystemDoc = ($relPath -match "^\.agents/context/game-systems/[^/]+\.md$")

    for ($i = 0; $i -lt $lineCount; $i++) {
        $lineNum = $i + 1
        $lineText = $lines[$i]
        $trimmed = $lineText.Trim()

        if ($trimmed -match '^`{3,}') {
            $inCodeFence = -not $inCodeFence
            continue
        }
        if ($inCodeFence) {
            continue
        }

        # HARN006: Plain-text path formatting in game-system docs
        if ($isGameSystemDoc) {
            if ($lineText -match $mdLinkPattern) {
                Add-Finding -RuleId "HARN006" -Severity "Warning" -RuleName "Operational Doc Path Formatting Violation" `
                    -FilePath $relPath -LineNumber $lineNum -Snippet $trimmed `
                    -Note "Write file and directory paths in game-system docs as plain text without markdown links."
            }
            elseif ($lineText -match $backtickPathPattern) {
                $btMatch = $Matches[0]
                if ($btMatch -notmatch '[\*\?<>\[\]\{\}\$]') {
                    Add-Finding -RuleId "HARN006" -Severity "Warning" -RuleName "Operational Doc Path Formatting Violation" `
                        -FilePath $relPath -LineNumber $lineNum -Snippet $trimmed `
                        -Note "Write file and directory paths in game-system docs as plain text without backticks ($btMatch)."
                }
            }
        }

        # HARN001: Dead Repository Path References
        if ($lineText -match '<!--\s*harness-ignore-path\s*-->') {
            continue
        }

        $pathMatches = [regex]::Matches($lineText, $pathPattern)
        foreach ($m in $pathMatches) {
            $rawCandidate = $m.Groups[1].Value
            $candidate = $rawCandidate -replace '#.*$', ''
            $candidate = $candidate.TrimEnd('.', ',', ':', ';', ')', '"', "'", '`', '!', '?')

            if (Test-IsPlaceholderOrRuntimePath -Candidate $candidate) {
                continue
            }

            $targetFull = Join-Path $repoRoot ($candidate.Replace("/", "\"))
            if (-not (Test-Path -LiteralPath $targetFull)) {
                Add-Finding -RuleId "HARN001" -Severity "Error" -RuleName "Dead Repository Path Reference" `
                    -FilePath $relPath -LineNumber $lineNum -Snippet $candidate `
                    -Note "Referenced path '$candidate' does not exist in the repository. Update, remove, or mark intentional historical references with <!-- harness-ignore-path -->."
            }
        }
    }
}

# ------------------------------------------------------------------
# Skill Registry Rules: HARN002 (Frontmatter), HARN003 (Descriptor), HARN004 (AGENTS.md Parity)
# ------------------------------------------------------------------
$skillsRootDir = Join-Path $repoRoot ".agents\skills"
$discoveredSkills = [System.Collections.Generic.List[string]]::new()

if ($shouldRunRegistryChecks -and (Test-Path $skillsRootDir)) {
    foreach ($skillDir in (Get-ChildItem -Path $skillsRootDir -Directory | Sort-Object Name)) {
        $skillName = $skillDir.Name
        $discoveredSkills.Add($skillName)
        $skillMdRel = ".agents/skills/$skillName/SKILL.md"
        $skillMdFull = Join-Path $skillDir.FullName "SKILL.md"
        $yamlRel = ".agents/skills/$skillName/agents/openai.yaml"
        $yamlFull = Join-Path $skillDir.FullName "agents\openai.yaml"

        $disableModelInvocation = $false

        if (-not (Test-Path $skillMdFull)) {
            Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Missing SKILL.md" `
                -FilePath $skillMdRel -LineNumber 1 -Snippet $skillName `
                -Note "Skill directory '.agents/skills/$skillName/' is missing required SKILL.md."
        } else {
            $skillLines = @(Get-Content -Path $skillMdFull)
            if ($skillLines.Count -lt 3 -or $skillLines[0].Trim() -ne "---") {
                Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Invalid Skill Frontmatter" `
                    -FilePath $skillMdRel -LineNumber 1 -Snippet "Missing opening YAML frontmatter '---'" `
                    -Note "SKILL.md must begin with YAML frontmatter defining 'name' and 'description'."
            } else {
                $endIdx = -1
                for ($k = 1; $k -lt $skillLines.Count; $k++) {
                    if ($skillLines[$k].Trim() -eq "---") {
                        $endIdx = $k
                        break
                    }
                }
                if ($endIdx -lt 0) {
                    Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Unterminated Skill Frontmatter" `
                        -FilePath $skillMdRel -LineNumber 1 -Snippet "Missing closing '---'" `
                        -Note "SKILL.md YAML frontmatter is not terminated with '---'."
                } else {
                    $frontmatterText = ($skillLines[1..($endIdx - 1)] -join "`n")
                    $nameMatch = [regex]::Match($frontmatterText, '(?m)^name:\s*["'']?([^"''\r\n]+)["'']?\s*$')
                    $descMatch = [regex]::Match($frontmatterText, '(?m)^description:\s*(.+)$')
                    if (-not $nameMatch.Success) {
                        Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Missing Skill Name" `
                            -FilePath $skillMdRel -LineNumber 2 -Snippet $skillName `
                            -Note "SKILL.md frontmatter must specify 'name: $skillName'."
                    } elseif ($nameMatch.Groups[1].Value.Trim() -ne $skillName) {
                        Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Skill Name Mismatch" `
                            -FilePath $skillMdRel -LineNumber 2 -Snippet $nameMatch.Groups[1].Value.Trim() `
                            -Note "Frontmatter name '$($nameMatch.Groups[1].Value.Trim())' does not match folder name '$skillName'."
                    }

                    if (-not $descMatch.Success) {
                        Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Missing Skill Description" `
                            -FilePath $skillMdRel -LineNumber 2 -Snippet $skillName `
                            -Note "SKILL.md frontmatter must specify a 'description' with 'Use when:' trigger guidance."
                    } elseif ($frontmatterText -notmatch 'Use when:') {
                        Add-Finding -RuleId "HARN002" -Severity "Error" -RuleName "Missing 'Use when:' Trigger" `
                            -FilePath $skillMdRel -LineNumber 3 -Snippet $descMatch.Groups[1].Value.Trim() `
                            -Note "Skill description must contain explicit 'Use when:' trigger phrasing for reliable discovery."
                    }

                    if ($frontmatterText -match '(?m)^disable-model-invocation:\s*true\s*$') {
                        $disableModelInvocation = $true
                    }
                }
            }
        }

        # HARN003: Codex Descriptor Parity
        if (-not (Test-Path $yamlFull)) {
            Add-Finding -RuleId "HARN003" -Severity "Error" -RuleName "Missing Codex Descriptor" `
                -FilePath $yamlRel -LineNumber 1 -Snippet $skillName `
                -Note "Skill '$skillName' is missing agents/openai.yaml descriptor."
        } else {
            $yamlText = (Get-Content -Path $yamlFull -Raw)
            foreach ($reqKey in @("display_name", "short_description", "default_prompt")) {
                if ($yamlText -notmatch "(?m)^\s*${reqKey}:\s*\S") {
                    Add-Finding -RuleId "HARN003" -Severity "Error" -RuleName "Incomplete Codex Descriptor" `
                        -FilePath $yamlRel -LineNumber 1 -Snippet "Missing $reqKey" `
                        -Note "agents/openai.yaml for '$skillName' must define non-empty '$reqKey'."
                }
            }
            if ($disableModelInvocation -and ($yamlText -notmatch '(?m)^\s*allow_implicit_invocation:\s*false\s*$')) {
                Add-Finding -RuleId "HARN003" -Severity "Error" -RuleName "User-Only Policy Mismatch" `
                    -FilePath $yamlRel -LineNumber 1 -Snippet "disable-model-invocation: true vs openai.yaml" `
                    -Note "SKILL.md sets 'disable-model-invocation: true', so agents/openai.yaml must set 'allow_implicit_invocation: false'."
            }
        }
    }

    # HARN007: Claude Code Skill Stub Parity (generated by sync-claude-skills.ps1)
    $syncClaudePath = Join-Path $repoRoot ".agents\scripts\sync-claude-skills.ps1"
    if (Test-Path $syncClaudePath) {
        $stubDrift = @(& $syncClaudePath -Check -AsObjects)
        foreach ($d in $stubDrift) {
            Add-Finding -RuleId "HARN007" -Severity "Error" -RuleName "Claude Code Skill Stub Drift" `
                -FilePath $d.path -LineNumber 1 -Snippet $d.reason `
                -Note "Regenerate stubs with: powershell -ExecutionPolicy Bypass -File .agents/scripts/sync-claude-skills.ps1 (never hand-edit .claude/skills/)."
        }
    } else {
        Add-Finding -RuleId "HARN007" -Severity "Error" -RuleName "Missing Claude Code Stub Generator" `
            -FilePath ".agents/scripts/sync-claude-skills.ps1" -LineNumber 1 -Snippet "missing" `
            -Note "HARN007 requires .agents/scripts/sync-claude-skills.ps1 to verify .claude/skills/ stub parity."
    }

    # HARN004: AGENTS.md Skill Registry Parity
    $agentsMdFull = Join-Path $repoRoot "AGENTS.md"
    if (Test-Path $agentsMdFull) {
        $agentsLines = @(Get-Content -Path $agentsMdFull)
        $inSkillsSection = $false
        $listedSkills = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
        $skillsSectionLine = 1

        for ($i = 0; $i -lt $agentsLines.Count; $i++) {
            $line = $agentsLines[$i]
            if ($line -match '^##\s+Agent Skills\s*$') {
                $inSkillsSection = $true
                $skillsSectionLine = $i + 1
                continue
            }
            if ($inSkillsSection -and $line -match '^##\s+') {
                break
            }
            if ($inSkillsSection -and $line -match '^\s*-\s+`([a-z0-9-]+)`\s*:') {
                [void]$listedSkills.Add($Matches[1])
            }
        }

        foreach ($s in $discoveredSkills) {
            if (-not $listedSkills.Contains($s)) {
                Add-Finding -RuleId "HARN004" -Severity "Warning" -RuleName "Undocumented Skill in AGENTS.md" `
                    -FilePath "AGENTS.md" -LineNumber $skillsSectionLine -Snippet $s `
                    -Note "Skill '.agents/skills/$s/' exists on disk but is not listed under '## Agent Skills' in AGENTS.md."
            }
        }
        foreach ($listed in $listedSkills) {
            if (-not ($discoveredSkills -contains $listed)) {
                Add-Finding -RuleId "HARN004" -Severity "Warning" -RuleName "Stale Skill Entry in AGENTS.md" `
                    -FilePath "AGENTS.md" -LineNumber $skillsSectionLine -Snippet $listed `
                    -Note "AGENTS.md lists skill '$listed', but '.agents/skills/$listed/' does not exist."
            }
        }
    }
}

$errorCount = @($findings | Where-Object { $_.severity -eq "Error" }).Count
$warningCount = @($findings | Where-Object { $_.severity -eq "Warning" }).Count
$failed = ($errorCount -gt 0) -or ($StrictWarnings -and $warningCount -gt 0)

if ($Json) {
    $payload = [PSCustomObject]@{
        schemaVersion    = 1
        docsAudited      = $targetDocs.Count
        skillsAudited    = $discoveredSkills.Count
        errorCount       = $errorCount
        warningCount     = $warningCount
        strictWarnings   = [bool]$StrictWarnings
        result           = if ($failed) { "FAIL" } else { "PASS" }
        findings         = @($findings)
    }
    Write-Output ($payload | ConvertTo-Json -Depth 5)
} else {
    $scopeLabel = if ($Files -and $Files.Count -gt 0) {
        "Explicit Files ($($targetDocs.Count) operational doc(s))"
    } elseif ($ChangedOnly) {
        "Changed/Untracked Operational Docs ($($targetDocs.Count))"
    } else {
        "Full Harness Audit ($($targetDocs.Count) doc(s), $($discoveredSkills.Count) skill(s))"
    }

    Write-Host "==================================================" -ForegroundColor Cyan
    Write-Host " Running Car Survivors Agent Harness Validator" -ForegroundColor Cyan
    Write-Host " Scope: $scopeLabel" -ForegroundColor Cyan
    Write-Host "==================================================" -ForegroundColor Cyan

    foreach ($f in $findings) {
        $fullLink = "file:///$((Join-Path $repoRoot ($f.file.Replace('/', '\'))).Replace('\', '/'))#L$($f.line)"
        if ($f.severity -eq "Error") {
            Write-Host "[$($f.ruleId)] ERROR: $($f.name)" -ForegroundColor Red
        } else {
            Write-Host "[$($f.ruleId)] WARN: $($f.name)" -ForegroundColor Yellow
        }
        Write-Host "  File: $fullLink" -ForegroundColor White
        Write-Host "  Line $($f.line): $($f.snippet)" -ForegroundColor Gray
        Write-Host "  Note: $($f.note)`n" -ForegroundColor DarkGray
    }

    $errColor = if ($errorCount -gt 0) { "Red" } else { "Green" }
    $warnColor = if ($warningCount -gt 0) { "Yellow" } else { "Green" }

    Write-Host "==================================================" -ForegroundColor Cyan
    Write-Host " Agent Harness Health Summary" -ForegroundColor Cyan
    Write-Host " Docs Audited:    $($targetDocs.Count)" -ForegroundColor White
    Write-Host " Skills Audited:  $($discoveredSkills.Count)" -ForegroundColor White
    Write-Host " Errors Found:    $errorCount" -ForegroundColor $errColor
    Write-Host " Warnings Found:  $warningCount" -ForegroundColor $warnColor
    Write-Host "==================================================" -ForegroundColor Cyan

    if ($failed) {
        Write-Host "`nResult: Harness Audit FAILED ($errorCount error(s), $warningCount warning(s); StrictWarnings=$StrictWarnings)." -ForegroundColor Red
    } else {
        Write-Host "`nResult: Harness Audit PASSED cleanly!" -ForegroundColor Green
    }
}

if ($failed) {
    exit 1
} else {
    exit 0
}
