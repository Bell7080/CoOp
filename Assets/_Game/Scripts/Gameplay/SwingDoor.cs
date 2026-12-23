using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // An ordinary hinged door, single leaf or a double door. Opened by hand the R.E.P.O. way (DragOpenable):
    // hold the left button and the nose bites the leaf, then drag it with your view; let go and it swings on
    // its own momentum. Bodies still push it open just by walking into it (players and monsters alike, so a
    // creature barges through). One-way doors only open towards +Z of the door. Host-authoritative angles;
    // every peer animates the leaves (their colliders block players). Monsters' paths ignore the leaves.
    public sealed class SwingDoor : DragOpenable
    {
        public const float MaxAngle = 100f;
        public const float PushStrength = 140f;   // degrees per second per m/s of walking into it
        public const float GustSpeed = 420f;      // degrees per second a gust flings it

        public Transform LeafA, LeafB;            // pivots at the hinges; leaves extend along -SideA*X / -SideB*X
        public float SideA = 1f, SideB = -1f;     // which jamb each hinge is on (+X or -X)
        public float LeafWidth = 1.5f;
        public bool OneWay;

        public static readonly System.Collections.Generic.List<SwingDoor> All = new();

        // Electronic door lock (shop): shut and immovable until then; a TV charging into it is stunned twice as long.
        public const float LockSeconds = 60f;
        public readonly Unity.Netcode.NetworkVariable<double> LockedUntil = new(0d);
        public float LockLeft => IsSpawned && NetworkManager != null ? Mathf.Max(0f, (float)(LockedUntil.Value - NetworkManager.ServerTime.Time)) : 0f;
        public bool Locked => LockLeft > 0f;

        // Host: lock it (not wardrobes: somebody could be shut inside for a minute).
        public bool ServerLock()
        {
            if (!IsServer || !IsSpawned || IsWardrobe) return false;
            LockedUntil.Value = NetworkManager.ServerTime.Time + LockSeconds;
            ServerHoldShut();
            LockFxRpc(true);
            return true;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void LockFxRpc(bool locking)
        {
            ProtoAudio.PlayPitched(ProtoSound.DoorLatch, transform.position + Vector3.up, 0.8f, locking ? 1.3f : 0.9f);
            ProtoAudio.PlayPitched(ProtoSound.Beep, transform.position + Vector3.up * 1.2f, 0.5f, locking ? 1.4f : 0.9f);
        }

        // Host: one open door that nobody is near or holding swings shut by itself, slowly (the building's voltage,
        // StageDirector). False: there was none.
        public static bool ServerCloseOne()
        {
            SwingDoor pick = null;
            var seen = 0;
            foreach (var door in All)
            {
                if (door == null || !door.IsServer || !door.IsSpawned || door.IsWardrobe || door.Locked || !door.IsOpen || door.Grabs.Count > 0) continue;
                if (door.SomebodyNear(2f)) continue;
                if (Random.Range(0, ++seen) == 0) pick = door;
            }
            if (pick == null) return false;
            for (var i = 0; i < pick.Parts.Length; i++)
                if (Mathf.Abs(pick.Position(i)) > 2f) pick.ServerKick(i, -pick.Position(i) * pick.Parts[i].Friction); // (friction stops it just at the latch)
            LastClosed = pick;
            pick.CreakRpc();
            return true;
        }

        public static SwingDoor LastClosed { get; private set; }

        private bool SomebodyNear(float metres)
        {
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value && (p.transform.position - transform.position).sqrMagnitude < metres * metres + 1f) return true;
            foreach (var m in TempMonster.All)
                if (m != null && m.IsSpawned && (m.transform.position - transform.position).sqrMagnitude < metres * metres + 1f) return true;
            return false;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void CreakRpc() => ProtoAudio.PlayPitched(ProtoSound.DoorMove, transform.position + Vector3.up, 0.4f, 0.75f);

        private bool wasLocked;

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Locked)
            {
                prompt = GameText.Format("door.locked", Mathf.CeilToInt(LockLeft));
                return InteractKind.None;
            }
            return base.Describe(who, out prompt);
        }

        public override bool ServerHold(PlayerInteractor who, float dt) => !Locked && base.ServerHold(who, dt);

        // Walk-in wardrobes (jangnong) are swing doors too, built as "Wardrobe_NN" (ElecMoleDoors).
        // (the models are made to these sizes: tools/blender/make_wardrobes.py)
        public const float WardrobeWidth = 1.4f, WardrobeDepth = 1.05f, WardrobeHeight = 2.1f;
        public bool IsWardrobe => name.Contains("Wardrobe_");

        protected override void Awake()
        {
            // the leaves become DragOpenable parts before the base caches their rest poses
            var parts = new System.Collections.Generic.List<DragPart> { Leaf(LeafA, SideA) };
            if (LeafB != null) parts.Add(Leaf(LeafB, SideB));
            Parts = parts.ToArray();
            NameKey = IsWardrobe ? "openable.wardrobe" : "openable.door";
            base.Awake();
            All.Add(this);
        }

        private DragPart Leaf(Transform pivot, float side)
        {
            var open = OpenAngle(side, 1f);
            return new DragPart
            {
                Pivot = pivot,
                Kind = DragPartKind.Hinge,
                Min = OneWay ? (open > 0f ? 0f : -MaxAngle) : -MaxAngle,
                Max = OneWay ? (open > 0f ? MaxAngle : 0f) : MaxAngle,
                Mass = IsWardrobe ? 1.1f : 1.6f,
                Friction = 1.1f,
                LatchBelow = 2f,
            };
        }

        // ---------- leaves that move as one ----------

        // Wardrobes: pull either leaf and the other mirrors it, so one drag opens or shuts the whole front.
        public bool LeavesTogether;
        private int leader;

        protected override bool ServerFollows(int part) => LeavesTogether && part != leader;

        protected override void FixedUpdate()
        {
            if (IsServer && IsSpawned)
            {
                var locked = Locked;
                if (wasLocked && !locked) LockFxRpc(false);
                wasLocked = locked;
                if (locked) { ServerHoldShut(); return; }
            }
            if (!LeavesTogether || LeafB == null || !IsServer || !IsSpawned || Positions.Count != 2) { base.FixedUpdate(); return; }
            if (Grabs.Count > 0) SetLeader(Grabs[0].Part);
            else if (float.IsNaN(ServerShove(leader)) && !float.IsNaN(ServerShove(1 - leader))) SetLeader(1 - leader);
            base.FixedUpdate();
            ServerMirror(leader, 1 - leader);
        }

        private void SetLeader(int part)
        {
            if (part is 0 or 1) leader = part;
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        // ---------- per-country door models ----------

        // Door leaf models, one per style (the map's country: Korea, Japan, China, USA by MapCountry order).
        // Each is fitted over a leaf's box panel, which stays as the (hidden) collider. Empty: the box door.
        public GameObject[] StyleModels = System.Array.Empty<GameObject>();
        // Which side of each model its handle is on (sign of local X as imported); the leaf's free edge gets it.
        public float[] StyleHandleX = System.Array.Empty<float>();

        // Which style the current stage uses (the map sets this; -1 or unset keeps the box door).
        public static System.Func<int> CurrentStyle;

        private int appliedStyle = -1;

        // Wardrobes carry a whole model per style instead (carcass and both leaves); one is shown.
        [System.Serializable]
        public struct Look { public GameObject[] Parts; }
        public Look[] Looks = System.Array.Empty<Look>();

        public void ShowLook(int style)
        {
            if (style < 0 || style >= Looks.Length || Looks[style].Parts == null || Looks[style].Parts.Length == 0) return;
            for (var i = 0; i < Looks.Length; i++)
                if (Looks[i].Parts != null)
                    foreach (var part in Looks[i].Parts) if (part != null) part.SetActive(i == style);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) LockedUntil.Value = 0d;
            ApplyStyle();
        }

        // The country's own door. Again on a client when its map arrives: the doors can come before it (a late
        // joiner) or before the new country (the next stage), and then stood there as plain boxes or as the last
        // country's.
        public void ApplyStyle()
        {
            var style = CurrentStyle != null ? CurrentStyle() : -1;
            ShowLook(style);
            if (style >= 0 && style < StyleModels.Length && StyleModels[style] != null && style != appliedStyle)
            {
                var handle = style < StyleHandleX.Length ? StyleHandleX[style] : 0f;
                ApplyModel(LeafA, StyleModels[style], Mirror(handle, SideA));
                if (LeafB != null) ApplyModel(LeafB, StyleModels[style], Mirror(handle, SideB)); // handles meet in the middle
                appliedStyle = style;
            }
        }

        // A leaf hinged on `side` has its free edge towards -side * X: mirror the model if its handle is elsewhere.
        private static bool Mirror(float handleX, float side) => handleX != 0f && Mathf.Sign(handleX) != -Mathf.Sign(side);

        // Every peer: fit the model over the leaf's "Panel" box and hide the box look (the colliders stay).
        private static void ApplyModel(Transform leaf, GameObject model, bool mirror)
        {
            if (leaf == null) return;
            var old = leaf.Find("StyleModel");
            if (old != null) Destroy(old.gameObject);
            var panel = leaf.Find("Panel");
            if (panel == null) return;
            var holder = new GameObject("StyleModel").transform;
            holder.SetParent(leaf, false);
            holder.localPosition = panel.localPosition;
            holder.localRotation = panel.localRotation;
            // the fit node carries the scale with no rotation of its own: the FBX root is rotated (Z-up import),
            // so scaling the instance itself would stretch the wrong axes
            var fit = new GameObject("Fit").transform;
            fit.SetParent(holder, false);
            var instance = Instantiate(model, fit, false);
            foreach (var c in instance.GetComponentsInChildren<Collider>(true)) Destroy(c);
            // model bounds in holder space -> scale to the panel box (x width, y height, z thickness)
            var bounds = new Bounds();
            var first = true;
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                for (var k = 0; k < 8; k++)
                {
                    var corner = holder.InverseTransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (first) { bounds = new Bounds(corner, Vector3.zero); first = false; } else bounds.Encapsulate(corner);
                }
            }
            if (first || bounds.size.x < 0.001f || bounds.size.y < 0.001f) { Destroy(holder.gameObject); return; }
            var target = panel.localScale; // the panel is a unit cube scaled to the leaf
            var scale = new Vector3(target.x / bounds.size.x, target.y / bounds.size.y, Mathf.Max(target.z, 0.04f) / Mathf.Max(bounds.size.z, 0.001f));
            if (mirror) scale.x = -scale.x;
            fit.localScale = scale;
            fit.localPosition = -Vector3.Scale(bounds.center, scale);
            foreach (var r in leaf.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(holder)) continue;
                r.enabled = false; // the box panel, inset and handles
                // HIGHEST RULE (AGENTS.md): what is not shown is not solid
                foreach (var c in r.GetComponents<Collider>()) if (!c.isTrigger) c.enabled = false;
                foreach (Transform child in r.transform)
                    if (child.name.StartsWith("Hitbox", System.StringComparison.Ordinal)) child.gameObject.SetActive(false);
            }
            // ...and the leaf is solid exactly where its model is (still: concave meshes are exact)
            foreach (var f in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var mc = f.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = f.sharedMesh;
            }
        }

        // Host: someone standing inside a wardrobe with its door shut (muffles the clock spider's alarm).
        public static bool InClosedWardrobe(Vector3 position)
        {
            foreach (var door in All)
            {
                if (door == null || !door.IsSpawned || !door.IsWardrobe || door.IsOpen) continue;
                if (door.Contains(position)) return true;
            }
            return false;
        }

        // A wardrobe: is this point inside it?
        public bool Contains(Vector3 position)
        {
            var local = transform.InverseTransformPoint(position);
            return Mathf.Abs(local.x) < WardrobeWidth / 2f && Mathf.Abs(local.z) < WardrobeDepth / 2f && local.y > -0.2f && local.y < WardrobeHeight + 0.2f;
        }

        // Host: a gust (the fan crawler) flings it open.
        public void ServerBlow(Vector3 from)
        {
            if (!IsServer || IsOpen || Locked) return;
            var away = Vector3.Dot(from - transform.position, transform.forward) > 0f ? -1f : 1f;
            if (OneWay) away = 1f;
            ServerKick(0, Mathf.Sign(OpenAngle(SideA, away)) * GustSpeed);
            if (LeafB != null) ServerKick(1, Mathf.Sign(OpenAngle(SideB, away)) * GustSpeed);
        }

        // Rotating a leaf by +angle about Y turns its free end towards +Z for a hinge on +X (towards -Z for -X).
        private static float OpenAngle(float side, float towardsZ) => side * towardsZ * 90f;

        // Host: bodies walking into a leaf shove it (degrees per second), or NaN.
        protected override float ServerShove(int part)
        {
            var leaf = part == 0 ? LeafA : LeafB;
            var side = part == 0 ? SideA : SideB;
            if (leaf == null) return float.NaN;
            var hinge = leaf.position;
            var along = leaf.rotation * new Vector3(-side, 0f, 0f);           // hinge -> free end
            var normal = Vector3.Cross(Vector3.up, along).normalized;
            var push = 0f;
            void Pusher(Vector3 position, Vector3 velocity)
            {
                var r = position - hinge;
                r.y = 0f;
                var s = Vector3.Dot(r, along);
                var n = Vector3.Dot(r, normal);
                if (s < -0.2f || s > LeafWidth + 0.35f || Mathf.Abs(n) > 0.75f) return;
                var into = -Mathf.Sign(n) * Vector3.Dot(velocity, normal);     // speed towards the leaf
                var pressed = Mathf.Abs(n) < 0.4f;
                // (standing still in a shut wardrobe, perhaps on top of something that lies in there, does not push the
                // doors open again: only walking into them does)
                if (IsWardrobe && !IsOpen && into < 0.5f && Contains(position)) { into = 0f; pressed = false; }
                var shove = Mathf.Max(into, 0f) + (pressed ? 1.2f : 0f); // pressed against it
                if (shove <= 0f) return;
                // turning direction: away from the pusher's side
                push += -Mathf.Sign(n) * shove * PushStrength / Mathf.Max(0.5f, s + 0.3f);
            }
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value && p.TryGetComponent<PlayerInteractor>(out var pi) && !GrabbedBy(pi))
                    Pusher(p.transform.position + Vector3.down * 0.5f, pi.MotionVelocity);
            foreach (var m in TempMonster.All)
                if (m != null && m.IsSpawned && !m.Slipping.Value && m.Mode.Value != CreatureMode.Latched // (cloth through the gap; clinging to somebody)
                    && m.TryGetComponent<UnityEngine.AI.NavMeshAgent>(out var agent))
                    Pusher(m.transform.position, agent.velocity * 1.6f + (agent.velocity.sqrMagnitude > 0.1f ? agent.velocity.normalized : Vector3.zero));
            return Mathf.Abs(push) > 0.01f ? push : float.NaN;
        }
    }
}
