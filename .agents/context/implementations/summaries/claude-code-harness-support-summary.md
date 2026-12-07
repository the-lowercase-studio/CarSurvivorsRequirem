# Implementation Summary - Claude Code Harness Support

Date: 2026-12-07

## Overview

Claude Code is now a supported coding agent alongside Codex and Gemini/Antigravity. It gets a thin overlay that loads the vendor-neutral harness and closes Claude-specific bypasses: plan files in the user profile, auto-memory as a shadow source of truth, built-in commit/review flows, and test self-verification. AGENTS.md and .agents/ remain the single source of truth. GEMINI.md, every agents/openai.yaml descriptor, HARN003, .githooks/, and .github/workflows/ are unchanged.

## Key Changes

### Claude Code Overlay (new)
- CLAUDE.md: 60-line overlay. It imports AGENTS.md (the @AGENTS.md line) so Claude Code auto-loads the shared guide, then adds only Claude-specific rules: plan mode and in-repo storage, auto-memory limits, scratch versus .agents/context/tmp/, skill stub workflow, built-in command precedence (/init must not overwrite, repository skills beat built-in review and commit flows, CSR commit rules), subagent handoffs, PowerShell validation, and the test authoring/execution guardrail.
- .claude/skills/<skill-name>/SKILL.md (31 stubs): generated redirect stubs. Each copies name, description, and disable-model-invocation from the source skill and points to .agents/skills/<skill-name>/SKILL.md.
- .claude/settings.json: plansDirectory set to the gitignored .agents/context/tmp/claude-plans, plus a minimal allowlist (Bash and PowerShell tools) for dotnet build, git status/diff/log, check-architecture.ps1, check-harness.ps1, sync-claude-skills.ps1 -Check, and verify-change.ps1 -SkipTests. No hooks, no deny rules.
- .agents/scripts/sync-claude-skills.ps1: deterministic stub generator. It writes or refreshes stubs, removes orphans, and supports -Check (exit 1 on drift) and -AsObjects (used by check-harness.ps1).

### Vendor-Neutral Harness (modified)
- .agents/scripts/check-harness.ps1: CLAUDE.md is an eligible operational doc (dead-path scan, 80-line budget). Stub files are eligible for scoped runs and trigger registry checks. The path pattern recognizes .claude/ and CLAUDE.md, and .claude/settings.local.json is treated as a runtime path. New HARN007 (Error) reports missing, stale, and orphan Claude stubs.
- .agents/scripts/verify-change.ps1: the Gate 2 harness scope also triggers on CLAUDE.md and .claude/skills/. Gate criteria are unchanged.
- .agents/skills/git-commit/SKILL.md, .agents/skills/pre-commit-evidence/SKILL.md: added disable-model-invocation: true, matching their existing openai.yaml policy and the AGENTS.md user-only list.
- AGENTS.md: the project map lists the vendor overlays. Agent Descriptors documents the Claude stubs (the Codex paragraph is kept verbatim). Work Workflow step 2, Validation scope, and Documentation Maintenance now cover CLAUDE.md and stub regeneration.
- .agents/README.md: the scripts list, Discovery Order, and Source of Truth Policy now cover .claude/ as compatibility-only, generated content.
- .agents/context/adr/ADR-006-self-improving-agent-harness.md: rule list (seven rules), Gate 2 scope, Zone A (CLAUDE.md guardrails), and a dated Amendments entry.
- .agents/context/project-coding-standards.md: CLAUDE.md added to the reserved operational filenames.
- .agents/skills/improve-harness/SKILL.md: CLAUDE.md added to Required Sources and Zone A, and stub regeneration added to the invariants.
- .agents/skills/verification-before-completion/SKILL.md: the policy reference now names both vendor overlays.
- .gitignore: ignores /.claude/settings.local.json and /.claude/worktrees/.

## Documentation & Standards

- Implementation Plan: .agents/context/implementations/plans/claude-code-harness-support-plan.md
- English-only content and plain-text repository paths in prose. No C# was changed, so the C# coding standards do not apply.

## Verification Performed

### Compilation & Automated Checks
- No C# changes; compilation not required. Automated tests: not run (not requested).
- Stub generator: the first run wrote 31 stubs. `sync-claude-skills.ps1 -Check` then reported in sync (exit 0), confirming idempotence.
- HARN007 negative test: one hand-edited stub plus one fake orphan stub produced 2 HARN007 errors on a scoped run (`-Files .claude/skills/di-integration/SKILL.md,CLAUDE.md`, exit 1). A single sync run repaired both, wrote 1 stub, removed 1 orphan, and -Check returned to exit 0.
- `check-harness.ps1 -ChangedOnly -StrictWarnings`: PASSED (40 docs, 0 errors, 0 warnings).
- `check-harness.ps1 -StrictWarnings` (full audit, 71 docs, 31 skills): 1 pre-existing error unrelated to this change. HARN001 in .agents/context/game-systems/enemies-system.md line 66 references Assets/ScriptableObjects/Enemy/Basic/Barrel/BarrelExplosionConfigSO.cs, which the user's uncommitted asset reorganization moved to Assets/ScriptableObjects/Enemy/Basic/BarrelExplosionConfigSO.cs. Left untouched to protect in-progress user work.
- .claude/settings.json parses as valid JSON.

### Manual Verification
- Pending in a fresh Claude Code session: confirm AGENTS.md content loads via CLAUDE.md, repository skills appear in the skill list, and user-only skills are invocable only as slash commands. Claude Code may ask once to approve the AGENTS.md import.
- Pending for other vendors: Codex still lists skills via agents/openai.yaml, and Gemini/Antigravity still reads GEMINI.md (both untouched).

## Harness Friction

- [Category: DocsDrift] [SuggestedLayer: SystemDoc] .agents/context/game-systems/enemies-system.md still points at the pre-reorganization Barrel folder. Update it together with the in-progress enemy asset move.

## Follow-up / Unity Editor Steps

1. No Unity Editor setup required.
2. When a skill is added, renamed, or its frontmatter changes, run `powershell -ExecutionPolicy Bypass -File .agents/scripts/sync-claude-skills.ps1` (HARN007 fails until you do).
