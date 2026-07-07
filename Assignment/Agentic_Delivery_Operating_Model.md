# Agentic Delivery Operating Model

## Purpose

I use this document to describe how I will run the implementation work with a synthetic AI-assisted team, GitHub Project issues, and human control gates. This is the delivery model for the assessment, not the runtime architecture of the product itself.

I keep the spec-driven implementation doc separate so I can use GitHub Spec Kit in my local VS Code environment to move from approved spec to issue-based execution.

I do not use autonomous agents. I use bounded, human-directed assistants with explicit scope, issue assignments, and review checkpoints.

## Operating Principles

- I keep the human architect in charge of scope, priorities, and final approval.
- I assign one bounded task per issue whenever possible.
- I require a human review gate before code is merged or a decision is accepted.
- I keep the work local-first and deterministic.
- I treat AI as an accelerator, not an autonomous decision maker.
- I keep prompts, outputs, and model versions traceable.
- I avoid letting any agent create unreviewed side effects.

## GitHub Workspace

I track the implementation in these GitHub assets:

- Repository: `https://github.com/sublimeninjallc/TrueCommerce`
- Project board: `https://github.com/users/sublimeninjallc/projects/1`

I use the repository for code, docs, and commit history. I use the project board as the place where the work will live once I start creating issues.

## Issue Lifecycle

I will use a simple issue lifecycle when I start creating work:

- Pending
- In Progress
- Human Review
- Done

I have not created the tasks yet. This document only establishes the workflow I will use when I begin populating the board.

## Synthetic Team

| Role | Main Responsibility | Primary Model | Why This Model Is Enough |
| --- | --- | --- | --- |
| Principal Architect | Scope, tradeoffs, design review, final approval | Human | I am the decision owner and final reviewer. |
| Architecture Assistant | Draft architecture notes, evaluate options, summarize tradeoffs | Claude | Claude is strong for long-context synthesis, design critique, and writing coherent architecture narratives. |
| Implementation Assistant | Code changes, refactors, endpoint wiring, test support | Codex | Codex is well suited for repo navigation, implementation, and code-level iteration. |
| QA / Test Assistant | Test case expansion, edge cases, failure-path thinking | Codex or Claude | The test work is bounded and contract-driven, so either model can help as long as I validate the result. |
| Technical Writer | README, walkthrough notes, glossary, doc polish | Claude | Claude is suitable for long-form documentation and consistent technical prose. |
| DevOps Assistant | Docker, Compose, CI workflow, local run validation | Codex | The DevOps tasks are mostly file-oriented and can be done safely with scoped instructions. |
| Reviewer Assistant | Code review checklist, risk spotting, prompt compliance | Claude | Claude is useful for broad review and spotting gaps in narrative or logic. |

## Model Usage Policy

I use different models for different kinds of work:

- I use **Codex** when I need code generation, repository edits, refactoring, or test implementation.
- I use **Claude** when I need architecture reasoning, long-form documentation, critique, or technical writing.
- I use **Azure AI Foundry** as the runtime AI provider for the assessment implementation, with deterministic fallback as the safety net.

Build-time model selection is task-based. Runtime model selection is handled inside the app through the Foundry provider and the runtime routing rules in the SD.

The models are enough because every task is small, bounded, and reviewed. I do not rely on a model to invent the entire solution. I use the model to complete a controlled slice that has a clear acceptance criterion and a human review gate.

I have already used Codex for architecture shaping, doc edits, and repo-level reasoning. I use that model because it is strong at codebase-oriented work and small implementation steps. I use Claude for long-form narrative, synthesis, and review because it handles extended context and prose well. That combination is enough for the assessment because the work is split into narrow issues with human approval at the end of each slice.

I also keep the tooling agent-agnostic. I choose the best available model or assistant for the task, but I keep the control surface the same: issue scope, acceptance criteria, review, and traceable output.

### Local Tooling Note

I run the Spec Kit workflow through the `specify` command in my local VS Code environment. If the terminal cannot render the banner cleanly, I treat that as a console rendering issue, not a workflow blocker.

## Estimation And Delivery Method

I do not treat this as a traditional Scrum project with a fixed human-only team. The execution model has shifted because agentic development changes throughput, task size, and how much parallelization I can safely use.

I still keep the useful parts of Agile:

- small increments;
- visible backlog;
- explicit review gates;
- frequent integration;
- a clear definition of done.

I adapt those practices into a greenfield agentic delivery loop that I control directly. I estimate work in small slices, not large epics, because the synthetic team can complete narrow tasks faster than a conventional team can coordinate them. For planning, I use bounded issue slices, simple complexity judgment, and review checkpoints rather than pretending the work fits an older cadence unchanged.

I am defining this as my own delivery methodology for this repository because the assessment is not a long-running enterprise program. It is a controlled, local, human-led build with a synthetic team supporting implementation, review, and documentation.

## Documentation And Commit Discipline

I keep the repository documentation-first.

- I write the README as the first front door for the repo.
- I keep the PRD, SD, ADR, and delivery model separate so each document has one job.
- I document every commit with a clear message and a narrow purpose.
- I keep commits small enough that I can explain them in one sentence.
- I update the relevant docs whenever a design decision changes.
- I avoid mixing feature work, refactoring, and documentation cleanup in the same commit unless the change is trivial.

For code style, I keep the implementation strict and readable:

- typed interfaces for shared contracts;
- small methods with one responsibility;
- explicit validation and error handling;
- short comments only when the code is not self-explanatory;
- no hidden side effects;
- logging that helps me trace a failure without reading the entire stack;
- test coverage around the core branch and failure path.

## Guardrails

### Global Guardrails

- No autonomous execution outside an assigned issue.
- No uncontrolled file writes.
- No secret handling outside approved local configuration.
- No cloud deployment unless I explicitly choose it.
- No unreviewed security-sensitive changes.
- No role-based application auth in the assessment build.
- No broker dependency in the assessment build.

### Agent Guardrails

Each assistant must:

- stay within the assigned issue;
- preserve existing architecture decisions;
- produce small, reviewable changes;
- explain assumptions when it makes one;
- stop and request human review when it hits a boundary;
- avoid inventing dependencies that are not already approved.

### Foundry Guardrails

If I enable an Azure AI Foundry-backed agent later, it still remains bounded:

- it only receives the current issue context;
- it cannot promote itself to wider repository access;
- it cannot merge or deploy;
- it cannot bypass redaction or secret-handling rules;
- it cannot change scope without human approval;
- it follows the same issue status flow as the other assistants.

## Workflow

### 1. Plan

I break the work into small issues in GitHub Project. Each issue gets:

- a short title;
- a clear scope statement;
- acceptance criteria;
- validation steps;
- a target owner;
- a review gate.

### 2. Design

I use the architecture doc, PRD, and ADR file to define what the issue is allowed to change.

### 3. Implement

I use the implementation assistant for code, the writer assistant for docs, and the DevOps assistant for container or CI tasks.

### 4. Verify

I run the relevant tests and local checks before review.

### 5. Review

I inspect the diff, approve or reject it, and move the issue to Done only when it meets the acceptance criteria.

### 6. CI Gate

I treat GitHub Actions as the automated QA gate for the repository.

- pull requests run restore, build, and test;
- failing checks block merge;
- deployment is a separate, explicit step and is not implied by a green build;
  - any deploy job stays optional until the local build is stable and the target environment is ready.

## Swarm Launch Instructions

When I am ready to start implementation, I follow this sequence:

1. I confirm the prompt analysis and the spec-driven implementation doc are complete.
2. I create the initial GitHub issues from the approved spec.
3. I assign one issue to one assistant whenever possible.
4. I use Spec Kit in my local VS Code environment to keep the task definitions aligned with the docs.
5. I start with infrastructure and shared contracts before feature slices.
6. I keep the first code changes small enough to review in one pass.
7. I require a human review gate before any merge.

### First Issue Order

I expect the first implementation wave to follow this order:

- Azure AI Foundry project, hosted agent/model deployment, and app connection settings;
- repository scaffolding and solution setup;
- shared domain contracts and configuration;
- persistence and seed data;
- triage endpoint and fallback behavior;
- agentic resolution endpoint and tool stubs;
- UI dashboard and alert surfaces;
- broadcaster control and timed synthetic replay;
- GitHub Actions quality and security checks;
- documentation and run instructions.

## Swarm Execution Model

I do not run an autonomous swarm. I run a controlled fan-out/fan-in model where each assistant gets one bounded issue slice under my direction.

### Execution Pattern

1. I break the backlog into small issues with acceptance criteria.
2. I assign one specialist to each issue based on the work type.
3. Each assistant works only inside its issue scope.
4. I review the output, tighten the decision, or send it back for revision.
5. I merge only after the result is validated against the prompt and the docs.

### Swarm Roles In Practice

| Role | Executes What | Output I Expect |
| --- | --- | --- |
| Architecture Assistant | Design wording, diagram narrative, tradeoff framing | Clear architecture text and decision options |
| Implementation Assistant | Endpoint code, service wiring, refactors | Small code diff with tests |
| QA / Test Assistant | Positive, negative, and fallback cases | Test cases and risk notes |
| Technical Writer | README, doc polish, glossary, walkthrough text | Tight technical prose |
| DevOps Assistant | Docker, Compose, GitHub Actions | Build/test workflow and container files |
| Reviewer Assistant | Diff review, prompt compliance, scope checks | Findings and risk callouts |

### Swarm Guardrails

- No assistant can create new scope on its own.
- No assistant can merge code.
- No assistant can change the architecture without approval.
- No assistant can add cloud dependencies to the assessment build unless I explicitly approve the change.
- No assistant can treat another assistant’s output as final without my review.

### Swarm Diagram

```mermaid
flowchart LR
    architect[Principal Architect<br/>Scope / Priority / Final Approval]
    plan[Issue backlog<br/>Small bounded slices]
    arch[Architecture Assistant<br/>Design text]
    impl[Implementation Assistant<br/>Code / tests]
    qa[QA Assistant<br/>Test cases / edge cases]
    writer[Technical Writer<br/>README / docs]
    devops[DevOps Assistant<br/>Docker / CI]
    review[Reviewer Assistant<br/>Risk / compliance]
    gate[Human Review Gate]
    board[GitHub Project]

    architect --> plan
    plan --> arch
    plan --> impl
    plan --> qa
    plan --> writer
    plan --> devops
    plan --> review
    arch --> gate
    impl --> gate
    qa --> gate
    writer --> gate
    devops --> gate
    review --> gate
    gate --> architect
    architect --> board
```

This model gives me parallelism without losing control. It is a swarm in the operational sense, not an autonomous one.

## Delivery Notes

- I keep the scope local and deterministic until the assessment deliverable is complete.
- I treat the repo, project board, and issue history as the authoritative record of work.
- I do not create issues until I am ready to execute them.
- I use the synthetic team to simulate specialization, but I keep final decision-making with me.
- I keep security-sensitive work bounded and reviewable.
- I keep CI visible by showing the GitHub Actions workflow and its gate conditions in the repo.

## Model and Tool Summary

| Tool or Model | Used For | Not Used For |
| --- | --- | --- |
| Codex | Code edits, test generation, repo navigation, implementation slices | Final approval |
| Claude | Architecture critique, documentation, review, prompt refinement | Unreviewed production changes |
| GitHub Project | Tracking issues, statuses, and delivery flow | Autonomous execution |
| GitHub Issues | Small work items with acceptance criteria | Free-form planning without review |
| Foundry | Required runtime dependency for the assessment build | Optional future production provider path |

## Deliverables For The Team

I want the synthetic team to produce:

- a small local-first implementation;
- a clear README;
- a clean architecture doc set;
- a separate ADR file;
- a minimal CI workflow if time allows;
- unit and integration tests;
- a simple login page with one local user;
- documented review checkpoints.

## Human Review Policy

I do not merge based on AI output alone.

I review:

- correctness;
- security impact;
- test coverage;
- documentation quality;
- alignment with the assessment prompt;
- whether the change introduces unnecessary scope.

If a change is not clearly understood, I keep it in Human Review until it is.

