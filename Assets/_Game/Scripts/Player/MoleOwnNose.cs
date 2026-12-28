using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Player
{
    // The nose as its owner sees it where it passes right by their eye: crouched (the eye is just under the snout), and
    // hanging from an edge or climbing over it. There a copy is drawn instead, on bones of its own: bent clear of the
    // view, and where it would come within NoCloser of the eye it comes in from the edge of the view instead. The real
    // nose casts the shadow and stays exactly where everyone else sees it, and the hitbox with it (the hulls hang on
    // the real bones).
    public sealed class MoleOwnNose
    {
        public const float NoCloser = 0.35f, StepAside = 0.14f;

        private readonly SkinnedMeshRenderer real;
        private readonly Transform[] segments, ghosts;
        private readonly Vector3[] points, was;
        private readonly MaterialPropertyBlock block = new();
        private readonly Material below;
        private readonly SkinnedMeshRenderer copy;

        public MoleOwnNose(SkinnedMeshRenderer nose, Transform[] noseSegments)
        {
            real = nose;
            segments = noseSegments;
            var n = segments.Length;
            ghosts = new Transform[n];
            points = new Vector3[n];
            was = new Vector3[n];
            for (var i = 0; i < n; i++)
            {
                ghosts[i] = new GameObject("OwnNose" + i).transform;
                ghosts[i].SetParent(segments[i].parent, false);
            }
            // (what little of it hangs on the head goes with its root, which is out of the view)
            var bones = real.bones;
            for (var i = 0; i < bones.Length; i++) bones[i] = ghosts[Mathf.Max(0, System.Array.IndexOf(segments, bones[i]))];
            var part = new GameObject("MoleOwnNose") { layer = real.gameObject.layer };
            part.transform.SetParent(real.transform.parent, false);
            copy = part.AddComponent<SkinnedMeshRenderer>();
            var own = Resources.Load<Mesh>("MoleNoseOwn"); // (the same nose, lit right when drawn out: ElecMoleOwnNose)
            copy.sharedMesh = own != null && own.vertexCount == real.sharedMesh.vertexCount ? own : real.sharedMesh;
            copy.bones = bones;
            copy.rootBone = ghosts[n - 1];
            copy.updateWhenOffscreen = true;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.enabled = false;
            below = Resources.Load<Material>("MoleNoseBelow");
        }

        // Every frame, after the real nose has been laid out. wanted: this view needs the copy; shown: the nose is out.
        public void Draw(bool wanted, bool shown, Transform eye, bool crouched)
        {
            var mode = wanted ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (real.shadowCastingMode != mode) real.shadowCastingMode = mode;
            var draw = wanted && shown && real.enabled && eye != null;
            if (draw) draw = Lay(eye, crouched);
            if (copy.enabled != draw)
            {
                copy.enabled = draw;
                if (draw)
                {
                    // (looked along from right under it, it mirrored the grey of the dark room in patches, and its outline's
                    // black back showed beside it)
                    copy.sharedMaterials = crouched && below != null ? new[] { below } : real.sharedMaterials;
                }
            }
            if (!draw) return;
            real.GetPropertyBlock(block);
            copy.SetPropertyBlock(block);
        }

        private bool Lay(Transform eye, bool crouched)
        {
            var n = segments.Length;
            for (var i = 0; i < n; i++) points[i] = was[i] = segments[i].position;
            // (crouched the eye is right under the snout: always from above, or it swung in from a side)
            MoleRig.KeepClearOfEye(points, 0, n, crouched ? eye.up : null);
            var first = n;
            while (first > 0)
            {
                var from = points[first - 1] - eye.position;
                if (Vector3.Dot(from, eye.forward) < 0.05f || from.sqrMagnitude < NoCloser * NoCloser) break;
                first--;
            }
            if (first >= n - 1) return false;
            // the rest of it runs out of the view the short way
            var off = points[first] - eye.position;
            var aside = off - eye.forward * Vector3.Dot(off, eye.forward);
            aside = crouched || aside.sqrMagnitude < 1e-6f ? eye.up : aside.normalized;
            aside = (aside - eye.forward * 0.4f).normalized;
            for (var i = first - 1; i >= 0; i--) points[i] = points[i + 1] + aside * StepAside;
            // (round the bend gently: folded sharply, the skin split open there)
            for (var pass = 0; pass < 4; pass++)
                for (var i = Mathf.Max(1, first - 2); i <= Mathf.Min(n - 2, first + 2); i++)
                    points[i] = points[i] * 0.5f + (points[i - 1] + points[i + 1]) * 0.25f;
            for (var i = 0; i < n; i++)
            {
                // each ring square to the way the nose runs there: tilted, as the real one's are when its resting bend is
                // pulled straight, they stood out as teeth and gaps when looked along from this close
                var along = i == n - 1 ? points[i] - points[i - 1] : i == 0 ? points[1] - points[0] : (points[i + 1] - points[i]).normalized + (points[i] - points[i - 1]).normalized;
                var turned = i < n - 1 ? Quaternion.FromToRotation(was[i + 1] - was[i], points[i + 1] - points[i]) * segments[i].rotation : segments[i].rotation;
                ghosts[i].SetPositionAndRotation(points[i], Quaternion.FromToRotation(turned * Vector3.up, along) * turned);
                ghosts[i].localScale = segments[i].localScale;
            }
            return true;
        }
    }
}
