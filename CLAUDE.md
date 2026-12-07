# Claude Code Agent Directives

@AGENTS.md

## Purpose

This file is the Claude Code overlay for this repository, the counterpart of GEMINI.md for Gemini/Antigravity and of the agents/openai.yaml descriptors for Codex. AGENTS.md (imported above) and .agents/ remain the vendor-neutral source of truth. This file only adds rules for Claude Code features that could otherwise bypass repository invariants. Do not move shared rules here; put them in AGENTS.md or .agents/ so every agent receives them.

## Plan Mode & In-Repo Storage

- Plan mode copies land in .agents/context/tmp/claude-plans/ (configured by plansDirectory in .claude/settings.json). These copies are UI scratch, not the plan of record.
- For any non-trivial change, write the authoritative plan to .agents/context/implementations/plans/[feature-name]-plan.md before exiting plan mode or editing code, and the summary to .agents/context/implementations/summaries/[feature-name]-summary.md when done. Use .agents/context/implementations/templates/ for structure.
- Brainstorm summaries go to .agents/context/brainstorming-summaries/[feature-name]-brainstorm-summary.md.

## Auto-Memory

- Claude Code auto-memory is private to one machine and one vendor. Never use it as a substitute for .agents/ documentation.
- When you learn a durable project rule, convention, or decision, propose updating the relevant AGENTS.md or .agents/ file (with user approval) instead of storing it only in memory. Memory is for personal user preferences only.

## Scratch & Multi-Agent Files

- The Claude session scratchpad is acceptable for private, throwaway scratch.
- Anything another agent, subagent, vendor, or later session must read (handoff files, prompt roadmaps, intermediate data) goes under .agents/context/tmp/.

## Skills

- Repository skills live in .agents/skills/. Claude Code sees them through generated redirect stubs in .claude/skills/<skill-name>/SKILL.md.
- Never hand-edit a stub. Edit the source .agents/skills/<skill-name>/SKILL.md, then regenerate:
  `powershell -ExecutionPolicy Bypass -File .agents/scripts/sync-claude-skills.ps1`
- When a new skill is added, also add its Codex descriptor at .agents/skills/<skill-name>/agents/openai.yaml and list it under Agent Skills in AGENTS.md (harness rules HARN003, HARN004, HARN007).
- Skills with disable-model-invocation: true are user-only. Never trigger them yourself; the user invokes them as slash commands.
- When a running skill names companion or chained skills (for example git-commit chaining sync-system-docs-from-implementations, or unity-write-tests chaining its test companions), read their source SKILL.md files directly instead of invoking them through the Skill tool.

## Built-In Commands vs Repository Workflows

- /init must not overwrite or regenerate this file or AGENTS.md.
- Built-in review, simplify, security-review, commit, and PR flows never replace the repository skills (architecture-review, preserve-coding-standards, unity-pre-commit-gate, git-commit, git-pr). Prefer the repository skill whenever both apply.
- Commit only when the user explicitly asks. Every commit must satisfy .githooks/commit-msg: work on a CSR-<number>-<kebab-case> branch (never main), with a subject starting with `CSR-<number> - `. Trailers such as Co-Authored-By are allowed below the subject.

## Subagents

- batch-codebase-review and batch-system-docs-update delegate through the Agent tool. Give each subagent its owning skill file path, its exact scope, and its handoff file path under .agents/context/tmp/.
- Subagents follow the same AGENTS.md rules, including the test guardrail below.

## Shell & Validation

- This is a Windows repository. Run .agents/scripts/*.ps1 through PowerShell exactly as AGENTS.md documents (`powershell -ExecutionPolicy Bypass -File ...`).
- C# changes: targeted `dotnet build <project>.csproj -p:BuildProjectReferences=false` plus `.agents/scripts/check-architecture.ps1 -ChangedOnly -StrictWarnings`.
- Harness changes (AGENTS.md, CLAUDE.md, GEMINI.md, .agents/, .claude/skills/): `.agents/scripts/check-harness.ps1`.

## Test Authoring & Execution Guardrail

This rule overrides Claude Code's default habit of self-verifying by running tests:
- Never create test files or test cases, or add test steps to plans, unless the user explicitly asks for tests.
- Never run Unity tests (`unity test`, `unity command test run`, or `.agents/scripts/verify-change.ps1` without `-SkipTests`) unless the user explicitly asks, or you are executing user-invoked git-commit.
- Existing Test Repair Exception: you may fix an existing test that an authorized change broke at compile time or at the contract level, without adding cases or running tests.

## Formatting

- Agent docs use plain-text repository-relative paths (no markdown links, no backticks on repo paths), kebab-case filenames without date prefixes, and English only. Chat with the user may be in any language.
