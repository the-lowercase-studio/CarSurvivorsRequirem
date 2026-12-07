# ADR-006: Self-Improving Agent Harness Architecture

- Status: Accepted
- Date: 2026-12-06
- Decision Makers: Game Development Team & AI Agents

## Context

`Car Survivors` maintains a structured AI agent harness consisting of root governance rules (AGENTS.md, GEMINI.md), modular workflows (.agents/skills/), 26 game-system documents (.agents/context/game-systems/), static architecture linting (.agents/scripts/check-architecture.ps1), and a six-gate verification harness (.agents/scripts/verify-change.ps1 and .githooks/).

As the codebase evolves, a purely static harness degrades in three predictable ways:
1. **Silent Documentation Drift**: Refactors rename or delete C# scripts and assets, leaving dead paths in game-system documents that mislead future agent sessions.
2. **Repeated Agent Friction**: Gate failures, missing static checks, and recurring user corrections are resolved ad hoc in chat without systematically upgrading the harness to prevent recurrence.
3. **Context Bloat and Evaluator Risk**: Appending unstructured prose rules to markdown files bloats agent context windows and lowers compliance, while allowing agents to modify their own verification scripts unchecked risks evaluator tampering (weakening checks to force passes).

## Decision

We adopt a **Human-Gated Self-Improving Agent Harness** governed by five architectural invariants:

1. **Closed-Loop Feedback Capture (Local Append-Only JSONL)**:
   - .agents/scripts/verify-change.ps1 records structured gate outcomes, durations, compiler diagnostic codes, and triggered linter/harness rule IDs to a local gitignored ledger at .agents/context/tmp/harness-events.jsonl (bounded to the most recent 500 entries, fail-safe on I/O errors, opt-out via `-SkipTelemetry`).
   - Implementation summaries include a concise `## Harness Friction` section (.agents/context/implementations/templates/summary-template.md). Before .agents/skills/sync-system-docs-from-implementations/SKILL.md deletes a processed summary, non-empty friction entries are archived to .agents/context/tmp/harness-friction.jsonl so signals survive cleanup without polluting git history.
   - JSONL (one compact JSON object per line) is used for atomic append-only writes, nested array support, native PowerShell 5.1 parsing, and trivial tail-based rotation.

2. **Deterministic Harness Health Gate (.agents/scripts/check-harness.ps1)**:
   - Operational docs and skills are statically validated against seven rules (`HARN001` dead paths, `HARN002` skill frontmatter/triggers, `HARN003` Codex descriptor parity, `HARN004` AGENTS.md registry parity, `HARN005` anti-bloat line budgets, `HARN006` game-system plain-text path formatting, `HARN007` Claude Code skill stub parity).
   - .agents/scripts/verify-change.ps1 Gate 2 invokes .agents/scripts/check-harness.ps1 automatically whenever AGENTS.md, CLAUDE.md, GEMINI.md, eligible operational files under .agents/, or .claude/skills/ stubs are in scope, incurring zero overhead on C#-only changes.

3. **Three-Zone Safety Boundary (Anti-Evaluator-Tampering)**:
   - **Zone A (Protected Evaluators and Policies)**: .agents/scripts/verify-change.ps1 gate criteria, .githooks/pre-commit, .githooks/commit-msg, .github/workflows/ci.yml, and test/security guardrails in AGENTS.md, CLAUDE.md, and GEMINI.md. Agents must never autonomously weaken or bypass Zone A checks.
   - **Zone B (Evolvable Harness Layer)**: .agents/scripts/check-architecture.ps1, .agents/scripts/check-harness.ps1, .agents/skills/, and .agents/context/. Modified through explicit user-approved proposals followed by validation.
   - **Zone C (Local Telemetry Ledgers)**: .agents/context/tmp/harness-events.jsonl and .agents/context/tmp/harness-friction.jsonl (gitignored).

4. **Rule-to-Linter Graduation Ladder**:
   - Recurring harness failures must graduate in strict priority order: (1) Deterministic check in .agents/scripts/check-architecture.ps1 or .agents/scripts/check-harness.ps1, (2) Scoped system doc update under .agents/context/game-systems/, (3) Targeted skill update under .agents/skills/, and (4) Global context prose only as a last resort.

5. **User-Only Evolution Cadence and Mandatory Pruning**:
   - Harness evolution runs exclusively via the user-invoked skill .agents/skills/improve-harness/SKILL.md (`disable-model-invocation: true`, `allow_implicit_invocation: false`).
   - Each retrospective defaults to a soft cap of 3 strategic proposals (grouped mechanical cleanups such as dead-path repairs count as one proposal; user may expand the batch) and pairs prose additions with pruning guided by .agents/skills/agent-docs-review/SKILL.md.

## Consequences

### Positive
- Dead paths, broken skill metadata, and policy mismatches are caught deterministically before commit.
- Agent failures and user corrections accumulate into concrete, auditable signals without cluttering git commits or PR diffs.
- Deterministic checks replace brittle prompt prose over time, keeping context windows compact and high-signal.
- Explicit Three-Zone boundaries prevent agents from gaming or weakening verification gates.

### Negative / Trade-offs
- Local JSONL ledgers in .agents/context/tmp/ are per-machine and do not automatically sync across clones.
- Script-based validation is used for the MVP; adding complex custom regex rules to .agents/scripts/check-architecture.ps1 in the future may warrant introducing a Pester unit-test suite to guard against regex regressions.

## Amendments

- 2026-12-07: Claude Code support added as a third vendor overlay alongside Gemini/Antigravity (GEMINI.md) and Codex (agents/openai.yaml). CLAUDE.md joins the root governance files and Zone A test guardrails; .agents/scripts/sync-claude-skills.ps1 generates .claude/skills/ redirect stubs, and the new HARN007 rule enforces stub parity. The vendor-neutral source of truth (AGENTS.md and .agents/) is unchanged.
