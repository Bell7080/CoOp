# Characters

Generated with the Tripo API (paid credits, so commercial use is allowed under Tripo's terms, section 5.2.2;
do not remove Tripo's embedded AI-generation markers) and rigged/animated in Blender with
`tools/blender/rig_animate.py` and the `cfg_*.py` files next to it.

| Model | Source | Clips |
| --- | --- | --- |
| `MoleAlien` | text prompt, H3.1 smart low-poly | Idle, Walk, Run, Crouch |
| `TvWalker` | concept image (CRT TV on human legs), H3.1 smart low-poly | Idle, Walk, Chase, Attack |
| `FanCrawler` | concept image (desk fan on long arms), H3.1 smart low-poly | Idle, Crawl, Chase, Attack |
| `ClockSpider` | concept image (alarm clock on spider legs), v3.1 smart low-poly, 4000 faces | Idle, Walk, Chase, Attack |

Re-export: `blender --background --python tools/blender/rig_animate.py -- tools/blender/cfg_mole.py <model.glb> <out.fbx>`.
The level builder (`Assets/_Game/Editor/ElecMoleCharacters.cs`) sets the importer up, builds the Animator
Controllers and spawns the models; `RigAnimator` picks clips from movement and can add floppy nose/arm motion (the player mole uses none: it stays as
modelled).
The mole's texture is pale so the player colour tints it.

`MoleEyeballs.fbx` holds the mole's round eyes and their skin sockets: `blender --background --python
tools/blender/make_eyeballs.py -- MoleAlien.fbx MoleEyeballs.fbx MoleEyeWhite.png [preview_dir]` (re-run it whenever
MoleAlien.fbx changes). Each socket (`MoleSocketL`, `MoleSocketR`) fills the body's own eye hole, edge vertex for
edge vertex, and slopes in like an eyelid onto the ball, closing behind it; it is drawn in the player's skin colour from both sides. Each eyeball
(`MoleEyeL`, `MoleEyeR`) is a white sphere with a black pupil (`MoleEyeWhite.png`), its origin at its centre,
sized to fill the hole (the smallest ball holding the whole rim), so the face meets the ball all round. The prefab builder (`ElecMoleEyeballs.cs`) skins the sockets to the face around
them and `MoleEyeballs.cs` carries each ball with its socket's rim bones, rolls it where the player looks and can
grow it (`Size`, never under 1, or the face would come apart from it). The builder also takes the body off the arm bones outside the arms themselves (`KeepArmsOffTheBody`): the
model's automatic weights hung the whole side of the body on the arms, so arm poses cinched the head at the eyes.

The eyes are white with a round black pupil; with the torch on the whites glow like bulbs. Each eye has
an upper and a lower lid (`MoleLidUp`, `MoleLidDown`, built by `ElecMoleEyeballs.cs`): skin half shells just over
the ball, folded back into the head while open and swinging shut over it for a blink every few seconds
(`MoleEyeballs.cs`; each player's own timing, not networked). The cheek blush is not a card any more:
`ElecMoleBlush.cs` lays it on the face's own triangles under the FBX's blush cards, with the face's bone weights, so
it bends with the skin and is lit like it.

Arms: `MoleRig.cs` lets them down along the body while idle or walking (swinging with the steps) and raises them bit by
bit, waving, when the mole runs or drinks power in. The body's arm weights are kept to the arm itself, and above the
arm the shoulder starts further out, so the skin over the joint stays round as the arm drops.

Drinking power keeps the player's own skin colour. Instead, each gulp bulge travelling up the nose is a yellow lump of
liquid: `ElecMoleNoseRig` puts a small `Juice` ball in every nose segment, sized to the nose there, and `MoleRig`
shows and grows one only where a bulge passes.

Legs: the automatic weights also hung the round bottom of the body on the leg bones, so a running stride kicked the
back in. `KeepLegsOffTheBody` (in `ElecMoleEyeballs.cs`) keeps leg weight only below the hip joints and close round
each leg; the rest of the bottom follows the Hips.
