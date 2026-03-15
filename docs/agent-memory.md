# Agent Memory

## Persistent Working Agreement
- If the task is not finished, continue.
- Do not convert an unfinished multi-part request into a "phase complete" handoff unless the user explicitly requested phased delivery.
- Prefer momentum over ceremony: implement, verify, generate artifacts, then keep going into the next missing requirement.

## What "Finished" Means In This Repo
- Solver-side changes are integrated into the real code path.
- Requested benchmark/report/visualization artifacts exist and were checked.
- Focused tests or builds covering the changed path have been run.
- Docs and contracts reflect the shipped behavior.

## What Does Not Count As Finished
- Only adding enums or contracts.
- Only adding tests.
- Only adding a writer without wiring it into the facade or benchmark path.
- Only writing a plan for future work.
- Stopping after the first safe slice when obvious follow-on work remains.

## Default Next-Step Order
1. Implement runtime behavior.
2. Wire it into public or benchmark-facing entrypoints.
3. Generate artifacts.
4. Verify with focused tests/builds.
5. Update docs.
6. Continue with the next unmet user requirement.

## Escalation Threshold
- Escalate only for true blockers, destructive choices, or missing external inputs.
- Otherwise, keep moving.
