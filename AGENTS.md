# CoOpHorror / CoOp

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

Read README.md, Docs/NETWORKING.md and Docs/LOCALIZATION.md before changing the game.

- Editor is Unity 6000.3.29f1 LTS. Keep URP and the committed package lock.
- Target: Windows desktop, recommended 2 players, maximum 6, player-hosted cooperative horror.
- Development connectivity is Unity Multiplayer Services + Relay. Steam lobby/transport is a later provider. Do not replace NGO or mix in another gameplay networking stack without explaining the migration.
- Base game language is Korean (ko-KR); English, Simplified Chinese and Japanese come later. Never hard-code player-facing strings: add a key to `GameText` and follow Docs/LOCALIZATION.md.
- Use Unity CLI and the installed Unity skills. Prefer the running Editor to editing scene/prefab YAML. Run tools/unity.ps1 from PowerShell to pin commands to this checkout.
- One checkout, branch and Editor per developer/agent. Do not drive another checkout's Editor. Explicitly pass --project-path when bypassing the wrapper.
- Keep networking, session discovery, voice transport and voice audibility separate. Never send microphone PCM using gameplay RPCs.
- Every authoritative gameplay value has one writer. Clients request actions; the host validates them. Local player movement in the development sandbox is a prototype, not anti-cheat.
- Preserve .meta files with their assets. Commit Assets, Packages and ProjectSettings; exclude Library, Temp, Logs, UserSettings, Builds and credentials.
- Do not edit Packages/manifest.json manually. Add packages with the live Pipeline package commands.
- Save the console cursor before work and check new errors after recompilation. Do not clear the console.
- Verify networking in separate processes. A host alone or two identities inside one process is not a multiplayer test.
- Do not claim Steam connectivity, microphone audio or host migration work before they are implemented and tested.
- Follow Docs/VERSIONING.md for every delivered game/tooling update: increment VERSION, add CHANGELOG.md and a dated Docs/Devlog entry, and apply/verify PlayerSettings.bundleVersion before building. Record what was tested and what was not.
- Before official release, versions must be 0.minor.patch. Never use 1.0.0 or a higher major version unless the user explicitly requests the official release. Use tools/update-version.ps1, which only supports patch/minor updates within major zero.
- The initial bootstrap is version 0.1.0. Do not bump versions per individual file save or compile; one delivered update gets one version and one complete log.
- Use a feature branch and review the diff. Never force-push, silently publish, or change Unity versions.
