# Project instructions

Read and follow AGENTS.md, README.md and Docs/NETWORKING.md. These are the shared instructions for both developers and their AI tools.

Use tools/unity.ps1 for Unity CLI commands. The Unity official plugin is installed with `unity setup claude`; reload plugins or restart the session after installing it.

## Keep local in sync with main

The local checkout must always match the latest `origin/main`.

- Before starting any work, run `git fetch origin main` and fast-forward local `main` to `origin/main` (`git merge --ff-only origin/main`).
- If local has uncommitted changes or commits that are not on `origin/main`, do not overwrite or discard them. Report them to the user first and decide together.
- After a change lands on `origin/main` (for example a merged PR), fetch and fast-forward local `main` again so the two stay identical.
