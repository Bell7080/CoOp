using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Map
{
    // The stage's random map (Docs/MAP_GENERATION.md). The host draws a seed and a country for every stage and
    // the difficulty follows the stage number (layout 1..5, required power without end). Those three values are replicated; every peer lays the
    // same map out (MapGenerator) and builds its walls, floors, holes, structures and furniture locally
    // (MapBuilder), then bakes the NavMesh over it and the crashed ship. Only the host spawns the networked
    // things (appliances, lamps, CCTV, swing doors, wardrobes, creatures).
    // The dev quick restart re-spawns this scene object, which draws a new map.
    public sealed partial class StageMap : NetworkBehaviour
    {
        public static StageMap Instance { get; private set; }

        // What the next map is (dev tools: next level, another country). Null country = CountryBag.
        public static int NextLevel = 1;
        public static MapCountry? NextCountry;
        public static int? NextSeed;            // dev tools and checks: this very map
        public const float LowRoomLampBoost = 1.63f;

        public MapLibrary Library;
        public NavMeshSurface Surface;      // on the scene's map root (the ship): baked again with the new map
        public Transform CeilingRoot;

        public readonly NetworkVariable<int> Seed = new(0);
        public readonly NetworkVariable<MapCountry> Country = new(MapCountry.Korea);
        public readonly NetworkVariable<int> Difficulty = new(1);
        public readonly NetworkVariable<int> Required = new(2500);
        public readonly NetworkVariable<byte> Wanted = new(0);   // the job's appliance (its place in Library.Items + 1): at least three of them
        public readonly NetworkVariable<SpecialStage> Special = new(SpecialStage.None);   // (NoLamps, Fog, ... from stage 3 on)
        public readonly NetworkVariable<int> Generation = new(0);   // last: it tells clients the rest is in

        public MapPlan Plan { get; private set; }
        public MapBuild Built { get; private set; }
        public int BuiltGeneration { get; private set; } = -1;
        public float BuiltAt { get; private set; } = -100f;

        public static event System.Action Rebuilt;

        private readonly List<NetworkObject> spawned = new();
        private readonly List<GameObject> serverOnly = new();
        private readonly List<(string Id, TempMonster Monster, NetSpawn Start)> creatures = new();   // host: what came onto this map (the killed ones: StageMap.Respawn)

        private void Awake()
        {
            Instance = this;
            TeamMarks = new NetworkList<TeamMark>();
        }

        // The door says what is behind it (four kinds a country, SwingDoor.Looks). The room that needs the plainer door decides: a store behind a kitchen
        // has the kitchen's back door. Every peer reads it off its own copy of the map.
        private static int DoorKindOf(SwingDoor door)
        {
            if (Instance == null || !Instance.IsSpawned) return -1;
            var own = (int)Instance.Country.Value * System.Enum.GetValues(typeof(SwingDoor.DoorKind)).Length;
            if (Instance.Plan is not { } plan) return own + (int)SwingDoor.DoorKind.Home;
            var at = door.transform.position; var through = door.transform.forward * 1.2f;
            var areas = (plan.RoomAt(at + through)?.Area ?? MapArea.None) | (plan.RoomAt(at - through)?.Area ?? MapArea.None);
            bool Any(MapArea a) => (areas & a) != 0;
            return own + (int)(Any(MapArea.Storage | MapArea.Workshop) ? SwingDoor.DoorKind.Work
                : Any(MapArea.Utility) ? SwingDoor.DoorKind.Steel
                : Any(MapArea.Shop | MapArea.Dining | MapArea.Office) ? SwingDoor.DoorKind.Shop
                : Any(MapArea.Living | MapArea.Bedroom | MapArea.Kitchen | MapArea.Bath) ? SwingDoor.DoorKind.Home
                : SwingDoor.DoorKind.Steel);
        }

        // Swing doors and wardrobes take the door model of the stage's country (MapCountry order = style index).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookDoorStyle()
        {
            SwingDoor.CurrentStyle = () => Instance != null && Instance.IsSpawned ? (int)Instance.Country.Value : -1;
            // (2026-12-29) a mother-of-pearl wardrobe belongs in a home: offices, workshops and stores get a steel locker
            SwingDoor.LookAt = at => Instance != null && Instance.Plan is { Drawn: true } plan &&
                plan.RoomAt(at)?.Area is MapArea.Office or MapArea.Workshop or MapArea.Storage or MapArea.Utility ? SwingDoor.SteelLook : -1;
            SwingDoor.DoorLook = DoorKindOf;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Clear(false);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Required.OnValueChanged += OnRequired;
            if (IsServer)
            {
                ServerNewMap();
                return;
            }
            Generation.OnValueChanged += OnGeneration;
            BuildLocal();
            RefreshDoors();
            ApplyRequired();
        }

        public override void OnNetworkDespawn()
        {
            Required.OnValueChanged -= OnRequired;
            Generation.OnValueChanged -= OnGeneration;
            if (IsServer) ServerDespawnAll();
            Clear(true);
        }

        private void OnGeneration(int previous, int current)
        {
            BuildLocal();
            RefreshDoors();
        }

        private static void RefreshDoors()
        {
            foreach (var door in SwingDoor.All) if (door != null && door.IsSpawned) door.ApplyStyle();
        }
        private void OnRequired(int previous, int current) => ApplyRequired();

        public string DisplayName => GameText.Format("map.banner", GameText.Get("map.country." + Country.Value), Difficulty.Value);

        // ---------- host ----------

        // A fresh map: new seed, the chosen (or a random) country, the difficulty of the current stage.
        public void ServerNewMap()
        {
            if (!IsServer) return;
            ServerDespawnAll();
            var random = new System.Random(System.Environment.TickCount ^ GetHashCode());
            Seed.Value = NextSeed ?? random.Next(1, int.MaxValue);
            NextSeed = null;
            Country.Value = NextCountry ?? CountryBag.Draw(random);
            CountryBag.Played(Country.Value);
            NextCountry = null;
            Difficulty.Value = Mathf.Max(1, NextLevel); // (the layout table stops at 5, the required power does not: StageCurve)
            TeamMarks.Clear();
            Special.Value = DrawSpecial(Difficulty.Value, random);
            if (NextNeedsLamps && Special.Value == SpecialStage.NoLamps) Special.Value = SpecialStage.Fog;
            Wanted.Value = (byte)Mathf.Clamp(NextWanted, 0, 255);
            extraOwed = NextExtra;
            NextWanted = 0;
            NextNeedsLamps = NextExtra = false;
            BuildLocal();
            ServerSpawnAll();
            if (Built != null) later.AddRange(Built.Later);
            Required.Value = Built != null ? Built.RequiredWatts : 2500;
            ApplyRequired();
            Generation.Value++;
            Debug.Log($"[ElecMole] Map: {Country.Value} level {Difficulty.Value} seed {Seed.Value}, {Plan?.Rooms.Count} rooms, {spawned.Count} networked objects, {Built?.TotalWatts} W on the map, {Required.Value} W required");
        }

        // A creature that starts where a pit or the furniture cuts the floor off would spend the stage in one room: it
        // starts in the farthest room that does lead to the ship instead.
        private void ServerFreeStart(NetSpawn s)
        {
            if (!NavMesh.SamplePosition(MapPlan.ShipDoor + Vector3.right * 2f, out var ship, 3f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            bool Leads(Vector3 from, out Vector3 floor)
            {
                floor = from;
                if (!NavMesh.SamplePosition(from, out var at, 3f, NavMesh.AllAreas)) return false;
                floor = at.position;
                return NavMesh.CalculatePath(at.position, ship.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            }
            if (Leads(s.Position, out _)) return;
            PlanRoom best = null;
            var where = s.Position;
            foreach (var r in Plan.Rooms)
            {
                if (r.IsSide || r.Entrance || r.Powered || r.Depth == int.MaxValue || r.Depth < 2 || (best != null && r.Depth <= best.Depth)) continue;
                if (Built.Spawns.Exists(x => x.Kind == SpawnKind.Creature && x.Room == r.Index)) continue;
                if (!Leads(MapBuilder.Anchor(Plan, r), out var floor)) continue;
                best = r;
                where = floor;
            }
            if (best == null) return;
            s.Position = where;
            s.Room = best.Index;
            s.Route = new List<int> { best.Index };
        }

        private void ServerSpawnAll()
        {
            if (Built == null) return;
            var live = Built.Spawns.FindAll(s => s.Kind == SpawnKind.Cctv && s.Prefab != null);
            while (live.Count > CctvCamera.LiveAtStart) live.RemoveAt(Random.Range(0, live.Count));
            foreach (var s in Built.Spawns)
            {
                if (s.Prefab == null) continue;
                switch (s.Kind)
                {
                    case SpawnKind.Creature:
                        ServerFreeStart(s);
                        SpawnCreature(s);
                        break;
                    case SpawnKind.DisguisedCreature:
                        SpawnCreature(s);
                        break;
                    case SpawnKind.PowerGate:
                        Spawn(s.Prefab, s.Position, s.Rotation, ready: go =>
                        {
                            var gate = go.GetComponent<PowerGate>();
                            gate.TerminalAt.Value = s.Side;
                            gate.TerminalYaw.Value = s.SideYaw;
                        });
                        break;
                    case SpawnKind.Breaker:
                        Spawn(s.Prefab, s.Position, s.Rotation, ready: go => go.GetComponent<BreakerPanel>().Zone.Value = s.Zone);
                        break;
                    case SpawnKind.Cctv:
                        Spawn(s.Prefab, s.Position, s.Rotation, ready: go => go.GetComponent<CctvCamera>().StartsOn = live.Contains(s));
                        break;
                    case SpawnKind.SwingDoor when s.Bolted:
                        Spawn(s.Prefab, s.Position, s.Rotation, ready: go => go.GetComponent<SwingDoor>().StartsBolted = true);
                        break;
                    default:
                        Spawn(s.Prefab, s.Position, s.Rotation, s.StartsOff, s.Kind == SpawnKind.Item ? s.Watts : 0, s.Overcharged);
                        break;
                }
            }
        }

        // startsOff: an out lamp, spawned empty; a player pumps power into it with the nose (right button).
        private NetworkObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, bool startsOff = false, int watts = 0, bool overcharged = false, System.Action<GameObject> ready = null)
        {
            var go = Instantiate(prefab, position, rotation);
            ready?.Invoke(go);
            if (watts > 0 && go.TryGetComponent<Appliance>(out var appliance)) { appliance.Watts = watts; appliance.Overcharged.Value = overcharged; }
            if (startsOff && go.TryGetComponent<InstalledDevice>(out var device)) device.StartsOn = false;
            var no = go.GetComponent<NetworkObject>();
            if (no == null) { Destroy(go); return null; }
            no.Spawn(true);
            spawned.Add(no);
            return no;
        }

        // Where a walking creature starts: its spot, or, when holes cut that room off from the ship, the farthest
        // room that is not (it would spend the stage in there otherwise).
        private Vector3 WalkableStart(Vector3 wanted)
        {
            var path = new NavMeshPath();
            var ship = NavMesh.SamplePosition(MapPlan.ShipDoor + Vector3.right * 2f, out var s, 3f, NavMesh.AllAreas) ? s.position : wanted;
            bool Walks(Vector3 at, out Vector3 floor)
            {
                floor = at;
                if (!NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) return false;
                floor = hit.position;
                return NavMesh.CalculatePath(floor, ship, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            }
            if (Walks(wanted, out var first)) return first;
            var rooms = new List<PlanRoom>();
            foreach (var r in Plan.Rooms) if (!r.IsSide && !r.Entrance && !r.Powered && r.Depth >= 2 && r.Depth != int.MaxValue) rooms.Add(r);
            rooms.Sort((a, b) => b.Depth.CompareTo(a.Depth));
            foreach (var r in rooms) if (Walks(MapBuilder.Anchor(Plan, r), out var at)) return at;
            return first;
        }

        // again: one the players killed before; power: what it had left when it went away (0: all of it).
        private void SpawnCreature(NetSpawn s, bool again = false, float power = 0f)
        {
            var position = s.Position;
            if (s.Kind == SpawnKind.Creature) position = WalkableStart(position);
            var go = Instantiate(s.Prefab, position, s.Kind == SpawnKind.Creature ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : s.Rotation);
            var monster = go.GetComponent<TempMonster>();
            if (monster != null)
            {
                // patrol: through the rooms of its route (the nearest walkable spot of each)
                var waypoints = new List<Transform>();
                var routeRoot = new GameObject("Route_" + s.Id).transform;
                serverOnly.Add(routeRoot.gameObject);
                if (s.Route != null)
                    foreach (var index in s.Route)
                    {
                        if (index < 0 || index >= Plan.Rooms.Count) continue;
                        var anchor = MapBuilder.Anchor(Plan, Plan.Rooms[index]);
                        if (NavMesh.SamplePosition(anchor, out var w, 3f, NavMesh.AllAreas)) anchor = w.position;
                        var t = new GameObject("Waypoint_" + waypoints.Count).transform;
                        t.SetParent(routeRoot, false);
                        t.position = anchor;
                        waypoints.Add(t);
                    }
                // a disguised one walks to the nearest doorways of its room once it wakes
                if (s.Kind == SpawnKind.DisguisedCreature && s.Room >= 0)
                    foreach (var id in Plan.Rooms[s.Room].DoorIds)
                    {
                        var d = Plan.Doors[id];
                        var p = d.Mid + d.Into(Plan.Rooms[s.Room]) * 1.5f;
                        if (NavMesh.SamplePosition(p, out var w, 3f, NavMesh.AllAreas)) p = w.position;
                        var t = new GameObject("Waypoint_" + waypoints.Count).transform;
                        t.SetParent(routeRoot, false);
                        t.position = p;
                        waypoints.Add(t);
                    }
                monster.Waypoints = waypoints.ToArray();
                monster.PoseItem.Value = s.Pose;
                if (s.Kind == SpawnKind.Creature) monster.StartsDisguised = false;   // (one that hid comes back walking when its spot is taken)
                monster.CameBack = again;
                monster.RestFor = s.Rest;
                creatures.Add((s.Id, monster, s));
                if (Library.BatteryPrefab != null)
                {
                    var battery = Spawn(Library.BatteryPrefab, position, Quaternion.identity);
                    if (battery != null) monster.Battery = battery.GetComponent<CreatureBattery>();
                }
            }
            var no = go.GetComponent<NetworkObject>();
            if (no == null) { Destroy(go); return; }
            no.Spawn(true);
            spawned.Add(no);
            if (power > 0f && monster != null) monster.Power.Value = Mathf.Min(power, monster.Power.Value);
        }

        // One more creature in the middle of a stage (the building's voltage): somewhere it can walk to the ship from, at
        // least `away` metres from every living player and out of everybody's sight. No stronger than
        // maxGrade (CreatureGrades). False: no such place right now.
        public bool ServerSpawnExtra(float away, int maxGrade)
        {
            if (!IsServer || Plan == null || Built == null) return false;
            var kinds = CreatureGrades.Joining(System.Array.FindAll(Library.Creatures, c => c?.Prefab != null), Difficulty.Value, maxGrade, Special.Value == SpecialStage.Spiders, ServerPresent);
            if (kinds.Count == 0) return false;
            var weights = kinds.ConvertAll(c => c.Weight);
            var random = new System.Random(Random.Range(0, int.MaxValue));
            if (!ServerHiddenRoom(away, random, out var room, out var at)) return false;
            var pick = kinds[MapGenerator.Pick(weights, random)];
            SpawnCreature(new NetSpawn { Kind = SpawnKind.Creature, Prefab = pick.Prefab, Position = at, Room = room, Route = new List<int> { room }, Id = pick.Id });
            Debug.Log($"[ElecMole] Voltage: an extra {pick.Id} in room {room}");
            return true;
        }

        // A random room a creature can come in by: at least `away` metres from every living player, out of everybody's
        // sight, and with a way to the ship.
        private bool ServerHiddenRoom(float away, System.Random random, out int index, out Vector3 where)
        {
            index = -1;
            where = default;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(MapPlan.ShipDoor + Vector3.right * 2f, out var ship, 3f, NavMesh.AllAreas)) return false;
            var rooms = new List<PlanRoom>();
            foreach (var r in Plan.Rooms) if (!r.IsSide && !r.Entrance && !r.Powered && r.Depth != int.MaxValue) rooms.Add(r);
            MapGenerator.Shuffle(rooms, random);
            foreach (var room in rooms)
            {
                if (!NavMesh.SamplePosition(MapBuilder.Anchor(Plan, room), out var at, 3f, NavMesh.AllAreas)) continue;
                if (!HiddenFromPlayers(at.position, away)) continue;
                if (!NavMesh.CalculatePath(at.position, ship.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                index = room.Index;
                where = at.position;
                return true;
            }
            return false;
        }

        // One stage in five from the third on is a strange one (told on the ship's screen).
        public const int SpecialFrom = 3;
        public const double SpecialShare = 0.2;
        // From the shop (StageDirector.ServerHandOver), read once by the next map: the job's appliance (+ 1), a job that
        // needs breakers (so no stage without lamps), one more creature (the cursed capsule).
        public static int NextWanted;
        public static bool NextNeedsLamps, NextExtra;
        private bool extraOwed;
        private float nextExtraTry;

        private void ServerTickExtra()
        {
            if (!extraOwed || Time.time < nextExtraTry) return;
            nextExtraTry = Time.time + 1f;
            if (ServerSpawnExtra(12f, 2)) extraOwed = false;
        }

        public static SpecialStage? NextSpecial;       // the next map's (development tools); null: drawn
        private static SpecialStage DrawSpecial(int stage, System.Random random)
        {
            var next = NextSpecial;
            NextSpecial = null;
            if (next.HasValue) return next.Value;
            if (stage < SpecialFrom || random.NextDouble() >= SpecialShare) return SpecialStage.None;
            return (SpecialStage)(1 + random.Next(4));
        }

        public static bool HiddenFromPlayers(Vector3 at, float away)
        {
            foreach (var p in Player.PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                if ((p.transform.position - at).sqrMagnitude < away * away) return false;
                var camera = CctvCamera.ServerWatching(p.OwnerClientId);   // (nor on the screen of whoever sits at the cameras)
                if (camera != null && (camera.transform.position - at).sqrMagnitude < 20f * 20f
                    && !SkinnedHitboxes.Linecast(camera.transform.position + camera.transform.forward * 0.3f, at + Vector3.up * 1.2f, null, p.transform, out _)) return false;
                if (!p.TryGetComponent<Player.PlayerInteractor>(out var who)) continue;
                for (var h = 0.4f; h < 2.1f; h += 0.8f)   // feet, middle, head
                    if (!SkinnedHitboxes.Linecast(who.EyePosition, at + Vector3.up * h, null, p.transform, out _)) return false;
            }
            return true;
        }

        private void ServerDespawnAll()
        {
            PowerPuddle.ServerClear();
            foreach (var no in spawned)
                if (no != null && no.IsSpawned) no.Despawn(true);
            spawned.Clear();
            foreach (var go in serverOnly) if (go != null) Destroy(go);
            serverOnly.Clear();
            creatures.Clear();
            fallen.Clear();
            coming.Clear();
            leaving.Clear();
            later.Clear();
        }

        // ---------- every peer ----------

        // immediate: right away (a new map is built in the same frame on a quick restart, and its NavMesh bake
        // must not see the old one); otherwise at the end of the frame (scene teardown).
        private void Clear(bool immediate)
        {
            if (Built != null)
            {
                if (Built.Root != null) { if (immediate) DestroyImmediate(Built.Root.gameObject); else Destroy(Built.Root.gameObject); }
                if (Built.Ceilings != null) { if (immediate) DestroyImmediate(Built.Ceilings.gameObject); else Destroy(Built.Ceilings.gameObject); }
            }
            Built = null;
            Plan = null;
            BuiltGeneration = -1;
        }

        private void BuildLocal()
        {
            if (Library == null) { Debug.LogError("[ElecMole] StageMap has no MapLibrary"); return; }
            if (Built != null && BuiltGeneration == Generation.Value && !IsServer) return;
            if (Built != null)
            {
                // destroy now, so the NavMesh bake below does not see the old map
                if (Built.Root != null) DestroyImmediate(Built.Root.gameObject);
                if (Built.Ceilings != null) DestroyImmediate(Built.Ceilings.gameObject);
                Built = null;
            }
            Plan = MapGenerator.Plan(Library, Seed.Value, Country.Value, Difficulty.Value, Special.Value, Wanted.Value > 0 && Wanted.Value <= Library.Items.Length ? Library.Items[Wanted.Value - 1].Id : null);
            var parent = Surface != null ? Surface.transform : transform;
            Built = MapBuilder.Build(Library, Plan, parent, CeilingRoot != null ? CeilingRoot : transform);
            MapSurfaces.Apply(Built); // PBR walls / floors / ceilings (before the NavMesh bake below)
            BuiltGeneration = Generation.Value;
            BuiltAt = Time.time;
            Physics.SyncTransforms();
            MapDecor.Dress(Library, Plan, Built); // before the bake: creatures walk around it; the openable furniture still stands
            var wider = WiderBridges(Built.Root);
            Physics.SyncTransforms();
            if (Surface != null)
            {
                Surface.overrideVoxelSize = true;
                Surface.voxelSize = BakeVoxel;
                Surface.BuildNavMesh();
            }
            DestroyImmediate(wider);
            // openable furniture: baked like any piece, then handed over to the networked copies the host spawns
            foreach (var go in Built.LocalOpenables) if (go != null) DestroyImmediate(go);
            Built.LocalOpenables.Clear();
            if (StageDirector.Instance != null) StageDirector.Instance.SetEmergencyLights(Built.Emergency.ToArray());
            foreach (var placed in MapPlaced.All) Configure(placed);
            ResetFeatures();
            Rebuilt?.Invoke();
        }

        // Six voxels to the creatures' 0.5 m radius (Unity's own choice is three, 17 cm): the coarse bake lost lanes
        // between furniture that a body fits through, and with them whole rooms.
        public const float BakeVoxel = 0.5f / 6f;

        // Only while the NavMesh bakes: the 1.2 m bridges count as 1.6 m wide. Their own width leaves a 0.2 m lane
        // for a body of 0.5 m radius, which the bake lost more often than not, so creatures stopped at the gap.
        private static GameObject WiderBridges(Transform root)
        {
            var all = new GameObject("BakeOnly");
            all.transform.SetParent(root, false);
            foreach (var box in root.GetComponentsInChildren<BoxCollider>())
            {
                if (box.name != "Bridge" || !box.enabled) continue;
                var b = box.bounds;
                var plate = new GameObject("BakeBridge").AddComponent<BoxCollider>();
                plate.transform.SetParent(all.transform, false);
                plate.transform.position = b.center;
                plate.size = b.size + new Vector3(0.4f, 0f, 0.4f);
            }
            return all;
        }

        private void ApplyRequired()
        {
            if (Transmitter.Instance != null) Transmitter.Instance.RequiredWatts = Mathf.Max(100, Required.Value);
        }

        // Lamps take their room's light colour; cameras their room's floor area, their number and its name.
        public void Configure(MapPlaced placed)
        {
            if (placed == null || Plan == null || Built == null) return;
            var position = placed.transform.position;
            if (placed.TryGetComponent<PowerLamp>(out var lamp))
            {
                var room = Plan.RoomAt(position);
                if (room != null && lamp.Bulb != null && Plan.Theme != null)
                {
                    lamp.Bulb.color = room.LampTint ?? Plan.Theme.LampFor(room.Area, room.Corridor);
                    // the light sits 2 m over the floor in a 4 m room, 2.55 m flush under a 3 m ceiling: the
                    // inverse square law asks for (2.55 / 2)^2 = 1.63x to light the floor as before
                    lamp.SetBrightness(room.Height < MapBuilder.LowRoom ? LowRoomLampBoost : 1f);
                    MapDecor.DressLamp(Library, Plan, room, lamp.Fixture, lamp.Glass);
                }
            }
            if (placed.TryGetComponent<CctvCamera>(out var cam))
            {
                NetSpawn best = null;
                var bestD = float.MaxValue;
                foreach (var s in Built.Spawns)
                {
                    if (s.Kind != SpawnKind.Cctv) continue;
                    var d = (s.Position - position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best == null || bestD > 1f) return;
                var room = Plan.Rooms[best.Room];
                var roomName = room.Recipe != null && !string.IsNullOrEmpty(room.Recipe.NameKey) ? GameText.Get(room.Recipe.NameKey) : GameText.Get(MapAreaNames.Key(room.Area));
                cam.Configure(best.Order, GameText.Format("cctv.camNamed", best.Order, roomName), best.DefaultYaw,
                    new Vector3(room.Rect.xMin, room.Floor, room.Rect.yMin), new Vector3(room.Rect.xMax, room.Floor, room.Rect.yMax));
            }
        }
    }
}
