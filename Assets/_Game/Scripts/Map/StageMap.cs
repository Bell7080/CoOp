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
    // the difficulty follows the stage number (1..5). Those three values are replicated; every peer lays the
    // same map out (MapGenerator) and builds its walls, floors, holes, structures and furniture locally
    // (MapBuilder), then bakes the NavMesh over it and the crashed ship. Only the host spawns the networked
    // things (appliances, lamps, CCTV, swing doors, wardrobes, the supply station, the crank, creatures).
    // The dev quick restart re-spawns this scene object, which draws a new map.
    public sealed class StageMap : NetworkBehaviour
    {
        public static StageMap Instance { get; private set; }

        // What the next map is (dev tools: next level, another country). Null country = random.
        public static int NextLevel = 1;
        public static MapCountry? NextCountry;
        public const float LowRoomLampBoost = 1.63f;

        public MapLibrary Library;
        public NavMeshSurface Surface;      // on the scene's map root (the ship): baked again with the new map
        public Transform CeilingRoot;

        public readonly NetworkVariable<int> Seed = new(0);
        public readonly NetworkVariable<MapCountry> Country = new(MapCountry.Korea);
        public readonly NetworkVariable<int> Difficulty = new(1);
        public readonly NetworkVariable<int> Required = new(2500);
        public readonly NetworkVariable<int> Generation = new(0);   // last: it tells clients the rest is in

        public MapPlan Plan { get; private set; }
        public MapBuild Built { get; private set; }
        public int BuiltGeneration { get; private set; } = -1;
        public float BuiltAt { get; private set; } = -100f;

        public static event System.Action Rebuilt;

        private readonly List<NetworkObject> spawned = new();
        private readonly List<GameObject> serverOnly = new();

        private void Awake() => Instance = this;

        // Swing doors and wardrobes take the door model of the stage's country (MapCountry order = style index).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookDoorStyle() =>
            SwingDoor.CurrentStyle = () => Instance != null && Instance.IsSpawned ? (int)Instance.Country.Value : -1;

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
            ApplyRequired();
        }

        public override void OnNetworkDespawn()
        {
            Required.OnValueChanged -= OnRequired;
            Generation.OnValueChanged -= OnGeneration;
            if (IsServer) ServerDespawnAll();
            Clear(true);
        }

        private void OnGeneration(int previous, int current) => BuildLocal();
        private void OnRequired(int previous, int current) => ApplyRequired();

        public string DisplayName => GameText.Format("map.banner", GameText.Get("map.country." + Country.Value), Difficulty.Value);

        // ---------- host ----------

        // A fresh map: new seed, the chosen (or a random) country, the difficulty of the current stage.
        public void ServerNewMap()
        {
            if (!IsServer) return;
            ServerDespawnAll();
            var random = new System.Random(System.Environment.TickCount ^ GetHashCode());
            Seed.Value = random.Next(1, int.MaxValue);
            Country.Value = NextCountry ?? (MapCountry)random.Next(4);
            NextCountry = null;
            Difficulty.Value = Mathf.Clamp(NextLevel, 1, 5);
            BuildLocal();
            ServerSpawnAll();
            Required.Value = Built != null ? Built.RequiredWatts : 2500;
            ApplyRequired();
            Generation.Value++;
            Debug.Log($"[ElecMole] Map: {Country.Value} level {Difficulty.Value} seed {Seed.Value}, {Plan?.Rooms.Count} rooms, {spawned.Count} networked objects, {Built?.TotalWatts} W on the map, {Required.Value} W required");
        }

        private void ServerSpawnAll()
        {
            if (Built == null) return;
            foreach (var s in Built.Spawns)
            {
                if (s.Prefab == null) continue;
                switch (s.Kind)
                {
                    case SpawnKind.Creature:
                    case SpawnKind.DisguisedCreature:
                        SpawnCreature(s);
                        break;
                    default:
                        Spawn(s.Prefab, s.Position, s.Rotation, s.StartsOff);
                        break;
                }
            }
        }

        // startsOff: an out lamp, spawned empty; a player pumps power into it with the nose (right button).
        private NetworkObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, bool startsOff = false)
        {
            var go = Instantiate(prefab, position, rotation);
            if (startsOff && go.TryGetComponent<InstalledDevice>(out var device)) device.StartsOn = false;
            var no = go.GetComponent<NetworkObject>();
            if (no == null) { Destroy(go); return null; }
            no.Spawn(true);
            spawned.Add(no);
            return no;
        }

        private void SpawnCreature(NetSpawn s)
        {
            var position = s.Position;
            if (s.Kind == SpawnKind.Creature && NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas)) position = hit.position;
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
        }

        private void ServerDespawnAll()
        {
            foreach (var no in spawned)
                if (no != null && no.IsSpawned) no.Despawn(true);
            spawned.Clear();
            foreach (var go in serverOnly) if (go != null) Destroy(go);
            serverOnly.Clear();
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
            Plan = MapGenerator.Plan(Library, Seed.Value, Country.Value, Difficulty.Value);
            var parent = Surface != null ? Surface.transform : transform;
            Built = MapBuilder.Build(Library, Plan, parent, CeilingRoot != null ? CeilingRoot : transform);
            MapSurfaces.Apply(Built); // PBR walls / floors / ceilings (before the NavMesh bake below)
            BuiltGeneration = Generation.Value;
            BuiltAt = Time.time;
            Physics.SyncTransforms();
            if (Surface != null) Surface.BuildNavMesh();
            MapDecor.Dress(Library, Plan, Built); // only for the eyes: after the bake, while the openable furniture still stands
            // openable furniture: baked like any piece, then handed over to the networked copies the host spawns
            foreach (var go in Built.LocalOpenables) if (go != null) DestroyImmediate(go);
            Built.LocalOpenables.Clear();
            if (StageDirector.Instance != null) StageDirector.Instance.SetEmergencyLights(Built.Emergency.ToArray());
            foreach (var placed in MapPlaced.All) Configure(placed);
            Rebuilt?.Invoke();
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
                    lamp.Bulb.color = Plan.Theme.LampFor(room.Area, room.Corridor);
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
                    new Vector3(room.Rect.xMin, 0f, room.Rect.yMin), new Vector3(room.Rect.xMax, 0f, room.Rect.yMax));
            }
        }
    }
}
