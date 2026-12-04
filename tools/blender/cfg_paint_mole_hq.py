# paint_mole.py settings for the v2 (higher-quality Tripo) mole: keep its own painting, greyed for the player
# tint. NOSE_ROOT is where the trunk leaves the face, in Blender coordinates after rig_animate.py with
# cfg_mole_hq.py (unit box (0.20, 0, 0.24) -> x 0, y -0.20*1.31, z (0.24+0.474)*1.31).
KEEP_TEXTURE = True
NOSE_ROOT = (0.0, -0.262, 0.935)
NOSE_REACH = 1.05
# a dark mouth line runs under the trunk root: eyes are the dark parts above z 0.85, off the middle
EYE_MIN_Z = 0.85
EYE_MIN_X = 0.06
# the trunk: a tube around this centre line (face -> bend -> tip), wider over the first two pieces,
# only in front of the face (y < FACE_Y)
NOSE_LINE = [(0, -0.262, 0.935), (0, -0.393, 0.883), (0, -0.472, 0.791), (0, -0.511, 0.686), (0, -0.531, 0.556), (0, -0.537, 0.464)]
NOSE_TUBE = (0.105, 0.08, 2)
FACE_Y = -0.29
# rig_mole_firm.py: body vertices in front of the face above this height are the trunk's root (the snout);
# lower down the belly bulges forward under the trunk and must stay body
SNOUT_MIN_Z = 0.76
EYE_SCALE = 1.12  # the whole eyeball incl. its lower rim highlight goes untinted
