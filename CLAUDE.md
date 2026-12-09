# Project instructions

## Highest rule: hitboxes match the models exactly

This rule outranks every other instruction in this repository. When another rule, a performance shortcut or a
deadline conflicts with it, this rule wins.

- Every piece of furniture, every facility (ship cabin, walls, doors, consoles, Blender props such as portholes,
  pillars, risers, pipes and the energy tank), every player character (nose, arms and head included) and every
  monster has colliders that match its visible model 100%.
- No invisible collision: no collider may stick out past the model or fill empty space (between table legs,
  under a chair, around a thin lamp, beside a capsule-shaped body). An invisible volume that only exists for
  look-ray interaction must be a trigger, never solid.
- No visible part without collision: what the player can see as solid must also be solid.
- Static models use their own render meshes as (concave) MeshColliders. Moving rigidbodies use convex hulls
  cut from each connected mesh piece at its waists, so no hull bridges empty space (`ElecMoleHitboxes`, baked to
  `Assets/_Game/Art/Hitboxes`). Skinned characters and monsters use one convex hull per bone, built from the skinned
  mesh and following the animated pose (`SkinnedHitboxes`, baked to `Assets/_Game/Resources/Hitboxes`). Never replace these with a single
  BoxCollider or CapsuleCollider "around" the model.
- The only allowed approximation is the player's CharacterController, which Unity requires to be a capsule. It is
  sized per posture (stand, crouch, flat) in `FirstPersonController`, sits on Ignore Raycast, only collides with the world, and player-to-
  player and monster contact goes through the exact hulls.
- After adding or changing any model, run `CoOp/Audit/Hitboxes` (Assets/_Game/Editor/ElecMoleHitboxAudit.cs) and
  fix anything it flags before delivering. Map generators call `ElecMoleHitboxes.Fit` themselves; after a
  character model changes, run `CoOp/Hitboxes/Bake character hulls`.

Read and follow AGENTS.md, README.md and Docs/NETWORKING.md. These are the shared instructions for both developers and their AI tools.

Use tools/unity.ps1 for Unity CLI commands. The Unity official plugin is installed with `unity setup claude`; reload plugins or restart the session after installing it.

## Keep local in sync with main

The local checkout must always match the latest `origin/main`.

- Before starting any work, run `git fetch origin main` and fast-forward local `main` to `origin/main` (`git merge --ff-only origin/main`).
- If local has uncommitted changes or commits that are not on `origin/main`, do not overwrite or discard them. Report them to the user first and decide together.
- After a change lands on `origin/main` (for example a merged PR), fetch and fast-forward local `main` again so the two stay identical.
