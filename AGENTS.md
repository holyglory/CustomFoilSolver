# AGENTS.md

## Core Execution Rule
- Treat any user task as unfinished until every requested deliverable is implemented, generated, verified, and documented enough for handoff.
- Do not stop at an intermediate checkpoint, phase summary, or "first slice" unless the user explicitly asks for a checkpoint or a real blocker prevents safe progress.
- If work remains, the default action is to continue with the next highest-value unblocked step immediately.

## No-Pause Policy
- Never pause simply to ask whether to continue when the task is still active and the next step is clear.
- Never present partial progress as if the job were complete.
- Never stop after adding only contracts, only scaffolding, only tests, or only documentation when the user asked for an end-to-end outcome.
- If a task is too large for one implementation burst, continue through consecutive slices in the same session: implementation, integration, verification, artifact generation, and documentation.

## Allowed Checkpoints
- A checkpoint is allowed only when one of these is true:
  - The user explicitly asked for a checkpoint, review, or pause.
  - There is a destructive, irreversible, or high-risk choice with materially different outcomes.
  - Required external data, credentials, hardware, or benchmark inputs are missing.
  - Running the next step would be misleading because a verified blocker has been found.

## Finish Criteria
- A task is not finished until all applicable items below are true:
  - Code changes for the requested behavior are implemented.
  - The implementation is wired into the real runtime path, not left as dead scaffolding.
  - Focused verification has been run.
  - Requested artifacts and outputs have been generated when feasible.
  - Documentation and contracts are updated where the user asked for maintainable changes.
  - Any remaining gap is caused by a real blocker, not by convenience.

## Large Program Rule
- For large rewrites, keep advancing the program without waiting for confirmation between obvious phases.
- Choose the next slice that most reduces project risk while moving toward the requested end state.
- When reporting status, do it while still working, not as a stopping point.

## Project-Specific Reminder
- This repository is a CFD solver program with validation and artifact requirements.
- Users expect uninterrupted execution until the requested solver, meshing, benchmark, reporting, and visualization work is actually complete.
