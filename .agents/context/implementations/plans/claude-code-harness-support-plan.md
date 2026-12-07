# Implementation Plan - Claude Code Harness Support

Date: 2026-12-07

Claude Code is joining Codex and Gemini/Antigravity as a supported coding agent. Today Claude Code reads none of the harness entry points on its own: it loads CLAUDE.md (not AGENTS.md) and discovers project skills only under .claude/skills/ (not .agents/skills/). Its own features can also bypass repository invariants: plan mode writes plans to the user profile, auto-memory persists project facts outside the repository, and built-in commands (/init, /code-review, commit/PR flows) compete with repository skills.

This plan adds a thin Claude Code overlay, mirroring how GEMINI.md and agents/openai.yaml already serve Gemini and Codex. The vendor-neutral sources stay authoritative:

- AGENTS.md remains the single entry point.
- .agents/ remains the single source of truth for context, skills, and scripts.
- GEMINI.md and every agents/openai.yaml descriptor are preserved unchanged.
- Claude-only artifacts are generated from, or point back to, .agents/ and are enforced by the existing harness validator.

## User Review Required

> [!IMPORTANT]
> - New root file CLAUDE.md and new tracked folder .claude/ (generated skill stubs, shared settings).
> - check-harness.ps1 gains a new Error-severity rule (HARN007) that fails the harness when Claude skill stubs drift from .agents/skills/.
> - git-commit and pre-commit-evidence are documented as user-only, and their openai.yaml descriptors already set allow_implicit_invocation: false. Their SKILL.md frontmatter, however, lacks disable-model-invocation: true, so Claude Code could auto-invoke them. The plan adds that flag to the source SKILL.md files. This is a vendor-neutral metadata fix and does not change behavior for Codex or Gemini.

## Open Questions

Resolved by the user on 2026-12-07:
- Skill exposure mechanism: generated redirect stubs in .claude/skills/ (chosen over a directory symlink or no exposure).
- Shared .claude/settings.json: yes, with a minimal allowlist for read-only validation commands. It also sets plansDirectory to the gitignored .agents/context/tmp/claude-plans/, so plan-mode copies stay inside the repository instead of the user profile.
- Add disable-model-invocation: true to the git-commit and pre-commit-evidence source SKILL.md files: approved.

## Proposed Changes

### Claude Code Overlay (new, Claude-specific)

#### [NEW] CLAUDE.md
- Thin overlay, about 60 to 80 lines, same role as GEMINI.md. It begins with an @AGENTS.md import so Claude Code auto-loads the vendor-neutral entry point every session. It does not duplicate AGENTS.md content. It holds only Claude-specific directives:
  - Plan mode: the in-repo file under .agents/context/implementations/plans/ is authoritative and must be written before exiting plan mode. The plan-mode file under the user profile is a UI copy only.
  - Auto-memory: never a substitute for .agents/ docs. Durable project rules and decisions go into .agents/ files (with user approval), not memory.
  - Scratch: the Claude session scratchpad is fine for private scratch. Anything another agent, subagent, or session must read goes under .agents/context/tmp/.
  - Skills: .claude/skills/ holds generated stubs. Edit the .agents/skills/ source and regenerate; never hand-edit stubs. Companion and chained skills are followed by reading .agents/skills/<name>/SKILL.md directly. Skills marked disable-model-invocation are user-only for Claude.
  - Built-in command precedence: /init must not overwrite CLAUDE.md. Built-in review, simplify, commit, and PR flows do not replace repository skills (architecture-review, preserve-coding-standards, git-commit, git-pr). Any commit must satisfy the CSR-<number> branch and subject rules enforced by .githooks/commit-msg.
  - Subagents: batch-* skills delegate via the Agent tool. Handoff files live in .agents/context/tmp/. Prompts name the owning skill file and scope.
  - Shell: run .agents/scripts/*.ps1 through PowerShell as documented in AGENTS.md.
  - Restate the test authoring/execution guardrail in one short block (Claude-specific tendency to self-verify by running tests).

#### [NEW] .claude/skills/<skill-name>/SKILL.md (one per .agents/skills/ entry, 31 stubs)
- Generated redirect stubs. Frontmatter copies name, description, and disable-model-invocation from the source. The body instructs Claude to read and follow .agents/skills/<skill-name>/SKILL.md and to resolve bundled resources under .agents/skills/<skill-name>/. Each stub carries a generated-file header comment naming the source and the sync script.

#### [NEW] .agents/scripts/sync-claude-skills.ps1
- Deterministic generator: (re)writes stubs from .agents/skills/*/SKILL.md frontmatter and removes orphan stub folders. Supports -Check (no writes, exit 1 on drift) for CI and harness reuse.

#### [NEW] .claude/settings.json
- plansDirectory set to .agents/context/tmp/claude-plans (gitignored). Minimal shared permission allowlist for read-only validation commands only. No hooks, no deny rules that would block existing skills (create-user-doc legitimately writes .user-docs/).

### Vendor-Neutral Harness (modified, Codex/Gemini preserved)

#### [MODIFY] AGENTS.md
- Agent Source Order and Work Workflow step 2: name vendor overlays generically ("CLAUDE.md under Claude Code, GEMINI.md under Gemini/Antigravity").
- Agent Descriptors: add one paragraph on generated Claude Code stubs in .claude/skills/ (regenerate via sync-claude-skills.ps1). The Codex paragraph is kept verbatim.
- Validation: harness validator scope includes CLAUDE.md and .claude/skills/.
- Documentation Maintenance: adding or renaming a skill requires both the openai.yaml descriptor and a stub regeneration.

#### [MODIFY] .agents/README.md
- Discovery Order: add CLAUDE.md alongside GEMINI.md.
- Source of Truth Policy: .claude/ content is compatibility-only and generated from .agents/ (mirrors the existing .github line).
- Structure: list sync-claude-skills.ps1 under scripts/.

#### [MODIFY] .agents/scripts/check-harness.ps1
- Treat CLAUDE.md as an eligible operational doc (dead-path scan, line budget 80, same as GEMINI.md), and recognize CLAUDE.md and .claude/ in the path pattern.
- New HARN007 (Error) - Claude skill stub parity: every skill has a stub; name, description, and disable-model-invocation match the source; no orphan stubs. Runs with the existing registry checks; also triggered when .claude/skills/ files are in scope.
- Synopsis updated from six to seven rules. HARN003 (Codex) is unchanged.

#### [MODIFY] .agents/scripts/verify-change.ps1
- Gate 2 harness scope also triggers on CLAUDE.md and .claude/skills/ paths. No gate criteria change.

#### [MODIFY] .agents/skills/git-commit/SKILL.md, .agents/skills/pre-commit-evidence/SKILL.md
- Add disable-model-invocation: true to frontmatter, aligning with their existing openai.yaml policy and the AGENTS.md user-only list.

#### [MODIFY] .agents/context/adr/ADR-006-self-improving-agent-harness.md
- Add CLAUDE.md to the governance file list and HARN007 to the rule list (amendment note dated 2026-12-07).

#### [MODIFY] .agents/context/project-coding-standards.md
- Reserved operational filenames: add CLAUDE.md.

#### [MODIFY] .agents/skills/improve-harness/SKILL.md
- Add CLAUDE.md to Required Sources and Zone A protected policy files; mention Claude stub parity next to Codex descriptors.

#### [MODIFY] .agents/skills/verification-before-completion/SKILL.md
- "Per AGENTS.md and GEMINI.md" becomes "Per AGENTS.md and its vendor overlays (CLAUDE.md, GEMINI.md)".

#### [MODIFY] .gitignore
- Ignore /.claude/settings.local.json (per-developer Claude Code settings).

### Explicitly Unchanged
- GEMINI.md, all .agents/skills/*/agents/openai.yaml descriptors, HARN003, .githooks/*, .github/workflows/*, skill workflow bodies.

## Verification Plan

### Automated Checks
- Harness health (full audit, including the new HARN007):
```powershell
powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1 -StrictWarnings
```
- Stub generator idempotence and drift detection:
```powershell
powershell -ExecutionPolicy Bypass -File .agents/scripts/sync-claude-skills.ps1 -Check
```
- No C# changes, so no compilation is required; no tests are added or run.

### Manual Verification
1. Start a fresh Claude Code session at the repository root and confirm AGENTS.md content is loaded through the CLAUDE.md import.
2. Confirm repository skills appear in Claude Code's skill list, and that user-only skills (git-commit, git-pr, unity-write-tests, ...) are invocable only via slash command.
3. Confirm Codex still lists skills via agents/openai.yaml and that Gemini/Antigravity behavior is unchanged (GEMINI.md untouched).
