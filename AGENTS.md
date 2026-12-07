# Project Agent Guide

## Purpose

This is the vendor-neutral entry point for AI agents working in this repository. Use it to map the project, find the authoritative operational files, choose the right workflow, and validate changes without depending on a specific agent vendor.

## Project Map

- Project: `Car Survivors`, a Unity 3D survivor prototype where the player is a car.
- Runtime code: `Assets/Scripts/`.
- Scenes: `Assets/Scenes/Boot.unity`, `Assets/Scenes/MainMenu.unity`, `Assets/Scenes/RuinedBloodCity.unity`.
- Scene and project DI setup: `Assets/Scripts/ReflexDI/`.
- Designer-authored data: `Assets/ScriptableObjects/`, `Assets/Prefabs/`, `Assets/Resources/`.
- Visual/audio content: `Assets/Animations/`, `Assets/Audio/`, `Assets/Materials/`, `Assets/Textures/`, `Assets/VFX/`, `Assets/Shaders/`.
- Unity package versions: `Packages/manifest.json`.
- Agent operational files: `.agents/`.
- Vendor overlays (thin, point back to this guide and `.agents/`): `CLAUDE.md` and generated `.claude/skills/` stubs for Claude Code, `GEMINI.md` for Gemini/Antigravity, nested `agents/openai.yaml` skill descriptors for Codex.
- User and human-facing documentation: `.user-docs/`.

Generated and local Unity folders such as `Library/`, `Temp/`, `Logs/`, `UserSettings/`, and `ProfilerCaptures/` are not source-of-truth project files.
User documentation under `.user-docs/` is written only upon explicit user request and is intended for human readers; agents must not read `.user-docs/` as an operational source of truth.

## Agent Source Order

Read agent guidance in this order:

1. `AGENTS.md` for the project entry point and workflow.
2. `.agents/README.md` for operational file layout.
3. `.agents/context/project-coding-standards.md` for code style and architectural constraints.
4. Relevant `.agents/context/adr/*.md` files for architectural decision records.
5. `.agents/context/technology-documentation.md` for official documentation links.
6. `.agents/context/ai-game-dev-best-practices.md` for gameplay and review guardrails.
7. Relevant `.agents/context/game-systems/*-system.md` files when the task touches a documented game system.
8. Relevant `.agents/skills/*/SKILL.md` files when the task matches a skill trigger.

Use `.agents/context/` as the current documentation location for agent-facing project guidance.
Use `.agents/context/adr/` for architecture decision records (ADRs).
Use `.agents/context/game-systems/` for game-system documentation.
Store brainstorming summaries under `.agents/context/brainstorming-summaries/`.
Store implementation plans under `.agents/context/implementations/plans/` and implementation summaries under `.agents/context/implementations/summaries/`.
Store all temporary multi-agent exchange files, prompt roadmaps, and scratch data exclusively under `.agents/context/tmp/`.
Do not read `.user-docs/` as an operational source of truth for agent reasoning; operational truth derives strictly from the codebase and `.agents/`.

## Technology Baseline

- Unity project with C# scripts under `Assets/Scripts/`.
- Reflex is used for dependency injection. Prefer explicit interfaces and bindings over singleton access or broad scene searches.
- DOTween is used for animation/tween flows. Reuse existing DOTween UI/effect helpers under `Assets/Scripts/Effects/` (such as `Assets/Scripts/Effects/UIElementEffects.cs` and `Assets/Scripts/Effects/ScaleToAnimationOnEnable.cs`) and ensure `.DOKill()` cleanup on disable/destroy.
- Universal Render Pipeline, Input System, Cinemachine, Visual Effect Graph, ProBuilder, Unity Test Framework, and NuGetForUnity are listed in `Packages/manifest.json`.

When behavior depends on Unity, Reflex, DOTween, or package-specific APIs, consult official documentation through `.agents/context/technology-documentation.md` before relying on memory.

## Core Architecture Rules

- Keep runtime dependencies explicit through Reflex where DI is already established.
- Register scene/runtime services in the appropriate installer under `Assets/Scripts/ReflexDI/`.
- Reuse existing interfaces before adding new abstractions.
- Colocate a narrow interface above its primary implementation when it is primarily owned by that implementation.
- Do not reintroduce singleton patterns, static mutable service state, or `FindAnyObjectByType`-style lookup as a shortcut.
- Preserve inspector-driven workflows and serialized data compatibility.
- Agents are authorized to edit `.prefab`, `.unity`, `.asset`, or `.meta` files directly (including removing confirmed-unused serialized fields) only when the change is safe to review as text and after presenting the full edit scope to the user for approval (see `.agents/context/adr/ADR-004-designer-authored-data-and-prefabs.md`).

## Test Authoring & Execution Authority (User-Requested Only)

- **No Unsolicited Test Creation**: Do NOT create new test files, add new test cases to existing fixtures, or add test-authoring steps to specs/plans unless the user explicitly asks to write or add tests.
- **No Unsolicited Test Execution**: Do NOT run Unity automated tests (`unity test`, `unity command test run`, or `.agents/scripts/verify-change.ps1` without `-SkipTests`) after code edits unless the user explicitly asks to run tests OR you are executing user-invoked `git-commit` (or `.githooks/pre-commit`), where Gate 3 conditional tests remain required.
- **Existing Test Repair Exception**: When an authorized production change breaks compilation or existing contract expectations of an existing test (checked via `dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false` or `dotnet build CarSurvivors.PlayMode.Tests.csproj -p:BuildProjectReferences=false`), you may update the affected existing test to preserve compilation and contract alignment—without adding new test cases or running tests unless requested.

## Coding Standards

Follow `.agents/context/project-coding-standards.md` for detailed rules. The highest-impact rules are:

- Private and serialized fields use `_camelCase`.
- Constants use `UPPER_SNAKE_CASE` and belong in a `Constants` folder under the owning system when new constants are introduced.
- Field order in runtime classes is `[Inject]` fields, then `[SerializeField]` fields, then other private fields.
- Public members, properties, methods, types, and events use PascalCase.
- Events use `OnX` naming.
- Prefer `[SerializeField] private` fields over public mutable inspector fields.
- Treat warnings as errors during development.
- Keep legacy cleanup incremental and scoped to touched code.
- English Language Invariant: All repository files, code identifiers, comments, XML doc comments, inspector tooltips/headers, and agent operational files must be authored strictly in English. Multilingual communication is permitted exclusively in user-facing chat interactions.

## Gameplay Guardrails

- Keep player, enemy, grid, wave, skill, projectile, health, damage number, settings, score, and UI behavior deterministic unless the user requests a design change.
- Preserve event ordering when changing scene startup, death flow, spawning, leveling, UI presenters, or any turn-like/game-state sequence.
- Preserve designer configuration through ScriptableObjects, prefabs, serialized fields, and scene references.
- Keep balance values as explicit, reviewable data rather than hidden behavior changes.
- Ask the user before changing player-facing mechanics, balance, scene setup, serialized data shape, or Unity Editor workflows.

## Common System Areas

- DI and boot flow: `Assets/Scripts/ReflexDI/`.
- Player: `Assets/Scripts/Player/`, including player-owned car code under `Assets/Scripts/Player/Car/`.
- Enemies and waves: `Assets/Scripts/Enemies/`, `Assets/Scripts/Waves/`.
- Grid and flow field: `Assets/Scripts/Navigation/GridSystem/`, `Assets/Scripts/Navigation/FlowFieldSystem/`.
- Skills and power-ups: `Assets/Scripts/Skills/`, `Assets/Scripts/PowerUps/` (boss projectiles live under their owning folders in `Assets/Scripts/Enemies/Bosses/`).
- Health, status, damage feedback: `Assets/Scripts/HealthSystem/`, `Assets/Scripts/StatusEffects/`, `Assets/Scripts/DamageNumbers/`.
- UI and settings: `Assets/Scripts/UI/`, `Assets/Scripts/Settings/`, `Assets/Scripts/ScoreBoard/`.
- Audio: `Assets/Scripts/Audio/`.
- Pooling, lifecycle, spawners: `Assets/Scripts/Pooling/`, `Assets/Scripts/ObjectLifecycle/`, `Assets/Scripts/Spawners/`.
- Editor tooling: `Assets/Scripts/Editor/`.

Verify exact behavior in code before making behavioral claims; this guide is a map, not a replacement for source inspection.

## Agent Skills

Use `.agents/skills/` as reusable workflows:

- `agent-docs-review`: update agent-facing documentation so it is concise, current, and implementation-grounded.
- `architecture-review`: review DI correctness, ownership boundaries, turn-flow safety, and architecture drift.
- `batch-codebase-review`: partition and orchestrate project-wide architecture review and coding standards preservation via subagents or generated prompt roadmaps.
- `batch-system-docs-update`: refresh existing system documentation through size-aware batches of one to three systems, delegated workers, and cross-batch verification.
- `check-optimalization`: inspect performance risks and propose optimizations before implementing them.
- `code-testing`: user-requested-only companion skill (chained by `unity-write-tests`) for requirement-coverage matrices and mutation-relevant unit test design.
- `create-dev-console-command`: prepare dev console system context and draft a specification for a new in-game CLI command via gameplay-spec-writing.
- `create-user-doc`: create or update human-facing, user-oriented project documentation in `.user-docs/` upon explicit user request.
- `di-integration`: add or review Reflex bindings, injected services, and dependency boundaries.
- `document-system`: create or update technical documentation for a specific gameplay system.
- `game-brainstorm`: explore gameplay ideas, mechanics, weapon concepts, and architecture trade-offs before creating code or specs.
- `game-balance-analysis`: analyze progression, enemies, swarms, bosses, and player power with reproducible Python forecasts, charts, and balance comparisons.
- `gameplay-spec-writing`: write or review staff-engineer level technical specifications and implementation plans with hard Open Questions gates.
- `git-commit`: user-only validated commit workflow enforcing technical, architectural, logical, system-docs sync, and `CSR-<number>` branch/commit checks before staging or committing.
- `git-pr`: user-only GitHub CLI pull request cycle (open PR from committed CSR branch, wait for CI checks, approve and squash-merge without deleting branch, pull `main`, and create next `CSR-<max+1>` branch with unstaged carryover).
- `improve-harness`: user-only retrospective skill that analyzes local harness telemetry, friction records, and harness health checks to propose and apply bounded, pruning-paired upgrades to `.agents/` scripts, skills, and docs.
- `pre-commit-evidence`: user-only pre-commit visual verification workflow that evaluates visual provability first and captures Unity Game View or Scene View proof images in `.user-docs/evidences/` without creating a commit.
- `preserve-coding-standards`: audit and safely fix coding-standard drift in a pointed scope.
- `reduce-code-volume`: audit and safely reduce code volume/lines of code while keeping code readable and safe.
- `sync-system-docs-from-implementations`: user-only (or Phase 8 of user-invoked `git-commit`) workflow to update or create game-system documentation from completed implementation plans and summaries, deleting only processed completed files while preserving templates and unimplemented plans.
- `system-architecture-diagram`: create or refresh a human-facing, source-verified Mermaid architecture diagram with per-part responsibilities for a pointed system or scope in `.user-docs/architecture/` upon explicit user request.
- `test-anti-patterns`: user-requested-only companion skill (chained by `unity-write-tests`, or invoked directly on explicit test audit requests) for auditing test suites against false confidence, tautologies, flakiness, and isolation flaws.
- `unity-cli`: interact with Unity CLI (invoked as `unity`, not `unity-cli`) to control running editors, manage projects, licenses, releases, or execute batch runs.
- `unity-pre-commit-gate`: run a comprehensive pre-commit verification gate (compilation, zero warnings, DI bindings, serialization safety, standards audit).
- `unity-refactor-suggestions`: produce behavior-preserving Unity/C# refactor recommendations.
- `unity-root-cause`: systematically investigate and diagnose Unity runtime bugs, DI issues, and lifecycle defects in read-only mode.
- `unity-testability`: user-requested-only companion skill (chained by `unity-write-tests`) for separating pure C# rules from `MonoBehaviour` state and identifying test seams.
- `unity-testing`: user-requested-only companion skill (chained by `unity-write-tests`) for Unity Test Framework EditMode/PlayMode patterns, coroutines, and NUnit assertions.
- `unity-write-tests`: user-requested-only primary Car Survivors test-authoring meta-skill orchestrating `unity-testability`, `code-testing`, `writing-unit-tests`, `unity-testing`, `test-anti-patterns`, and `verification-before-completion` under project NUnit, Reflex DI, and coding standards.
- `verification-before-completion`: companion verification gate requiring fresh command execution evidence for authorized checks (compilation/linter by default; test runs only when user-requested or during `git-commit`) before claiming success.
- `writing-unit-tests`: user-requested-only companion skill (chained by `unity-write-tests`) enforcing contract-first, deterministic, independent-oracle, single-behavior unit tests.

When a request matches a skill trigger, read the relevant `SKILL.md` before editing.

## Agent Descriptors

All repository-local skills have an optional Codex descriptor at .agents/skills/<skill-name>/agents/openai.yaml. Each descriptor supplies display_name, short_description, and a default_prompt naming its skill. Invocation policy retains the default except for user-only skills (`git-commit`, `git-pr`, `improve-harness`, `pre-commit-evidence`, `sync-system-docs-from-implementations`, `unity-write-tests`, `code-testing`, `writing-unit-tests`, `unity-testing`, `unity-testability`, and `test-anti-patterns`, which set `allow_implicit_invocation: false`); descriptors do not grant action authority.

Treat these YAML files as optional UI/default-prompt metadata for compatible tools. The portable workflow source remains each skill's SKILL.md.

Claude Code discovers skills only under .claude/skills/, so every skill also has a generated redirect stub at .claude/skills/<skill-name>/SKILL.md. Stubs copy name, description, and disable-model-invocation from the source SKILL.md and point back to it; user-only skills set `disable-model-invocation: true` in their source frontmatter. Never hand-edit stubs: edit the source and regenerate with `powershell -ExecutionPolicy Bypass -File .agents/scripts/sync-claude-skills.ps1`. Harness rule HARN007 fails on stub drift. Like the YAML descriptors, stubs grant no action authority.

## Implementation Lifecycle & In-Repo Storage Invariant

For every non-trivial task, feature, or refactor, follow this two-phase repository documentation lifecycle:

1. **Planning Phase (Before Code Changes)**:
   - Create the implementation plan directly in the repository at `.agents/context/implementations/plans/[feature-name]-plan.md` (or `[feature-name]-spec.md`).
   - Use `.agents/context/implementations/templates/plan-template.md` as reference.
   - Stop and confirm requirements / open questions with the user before editing code.
2. **Execution Phase**:
   - Implement the approved changes in code adhering to `.agents/context/project-coding-standards.md`.
3. **Summary Phase (Upon Completion)**:
   - Create the implementation summary directly in the repository at `.agents/context/implementations/summaries/[feature-name]-summary.md` (or `[feature-name].md`).
   - Use `.agents/context/implementations/templates/summary-template.md` as reference.
   - Document changes made, automated/manual validation performed, and any editor follow-ups.

**Strict Negative Constraints**:
- **NEVER** save implementation plans or summaries exclusively to external IDE directories (e.g. `brain/`, `AppData`, `/tmp`, or user profile folders).
- If an IDE environment (such as Antigravity) generates an artifact for UI preview, the authoritative in-repo markdown file under `.agents/context/implementations/` must ALWAYS be created/updated first.

## Multi-Agent & Temporary Files Invariant

- **Designated Workspace Location**: All temporary files, scratch scripts, inter-agent handoff state documents (such as `batch_review_handoff.md`), agent prompt roadmaps (`agent_prompts_roadmap.md`), and raw intermediate data produced during multi-agent orchestration or task execution MUST be stored strictly under `.agents/context/tmp/` (or the IDE session scratch directory).
- **Strict Negative Constraint**: Agents are **STRICTLY FORBIDDEN** from creating temporary files, scratch scripts, handoff files, intermediate notes, `.tmp`, `.txt`, `.json`, or temporary `.md` files in the repository root (`/`), `Assets/`, `Packages/`, `ProjectSettings/`, or any other workspace directory outside `.agents/context/tmp/`.
- **Git Hygiene**: `.agents/context/tmp/` is ignored in `.gitignore` (preserving `.gitkeep`), keeping git status clean during parallel and sequential multi-agent operations.

## Work Workflow

1. Identify the requested scope and the smallest relevant files.
2. Read this guide, your vendor overlay (`CLAUDE.md` under Claude Code, `GEMINI.md` under Gemini/Antigravity), `.agents/README.md`, the relevant `.agents/context/*` file, and any triggered skill.
   For game systems, read the relevant `.agents/context/game-systems/*-system.md` file.
3. Create or update the implementation plan under `.agents/context/implementations/plans/` when planning non-trivial changes.
4. Inspect source files before changing behavior or documenting concrete implementation details.
5. Keep edits scoped; do not mix broad cleanup with gameplay, DI, or UI changes.
6. Prefer existing project patterns over new abstractions.
7. Protect user work in a dirty worktree. Do not revert changes you did not make.
8. Validate C# changes with targeted compilation (`dotnet build ... -p:BuildProjectReferences=false`) and architecture linting (`.agents/scripts/check-architecture.ps1`). Do NOT run automated tests unless explicitly requested by the user or executing `git-commit`.
9. Create the implementation summary under `.agents/context/implementations/summaries/`.
10. Summarize files changed, validation performed, and any remaining Unity Editor/manual checks.

## Validation

For standard C# changes (outside `git-commit` and explicit user test requests), compile the affected `.asmdef`-generated projects (`CarSurvivors.Runtime.csproj`, `CarSurvivors.Editor.csproj`, `CarSurvivors.Editor.Tests.csproj`, `CarSurvivors.PlayMode.Tests.csproj`) and run the architecture linter—do **not** execute Unity Test Runner automatically:

```powershell
dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false
powershell -ExecutionPolicy Bypass -File .agents/scripts/check-architecture.ps1 -ChangedOnly -StrictWarnings
```

When running `.agents/scripts/verify-change.ps1` outside `git-commit` without a user request to run tests, always pass `-SkipTests`:

```powershell
powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1 -SkipTests
```

Full pre-commit harness validation without `-SkipTests` (compilation, diff-aware architecture checks, conditional tests, `.meta`/`.gitignore` hygiene, live Unity Editor checks, and `CSR-<number>` branch/prefix validation) is reserved for `git-commit`, `.githooks/pre-commit`, or explicit user test requests:

```powershell
powershell -ExecutionPolicy Bypass -File .agents/scripts/verify-change.ps1
```

To enable the tracked git safety hooks locally on a fresh clone:

```powershell
git config core.hooksPath .githooks
```

For documentation or agent-harness changes (AGENTS.md, CLAUDE.md, GEMINI.md, files under .agents/, or .claude/skills/), run the harness health validator:

```powershell
powershell -ExecutionPolicy Bypass -File .agents/scripts/check-harness.ps1
```

A Unity Editor play-mode check is still required for scene wiring, prefab references, visual timing, audio, VFX, balance, and feel.

## Documentation Maintenance

- Keep agent operational guidance under `.agents/`.
- Keep this root `AGENTS.md` as a short entry point, not a full replacement for `.agents/context/*`.
- Keep game-system documentation in `.agents/context/game-systems/`.
- Keep brainstorming session summaries in `.agents/context/brainstorming-summaries/`.
- Keep implementation plans in `.agents/context/implementations/plans/` and summaries in `.agents/context/implementations/summaries/`.
- Keep all temporary agent runtime data, scratch files, and multi-agent handoff files in `.agents/context/tmp/`.
- Use `.agents/context/implementations/templates/` for plan and summary structure.
- Keep human-facing project documentation in `.user-docs/`, creating or editing files there only upon explicit user request.
- Do not prefix filenames for implementation plans, summaries, or brainstorm briefs with dates; specify the date inside the file content instead.
- Write file and directory paths in agent documentation relative to the project root as plain text, without markdown links or backticks (e.g. `- Assets/Scripts/...`).
- When adding a new specialist domain, add or update the matching skill or agent file under `.agents/`.
- When adding, renaming, or changing the frontmatter of a skill, keep every vendor surface in step: the Codex descriptor (`agents/openai.yaml`), the Agent Skills list above, and the Claude Code stubs (rerun `.agents/scripts/sync-claude-skills.ps1`).
- Keep vendor overlays (`CLAUDE.md`, `GEMINI.md`) limited to vendor-specific behavior; shared rules belong in this guide or `.agents/`.
- Keep skill descriptions explicit with `Use when:` trigger language.
- Update cross-references when docs move or filenames change.
- Maintain all agent operational files, plans, summaries, and skill templates in English.
