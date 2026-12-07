# Car Survivors Agent Operations (.agents)

This folder is the vendor-neutral operational source of truth for agent customization files in this repository.

## Structure

- context/: long-form architecture, technology, coding, and implementation context.
- context/adr/: architecture decision records (ADRs).
- context/brainstorming-summaries/: summaries and briefs from divergent brainstorming sessions.
- context/balance-reports/: final balance reports, charts, input snapshots, and reproduction bundles; provisional data stays in context/tmp/.
- context/game-systems/: game-system documentation.
- context/implementations/plans/: implementation plans.
- context/implementations/summaries/: implementation summaries.
- context/implementations/templates/: standard plan and summary markdown templates.
- context/tmp/: designated workspace folder for temporary files, scratch scripts, prompt roadmaps, multi-agent handoff files, and local gitignored harness telemetry/friction ledgers (harness-events.jsonl, harness-friction.jsonl).
- scripts/: deterministic PowerShell validation scripts (verify-change.ps1, check-architecture.ps1, check-harness.ps1) and the Claude Code skill stub generator (sync-claude-skills.ps1).
- skills/: reusable multi-step workflows with templates and optional nested vendor descriptors.

## Discovery Order

1. Root AGENTS.md (plus the vendor overlay: CLAUDE.md under Claude Code, GEMINI.md under Gemini/Antigravity)
2. .agents/README.md
3. .agents/context/
4. .agents/context/adr/ for architecture decision records
5. .agents/context/game-systems/ for relevant system documentation
6. .agents/context/brainstorming-summaries/ for completed brainstorm summaries
7. .agents/skills/
8. Optional vendor-specific descriptors nested under skills (Codex agents/openai.yaml) and generated Claude Code stubs in .claude/skills/.

## Source of Truth Policy

- Edit agent operational files in .agents first.
- .github content is compatibility-only and should point to .agents.
- .claude/ content is compatibility-only: .claude/skills/ stubs are generated from .agents/skills/ by .agents/scripts/sync-claude-skills.ps1 (never hand-edited), and .claude/settings.json holds only shared Claude Code tool settings.
- Keep long-form architecture and coding guidance in .agents/context/.
- Keep game-system documentation in .agents/context/game-systems/.
- Keep brainstorming session summaries in .agents/context/brainstorming-summaries/.
- Keep implementation plans in .agents/context/implementations/plans/.
- Keep implementation summaries in .agents/context/implementations/summaries/.
- Keep all temporary agent runtime data, scratch files, and multi-agent handoff files in .agents/context/tmp/.
- Use .agents/context/implementations/templates/ for document structure.
- Never write plans or summaries to external directories or IDE-specific artifact paths outside the repository.
- Never write temporary or scratch files to the repository root or Assets/ folders; use .agents/context/tmp/.
- .user-docs/ is reserved for human-facing documentation created only upon explicit user request; agents must not read .user-docs/ as an operational source of truth.
- English Language Invariant: All files within `.agents/` (contexts, ADRs, system docs, skill definitions, templates, plans, summaries, and runtime artifacts) must be authored exclusively in English.

## Maintenance

- When introducing a new specialist domain, add/update the corresponding skill under .agents/skills/ and any optional vendor descriptor nested under that skill.
- Keep skill descriptions explicit with "Use when:" trigger phrases for better discovery.
- Ensure all newly added or modified agent files, templates, and summaries strictly follow the English Language Invariant.
