---
name: improve-harness
description: "Use when: explicitly invoked by the user to analyze harness telemetry, recorded friction entries, and harness health checks, then propose and apply user-approved, pruning-paired improvements to Car Survivors agent scripts, skills, and context docs. Never run autonomously."
disable-model-invocation: true
---

# Improve Harness Skill

Use this skill to run a human-gated retrospective on the Car Survivors agent harness. It turns recurring gate failures, recorded workflow friction, and operational documentation drift into small, validated, pruning-paired upgrades—preferring deterministic scripts over additional prose.

## Invocation Authority Guardrail

- **User-Invoked Only**: Execute this skill ONLY when the user explicitly requests it (for example naming `/improve-harness` or `improve-harness`). Never run it autonomously at the end of a feature, bug fix, refactor, or commit.
- **Hard Approval Gate**: Present all proposed harness changes in a concise table and wait for explicit user approval of which proposal IDs to apply before editing any tracked repository file.
- **No Unsolicited Plans/Summaries**: Routine micro-maintenance runs of this skill do not require creating a separate plan or summary under .agents/context/implementations/ unless the user approves a major multi-file harness refactor.

## Required Sources

- AGENTS.md
- CLAUDE.md
- GEMINI.md
- .agents/README.md
- .agents/context/adr/ADR-006-self-improving-agent-harness.md
- .agents/skills/agent-docs-review/SKILL.md
- .agents/context/tmp/harness-events.jsonl (if present)
- .agents/context/tmp/harness-friction.jsonl (if present)
- Active summaries under .agents/context/implementations/summaries/ (check `## Harness Friction` sections)

## Three-Zone Safety Model

1. **Zone A - Protected Evaluators and Governance (No Autonomous Weakening)**:
   - .agents/scripts/verify-change.ps1 (existing gate pass/fail criteria), .githooks/pre-commit, .githooks/commit-msg, .github/workflows/ci.yml, and Test Authoring / Security policies in AGENTS.md, CLAUDE.md, and GEMINI.md.
   - Never weaken, bypass, or delete an existing verification gate or safety rule to make failures disappear. Only strictly additive checks or evidence-backed false-positive bug fixes may be proposed, with explicit user review of the exact diff.
2. **Zone B - Evolvable Harness Layer (Proposal -> User Approval -> Apply -> Verify)**:
   - .agents/scripts/check-architecture.ps1, .agents/scripts/check-harness.ps1, .agents/skills/, .agents/context/game-systems/, and .agents/context/.
3. **Zone C - Local Telemetry and Friction Ledgers (Gitignored)**:
   - .agents/context/tmp/harness-events.jsonl and .agents/context/tmp/harness-friction.jsonl.

## Rule-to-Linter Graduation Ladder

For every recurring failure pattern (2+ occurrences, high-impact incident, or verified `HARN001` dead path), evaluate fixes strictly in this priority order:

1. **Deterministic Script / Linter**: Add or refine a static rule in .agents/scripts/check-architecture.ps1 or .agents/scripts/check-harness.ps1 whenever the mistake can be detected mechanically.
2. **System Documentation**: Fix stale file maps, invariants, or runtime flows in .agents/context/game-systems/.
3. **Targeted Skill**: Clarify a missing step, guardrail, or failure mode inside the specific owning skill under .agents/skills/.
4. **Global Context (Last Resort)**: Edit .agents/context/project-coding-standards.md, .agents/context/ai-game-dev-best-practices.md, or AGENTS.md ONLY if the rule applies universally and cannot be statically enforced.

## Anti-Bloat and Pruning Rules

- **Soft Proposal Cap**: Propose at most **3 strategic harness upgrades** per session to control blast radius and keep human review sharp. Mechanical bulk cleanups of one category (such as repairing multiple dead paths) count as a single grouped proposal. The user may explicitly ask to expand the batch.
- **Paired Pruning**: Every proposed prose addition to AGENTS.md, .agents/context/, or a SKILL.md must be paired with a compression or pruning check using .agents/skills/agent-docs-review/SKILL.md. When a prose rule graduates into a linter rule, trim or remove redundant prose.
- **Noise Filter**: Ignore isolated one-off typos or transient environment hiccups unless severity is high.

## Execution Workflow

1. **Collect Evidence**:
   - Run the harness health validator in JSON mode:
     ```powershell
     powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1 -Json
     ```
   - Read .agents/context/tmp/harness-events.jsonl (if present) and aggregate failure frequencies by gate, `buildDiagnosticCodes`, `archRuleIds`, and `harnessRuleIds`.
   - Read open entries (`status: "open"`) from .agents/context/tmp/harness-friction.jsonl (if present) and scan `## Harness Friction` sections in any active files under .agents/context/implementations/summaries/.
   - Incorporate any friction notes the user provided directly in the request.

2. **Diagnose and Verify Ground Truth**:
   - Cluster signals by root cause (`DocsDrift`, `LinterMiss`, `SkillGap`, `Tooling`, `UserCorrection`, `ContextBloat`).
   - Before proposing any change, inspect the actual C# source files, scripts, or markdown files involved so proposals are grounded in current repository truth.

3. **Present Bounded Proposal Table (Stop for Approval)**:
   - Present a concise table with columns: `ID`, `Evidence / Frequency`, `Tier (Linter/SystemDoc/Skill/Context)`, `Zone (A/B)`, `Target File(s)`, `Proposed Change`, and `Paired Pruning`.
   - Stop and wait for explicit user approval of which proposal IDs to implement.

4. **Apply Approved Patches**:
   - Edit only the user-approved targets.
   - Enforce repository invariants: English-only content, plain-text relative paths (no markdown links or backticks on repo paths in operational docs), and valid YAML frontmatter / Codex descriptors for skills, and regenerated Claude Code stubs (.agents/scripts/sync-claude-skills.ps1) after any skill frontmatter change.

5. **Validate Harness Integrity**:
   - Run:
     ```powershell
     powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1 -StrictWarnings
     ```
   - If .agents/scripts/check-architecture.ps1 was modified, run a full scan across Assets/Scripts to verify zero unintended false positives:
     ```powershell
     powershell -ExecutionPolicy Bypass -File .agents/scripts/check-architecture.ps1
     ```
   - Run .agents/scripts/verify-change.ps1 -SkipBuild -SkipTests -SkipUnityEditor (or with build when C# files are touched) to confirm Gate 2 and Gate 4 pass cleanly.

6. **Update Local Friction Ledger and Report**:
   - For each addressed entry in .agents/context/tmp/harness-friction.jsonl, update `status` from `open` to `resolved` and record `resolvedAtUtc` and `resolutionSummary` (keep raw telemetry in .agents/context/tmp/harness-events.jsonl append-only).
   - Report applied proposal IDs, net line delta across modified markdown files (bloat check), exact validation command results, and any deferred candidates.
