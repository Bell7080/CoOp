using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // An ordinary hinged door, single leaf or a double door. Opened by hand the R.E.P.O. way (DragOpenable):
    // hold the left button and the nose bites the leaf, then drag it with your view; let go and it swings on
    // its own momentum. A tap opens or shuts it. Bodies still push it open just by walking into it (players and
    // monsters alike, so a creature barges through), and no leaf ever goes into a body (SwingDoor.Bodies). One-way doors only open towards +Z of the door. Host-authoritative angles;
    // every peer animates the leaves (their colliders block players). Monsters' paths ignore the leaves.
    public sealed partial class SwingDoor : DragOpenable
    {
        public const float MaxAngle = 100f;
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
            ProtoAudio.PlayPitched(ProtoSound.DoorLatch, transform.position + Vector3.up, 0.8f, locking ? 1.05f : 0.9f);
            ProtoAudio.PlayPitched(ProtoSound.Beep, transform.position + Vector3.up * 1.2f, 0.25f, locking ? 1.1f : 0.9f);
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
                pick.ServerMoveTo(i, 0f);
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
        private void CreakRpc() => ProtoAudio.PlayPitched(ProtoSound.DoorCreak, transform.position + Vector3.up, 0.45f, 0.95f);

        private bool wasLocked;

        // A back door (drawn maps): bolted on its -Z side. From there anybody opens it, for good; from the other side it
        // does not give, except to a creature, which breaks the bolt.
        public readonly Unity.Netcode.NetworkVariable<bool> Bolted = new(false);
        [System.NonSerialized] public bool StartsBolted;   // host: set before it spawns
        private const float UnboltedAt = 12f;
        public bool ShutTo(Vector3 from) => IsSpawned && Bolted.Value && Vector3.Dot(from - transform.position, transform.forward) > 0f;

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Locked)
            {
                prompt = GameText.Format("door.locked", Mathf.CeilToInt(LockLeft));
                return InteractKind.None;
            }
            if (who != null && ShutTo(who.transform.position))
            {
                prompt = GameText.Get("door.bolted");
                return InteractKind.None;
            }
            return base.Describe(who, out prompt);
        }

        public override bool ServerHold(PlayerInteractor who, float dt) => !Locked && !ShutTo(who.transform.position) && base.ServerHold(who, dt);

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
                Mass = IsWardrobe ? 0.9f : 1f, // (was 1.1 and 1.6: the leaf came long after the view)
                Friction = 2.2f,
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
                if (Bolted.Value)
                    for (var i = 0; i < Parts.Length; i++)
                        if (Mathf.Abs(Position(i)) > UnboltedAt) { Bolted.Value = false; LockFxRpc(false); break; }
            }
            if (!LeavesTogether || LeafB == null || !IsServer || !IsSpawned || Positions.Count != 2) { base.FixedUpdate(); return; }
            if (Grabs.Count > 0) SetLeader(Grabs[0].Part);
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

        // Wardrobes only: which look a place takes when it is not the country's own (the steel locker of a Korean workplace).
        // Every peer works it out from its own copy of the map, so there is nothing to send. -1: the country's.
        public const int SteelLook = 4;
        public static System.Func<Vector3, int> LookAt;

        // Doors (2026-12-29, 우성: every Korean door was the same bare board): which of the prefab's Looks a door takes, by
        // the rooms on its two sides. -1: the country's own leaf models above.
        public enum DoorKind { Home, Steel, Shop, Work }
        public static System.Func<SwingDoor, int> DoorLook;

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
            if (IsServer) { LockedUntil.Value = 0d; Bolted.Value = StartsBolted; }
            ApplyStyle();
        }

        // The country's own door. Again on a client when its map arrives: the doors can come before it (a late
        // joiner) or before the new country (the next stage), and then stood there as plain boxes or as the last
        // country's.
        public void ApplyStyle()
        {
            var style = CurrentStyle != null ? CurrentStyle() : -1;
            if (!IsWardrobe && Looks.Length > 0)
            {
                var kind = DoorLook != null ? DoorLook(this) : -1;
                ShowDoorLook(kind);
                if (kind >= 0) return;
            }
            var look = IsWardrobe && style >= 0 && LookAt != null ? LookAt(transform.position) : -1;
            ShowLook(look >= 0 && look < Looks.Length && Looks[look].Parts is { Length: > 0 } ? look : style);
            if (style >= 0 && style < StyleModels.Length && StyleModels[style] != null && style != appliedStyle)
            {
                var handle = style < StyleHandleX.Length ? StyleHandleX[style] : 0f;
                ApplyModel(LeafA, StyleModels[style], Mirror(handle, SideA));
                if (LeafB != null) ApplyModel(LeafB, StyleModels[style], Mirror(handle, SideB)); // handles meet in the middle
                appliedStyle = style;
            }
        }

        // One of the whole doors (leaves, frame, fixed panel) in place of the boxes; -1 puts the boxes back, and the
        // country's leaves go over them again.
        private void ShowDoorLook(int kind)
        {
            for (var i = 0; i < Looks.Length; i++)
                if (Looks[i].Parts != null)
                    foreach (var part in Looks[i].Parts) if (part != null) part.SetActive(i == kind);
            var boxes = kind < 0;
            foreach (Transform t in transform) if (t.name is "Jamb" or "Filler") ShowBox(t, boxes);
            foreach (var leaf in new[] { LeafA, LeafB })
            {
                if (leaf == null) continue;
                var old = leaf.Find("StyleModel");
                if (old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); old.name = "Gone"; }
                foreach (Transform t in leaf) if (t.name is "Panel" or "Inset" or "Handle") ShowBox(t, boxes);
            }
            appliedStyle = -1;
        }

        // HIGHEST RULE (AGENTS.md): shown and solid go together. (The filler's NavMesh obstacle stays either way.)
        private static void ShowBox(Transform box, bool on)
        {
            foreach (var r in box.GetComponents<Renderer>()) r.enabled = on;
            foreach (var c in box.GetComponents<Collider>()) if (!c.isTrigger) c.enabled = on;
            foreach (Transform child in box) if (child.name.StartsWith("Hitbox", System.StringComparison.Ordinal)) child.gameObject.SetActive(on);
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
    }
}
