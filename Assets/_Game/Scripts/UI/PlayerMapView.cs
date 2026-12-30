using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // The player's own map, held up with Tab (2026-12-11, 우성: the CCTV minimap moved to the player, like
    // R.E.P.O.'s handheld green CRT map; then "only what I found, minimal"; then "more analog: the camcorder
    // look on the monitor, corridors as corridors, rooms spaced apart, only rooms you can walk in and out of").
    // Drawn from the stage's MapPlan, which every peer builds from the same seed, but only what this player found:
    // - rooms they walked into, as the outline of the floor you can walk on (a corridor is just its strip, the
    //   filled-in mass around it is left out), pulled in from the walls so rooms stand apart, joined by short
    //   passages through their doorways; the room they stand in is filled;
    // - a "?" just past each doorway that leads somewhere they have not been yet;
    // - appliances they aimed at (the yellow outline lit up on them);
    // - the ship, always, in cyan (the way out).
    // Only rooms with a doorway are drawn (nothing you cannot get into). The map turns around the player, who sits
    // in the middle facing up. On a deck of a tall hall it shows the 2nd floor by itself.
    // The map is drawn into a render texture and shown through CoOp/MapCamcorder on a plastic handheld monitor.
    // What one player has seen is never sent to anyone; only the marks they click on it are (PlayerMapView.Marks).
    public sealed partial class PlayerMapView : MonoBehaviour
    {
        private const int ScreenWidth = 640, ScreenHeight = 480;
        private const float PixelsPerMeter = 12f;
        private const float LineWidth = 3f;
        private const float Grid = 0.25f;          // outline resolution (m)
        private const float RoomGap = 1f;          // each room is drawn this far in from its walls
        private const float CorridorGap = 0.25f;   // corridors less, or nothing would be left of them
        private const float PassageWidth = 1.2f;   // the drawn passage through a doorway (narrower than the doorway)
        private const float UpperFloorFeet = 2f;   // feet this high over the map floor: up on a deck (2F)
        private const float FeetBelowRoot = 1f;    // FirstPersonController keeps the feet at root Y - 1
        private const float UnknownPast = 2f;      // a "?" this far past a doorway into the unknown
        private const int MapLayer = 5;            // UI: the map canvas is drawn by its own camera only

        private static readonly Color ScreenBack = new(0.01f, 0.04f, 0.02f, 1f);
        private static readonly Color Line = new(0.35f, 1f, 0.5f, 0.95f);
        private static readonly Color Bright = new(0.65f, 1f, 0.72f, 1f);
        private static readonly Color TextColor = new(0.45f, 1f, 0.58f, 0.9f);
        private static readonly Color ShipLine = new(0.3f, 0.85f, 1f, 0.95f);

        private static PlayerMapView instance;

        private sealed class Group
        {
            public GameObject Root;
            public readonly List<Image> Fills = new();
            public readonly List<Image> Edges = new();
        }

        // A "?" past a doorway: shown while `From` is known and `To` is not.
        private sealed class Unknown
        {
            public Text Text;
            public int From, To;          // rooms (floor 1) or the hall and its deck key (floor 2)
            public bool Deck;
        }

        private struct Opening
        {
            public float Line, Along, Width;
            public bool AlongZ;
        }

        private Canvas canvas, mapCanvas;
        private Camera mapCamera;
        private RenderTexture texture;
        private RectTransform turn, map;
        private Image me;
        private Text north;
        private const int Sharp = 2;             // the map texture's pixels per canvas unit
        private readonly RectTransform[] floors = new RectTransform[2];
        private readonly Dictionary<int, Group> rooms = new();          // floor 1, by room index
        private readonly Dictionary<long, Group> decks = new();         // floor 2, room * 64 + deck
        private readonly Dictionary<int, Group> hallsAbove = new();     // floor 2: a hall's stairs, once the hall is known
        private readonly List<Unknown> unknowns = new();
        private Group ship;
        private readonly HashSet<int> visited = new();
        private readonly HashSet<long> visitedDecks = new();
        private readonly HashSet<Appliance> seen = new();
        private readonly Dictionary<Appliance, Image> icons = new();
        private readonly List<Image> mates = new();
        private readonly List<Image> marks = new();

        private MapPlan trackedPlan;
        private bool dirty = true, hasUpper, open, blocked;
        private int currentRoom = -1, currentDeck = -1, playerFloor, shownFloor;
        private bool inShip;

        private static Sprite arrow, diamond, white, rounded, circle, gridTile, ringSprite, coneSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("PlayerMapView");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerMapView>();
        }

        private void Awake()
        {
            instance = this;
            BuildFrame();
            SetShown(false);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (padTexture != null) { padTexture.Release(); Destroy(padTexture); }
        }

        private void SetShown(bool shown)
        {
            canvas.enabled = shown;
            mapCanvas.enabled = shown;
            mapCamera.enabled = shown;
            padCamera.enabled = shown;
        }

        private void Update()
        {
            if (previewing) return;
            var stage = StageMap.Instance;
            var plan = stage != null ? stage.Plan : null;
            if (plan != trackedPlan)
            {
                // a new map (also the dev quick restart): nothing on it is known yet
                trackedPlan = plan;
                visited.Clear();
                visitedDecks.Clear();
                seen.Clear();
                dirty = true;
            }

            var health = PlayerHealth.Local;
            var alive = health != null && health.IsSpawned && !health.IsDead.Value;
            if (alive)
            {
                Track(plan, health.transform.position);
                MarkAimed();
            }

            // Held, not toggled. Not over the CCTV (Tab leaves it: that press must be let go first), not while
            // typing, not with the cursor freed for a menu.
            var k = Keyboard.current;
            var tab = (k != null && k.tabKey.isPressed) || AutomationOpen;
            if (CctvView.Viewing || FirstPersonController.ViewLocked) blocked = true;
            if (!tab) blocked = false;
            var hold = alive && tab && !blocked && (AutomationOpen || (Application.isFocused && FirstPersonController.CursorCaptured
                && !FirstPersonController.IsTyping()));
            if (hold != open)
            {
                open = hold;
                if (open)
                {
                    if (dirty) Rebuild(plan);
                    TintPaws();
                    ProtoAudio.Play(ProtoSound.Click, health.transform.position, 0.25f);
                }
            }
            // the pad swings up while held and back down after; it is drawn until it is all the way down
            var cam = Camera.main;
            if (!alive) raise = 0f;
            if (open || raise > 0f)
            {
                if (!shownNow) { shownNow = true; SetShown(true); hasLast = false; }
                if (dirty) Rebuild(plan);
                var yaw = cam != null ? cam.transform.eulerAngles.y : health.transform.eulerAngles.y;
                var pitch = cam != null ? cam.transform.eulerAngles.x : 0f;
                ResizePad(Screen.width, Screen.height);
                UpdatePad(open, health.transform.position, yaw, pitch, cam != null ? cam.fieldOfView : 75f);
                shownFloor = hasUpper ? playerFloor : 0;   // the page follows the player up and down, nothing to pick
                Refresh(health.transform.position, yaw);
            }
            if (shownNow && !open && raise <= 0f) { shownNow = false; SetShown(false); }
            UpdatePointer();
        }

        private bool shownNow;

        // ---------- development capture (Editor/_MapCapture.cs) ----------

        private bool previewing;

        // Draws the map for a plan without a running stage: the player at `at` facing `yaw`, these rooms walked
        // into, these appliance spots seen (true = drained), the monitor drawn by `target` instead of the screen.
        public static PlayerMapView Preview(MapPlan plan, Vector3 at, float yaw, IEnumerable<int> walked, IEnumerable<long> walkedDecks,
            IEnumerable<(Vector3 position, bool empty)> appliances, Camera target)
        {
            if (instance == null) new GameObject("PlayerMapView").AddComponent<PlayerMapView>();
            var view = instance;
            view.previewing = true;
            view.canvas.renderMode = RenderMode.ScreenSpaceCamera;
            view.canvas.worldCamera = target;
            view.canvas.planeDistance = 1f;
            view.SetShown(true);
            var size = target.targetTexture != null ? new Vector2Int(target.targetTexture.width, target.targetTexture.height) : new Vector2Int(Screen.width, Screen.height);
            view.ResizePad(size.x, size.y);
            view.raise = 1f;
            view.PosePad(1f, Vector2.zero, Vector2.zero);
            view.trackedPlan = plan;
            view.visited.Clear();
            view.visitedDecks.Clear();
            view.visited.UnionWith(walked);
            view.visitedDecks.UnionWith(walkedDecks);
            view.Rebuild(plan);
            view.Track(plan, at);
            view.shownFloor = view.hasUpper ? view.playerFloor : 0;
            foreach (var (position, empty) in appliances)
            {
                var icon = MakeImage("Appliance", view.floors[position.y - plan.FloorAt(position) > UpperFloorFeet ? 1 : 0], diamond);
                icon.rectTransform.sizeDelta = new Vector2(12f, 12f);
                icon.rectTransform.anchoredPosition = ToUi(position.x, position.z);
                icon.color = empty ? new Color(0.35f, 0.5f, 0.38f, 0.8f) : new Color(1f, 0.88f, 0.35f, 1f);
            }
            view.Refresh(at, yaw);
            return view;
        }

        // ---------- what this player knows ----------

        private void Track(MapPlan plan, Vector3 position)
        {
            var director = StageDirector.Instance;
            inShip = director != null && director.InShip(position);
            currentRoom = -1;
            currentDeck = -1;
            var feet = position.y - FeetBelowRoot - (plan != null ? plan.FloorAt(position) : 0f);   // over the floor of the room
            playerFloor = feet > UpperFloorFeet ? 1 : 0;
            if (plan == null || inShip) return;
            var room = plan.RoomAt(position);
            if (room == null) return;
            currentRoom = room.Index;
            visited.Add(room.Index);
            if (playerFloor == 0) return;
            var at = new Vector2(position.x, position.z);
            for (var i = 0; i < room.Decks.Count; i++)
            {
                if (!room.Decks[i].Rect.Contains(at)) continue;
                currentDeck = i;
                visitedDecks.Add(DeckKey(room.Index, i));
                break;
            }
        }

        // An appliance goes on the map once the player has aimed at it and its yellow outline lit up
        // (ItemFeedback.UpdateHalo: the aimed target, not over the CCTV, not drained) (2026-12-11, 우성).
        private void MarkAimed()
        {
            var me = PlayerInteractor.Local;
            if (me == null || CctvView.Viewing) return;
            if (me.Target is Appliance app && app.IsSpawned && !app.IsGone && !app.IsEmpty) seen.Add(app);
        }

        // Up on a deck: that high over the floor of the room it is in.
        private bool OnUpper(Vector3 p) => p.y - (trackedPlan != null ? trackedPlan.FloorAt(p) : 0f) > UpperFloorFeet;

        private static long DeckKey(int room, int deck) => (long)room * 64 + deck;

        // ---------- drawing ----------

        private void Refresh(Vector3 position, float yaw)
        {
            for (var f = 0; f < 2; f++) floors[f].gameObject.SetActive(f == shownFloor);
            var pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f);

            // the map turns so the player faces up, and slides so they sit in the middle
            turn.localRotation = Quaternion.Euler(0f, 0f, yaw);
            var northAt = Quaternion.Euler(0f, 0f, yaw) * Vector2.up;
            var toRim = Mathf.Min((ScreenWidth / 2f - 26f) / Mathf.Max(Mathf.Abs(northAt.x), 0.001f), (ScreenHeight / 2f - 26f) / Mathf.Max(Mathf.Abs(northAt.y), 0.001f));
            north.rectTransform.anchoredPosition = northAt * toRim;
            map.anchoredPosition = -ToUi(position.x, position.z);
            var upright = Quaternion.Euler(0f, 0f, -yaw);

            if (ship != null) Paint(ship, inShip ? 2 : 1, pulse, true);
            foreach (var pair in rooms)
            {
                var known = visited.Contains(pair.Key);
                pair.Value.Root.SetActive(known);
                if (known) Paint(pair.Value, !inShip && pair.Key == currentRoom && playerFloor == 0 ? 2 : 1, pulse, false);
            }
            foreach (var pair in decks)
            {
                var known = visitedDecks.Contains(pair.Key);
                pair.Value.Root.SetActive(known);
                var room = (int)(pair.Key / 64);
                var deck = (int)(pair.Key % 64);
                if (known) Paint(pair.Value, room == currentRoom && deck == currentDeck ? 2 : 1, pulse, false);
            }
            foreach (var pair in hallsAbove) pair.Value.Root.SetActive(visited.Contains(pair.Key));
            foreach (var u in unknowns)
            {
                var fromKnown = u.From < 0 || visited.Contains(u.From);
                var show = fromKnown && (u.Deck ? !visitedDecks.Contains(u.To) : !visited.Contains(u.To));
                u.Text.enabled = show;
                if (show) u.Text.rectTransform.localRotation = upright;
            }

            // seen appliances
            foreach (var app in seen)
            {
                if (app == null || !app.IsSpawned) continue;
                if (!icons.TryGetValue(app, out var icon) || icon == null)
                {
                    var floor = OnUpper(app.transform.position) ? 1 : 0;
                    icon = MakeImage("Appliance", floors[floor], diamond);
                    icon.rectTransform.sizeDelta = new Vector2(12f, 12f);
                    icon.rectTransform.anchoredPosition = ToUi(app.transform.position.x, app.transform.position.z);
                    icons[app] = icon;
                }
                icon.color = app.IsEmpty ? new Color(0.35f, 0.5f, 0.38f, 0.8f) : new Color(1f, 0.88f, 0.35f, 0.75f + 0.25f * pulse);
            }

            // teammates (radio antenna, shop): where each one is right now, green alive, red down (at the body)
            var used = 0;
            if (PlayerItems.Local != null && PlayerItems.Local.PerkLevel(Perk.Antenna) > 0)
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p == PlayerHealth.Local) continue;
                    var dead = p.IsDead.Value;
                    var at = dead && p.Body != null ? p.Body.transform.position : p.transform.position;
                    var floor = OnUpper(at) ? 1 : 0;
                    while (mates.Count <= used) mates.Add(MakeImage("Teammate", floors[0], circle));
                    var dot = mates[used++];
                    if (dot.rectTransform.parent != floors[floor]) dot.rectTransform.SetParent(floors[floor], false);
                    dot.gameObject.SetActive(true);
                    dot.rectTransform.SetAsLastSibling();
                    dot.rectTransform.sizeDelta = dead ? new Vector2(13f, 13f) : new Vector2(15f, 15f);
                    dot.rectTransform.anchoredPosition = ToUi(at.x, at.z);
                    dot.color = dead ? new Color(1f, 0.25f, 0.2f, 0.6f + 0.4f * pulse) : new Color(0.35f, 1f, 0.5f, 0.85f + 0.15f * pulse);
                }
            for (var i = used; i < mates.Count; i++) if (mates[i] != null) mates[i].gameObject.SetActive(false);

            // spots the watcher at the ship pointed out over the CCTV
            MapMarks.Expire();
            var drawn = 0;
            foreach (var mark in MapMarks.All)
            {
                var floor = OnUpper(mark.Position + Vector3.up * 0.6f) ? 1 : 0;
                while (marks.Count <= drawn) marks.Add(MakeImage("Mark", floors[0], circle));
                var icon = marks[drawn++];
                if (icon.rectTransform.parent != floors[floor]) icon.rectTransform.SetParent(floors[floor], false);
                icon.gameObject.SetActive(true);
                icon.rectTransform.SetAsLastSibling();
                icon.rectTransform.sizeDelta = Vector2.one * (15f + 5f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f));
                icon.rectTransform.anchoredPosition = ToUi(mark.Position.x, mark.Position.z);
                icon.color = new Color(0.3f, 0.85f, 1f, (0.6f + 0.4f * pulse) * Mathf.Clamp01((mark.Until - Time.time) / 2f));
            }
            for (var i = drawn; i < marks.Count; i++) if (marks[i] != null) marks[i].gameObject.SetActive(false);

            DrawTeamMarks(upright, pulse);

            me.color = playerFloor == shownFloor ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            SetLed(new Color(1f, 0.15f, 0.1f, Mathf.PingPong(Time.unscaledTime * 1.5f, 1f) > 0.5f ? 1f : 0.35f));
        }

        // state: 1 been there, 2 standing in it now
        private static void Paint(Group view, int state, float pulse, bool shipColors)
        {
            Color fill, edge;
            if (shipColors)
            {
                fill = new Color(0.25f, 0.8f, 1f, state == 2 ? 0.55f * pulse : 0.3f);
                edge = ShipLine;
            }
            else
            {
                fill = state == 2 ? new Color(0.3f, 1f, 0.45f, 0.4f * pulse) : new Color(0.3f, 1f, 0.45f, 0.022f);
                edge = state == 2 ? Bright : Line;
            }
            foreach (var image in view.Fills) image.color = fill;
            foreach (var image in view.Edges) image.color = edge;
        }

        private static Vector2 ToUi(float x, float z) => new(x * PixelsPerMeter, z * PixelsPerMeter);

        private void Rebuild(MapPlan plan)
        {
            dirty = false;
            rooms.Clear();
            decks.Clear();
            hallsAbove.Clear();
            unknowns.Clear();
            icons.Clear();
            mates.Clear();
            marks.Clear();
            teamMarks.Clear();
            ship = null;
            for (var f = 0; f < 2; f++)
            {
                if (floors[f] != null) Destroy(floors[f].gameObject);
                floors[f] = MakeRect(f == 0 ? "Floor1" : "Floor2", map);
            }

            var director = StageDirector.Instance;
            var shipRect = director != null
                ? Rect.MinMaxRect(director.ShipMin.x, director.ShipMin.z, director.ShipMax.x, director.ShipMax.z)
                : new Rect(MapPlan.ShipDoor.x - 8f, MapPlan.ShipDoor.z - 4f, 8f, 8f);
            ship = NewGroup(floors[0], "Ship");
            var shipDoors = new List<Opening>();
            if (plan != null) foreach (var door in plan.Doors) if (door.B < 0) shipDoors.Add(OpeningOf(door));
            DrawArea(ship, shipRect, null, null, null, null, shipDoors, RoomGap);

            hasUpper = false;
            if (plan == null) return;
            foreach (var room in plan.Rooms)
            {
                if (room.DoorIds.Count == 0) continue;   // nothing you can walk into
                DrawRoom(plan, room);
            }

            // a "?" on the far side of every doorway, for when only one side is known
            foreach (var door in plan.Doors)
            {
                if (door.A < 0 || door.B < 0) continue;
                AddUnknown(floors[0], door.Mid + door.Into(plan.Rooms[door.B]) * UnknownPast, door.A, door.B, false);
                AddUnknown(floors[0], door.Mid + door.Into(plan.Rooms[door.A]) * UnknownPast, door.B, door.A, false);
            }
            // the first room off the ship: its doorway is in sight from the start
            foreach (var door in plan.Doors)
                if (door.B < 0 && door.A >= 0) AddUnknown(floors[0], door.Mid + door.Into(plan.Rooms[door.A]) * UnknownPast, -1, door.A, false);

            // 2nd floor: the decks of each tall hall, and its stairs once the hall is known
            foreach (var room in plan.Rooms)
            {
                if (room.Decks.Count == 0 || room.DoorIds.Count == 0) continue;
                hasUpper = true;
                var stairs = NewGroup(floors[1], "Stairs");
                foreach (var ramp in room.Ramps) Ramp(stairs.Root, ramp, 0.7f);
                hallsAbove[room.Index] = stairs;
                for (var i = 0; i < room.Decks.Count; i++)
                {
                    var view = NewGroup(floors[1], "Deck");
                    DrawArea(view, room.Decks[i].Rect, null, null, null, null, null, 0f);
                    decks[DeckKey(room.Index, i)] = view;
                    var c = room.Decks[i].Rect.center;
                    AddUnknown(floors[1], new Vector3(c.x, 0f, c.y), room.Index, DeckKey(room.Index, i), true);
                }
            }
        }

        private static Opening OpeningOf(PlanDoor door) => new()
        {
            AlongZ = door.AlongZ,
            Line = door.AlongZ ? door.Mid.x : door.Mid.z,
            Along = door.AlongZ ? door.Mid.z : door.Mid.x,
            Width = Mathf.Min(door.Width, PassageWidth),
        };

        private void DrawRoom(MapPlan plan, PlanRoom room)
        {
            var view = NewGroup(floors[0], "Room" + room.Index);
            // side rooms are rooms of their own: cut them out of the room they open from
            var carved = new List<Rect>();
            foreach (var other in plan.Rooms) if (other.Parent == room.Index) carved.Add(other.Rect);
            var openings = new List<Opening>();
            foreach (var id in room.DoorIds) openings.Add(OpeningOf(plan.Doors[id]));
            foreach (var door in plan.Doors)
                if ((door.A == room.Index || door.B == room.Index) && !room.DoorIds.Contains(door.Id)) openings.Add(OpeningOf(door));
            DrawArea(view, room.Rect, room.Cores.Count > 0 ? new List<Rect>(room.Cores) : room.Solids, carved, room.Holes, room.Bridges, openings, room.Corridor ? CorridorGap : RoomGap);
            foreach (var ramp in room.Ramps) Ramp(view.Root, ramp, 0.45f);
            if (room.Slope is { } slope) Ramp(view.Root, slope, 0.45f);
            rooms[room.Index] = view;
        }

        // The floor you can walk on in `area`: minus the filled-in mass and carved-out side rooms, pulled in by
        // `gap` from every wall except straight through a doorway (a short passage out to the wall line, where the
        // room next door's passage meets it), minus pits (bridges stay). Drawn as its outline plus fill strips.
        private static void DrawArea(Group view, Rect area, List<Rect> solids, List<Rect> carved, List<Rect> holes, List<Rect> bridges,
            List<Opening> openings, float gap)
        {
            var pad = gap + Grid * 3f;
            var x0 = area.xMin - pad;
            var z0 = area.yMin - pad;
            var nx = Mathf.CeilToInt((area.width + pad * 2f) / Grid);
            var nz = Mathf.CeilToInt((area.height + pad * 2f) / Grid);
            var baseMask = new bool[nx, nz];
            for (var i = 0; i < nx; i++)
                for (var j = 0; j < nz; j++)
                {
                    var p = new Vector2(x0 + (i + 0.5f) * Grid, z0 + (j + 0.5f) * Grid);
                    if (!area.Contains(p)) continue;
                    var ok = true;
                    if (solids != null) foreach (var r in solids) if (r.Contains(p)) { ok = false; break; }
                    if (ok && carved != null) foreach (var r in carved) if (r.Contains(p)) { ok = false; break; }
                    baseMask[i, j] = ok;
                }

            // pull in from the walls: chessboard distance to the nearest cell that is not floor
            var steps = Mathf.RoundToInt(gap / Grid);
            var walk = (bool[,])baseMask.Clone();
            for (var s = 0; s < steps; s++)
            {
                var next = (bool[,])walk.Clone();
                for (var i = 0; i < nx; i++)
                    for (var j = 0; j < nz; j++)
                    {
                        if (!walk[i, j]) continue;
                        for (var di = -1; di <= 1 && next[i, j]; di++)
                            for (var dj = -1; dj <= 1; dj++)
                            {
                                var a = i + di;
                                var b = j + dj;
                                if (a < 0 || b < 0 || a >= nx || b >= nz || !walk[a, b]) { next[i, j] = false; break; }
                            }
                    }
                walk = next;
            }

            // doorway passages: floor cells in front of a doorway stay, and the wall line itself is left open
            var open = new bool[nx, nz];
            if (openings != null)
                for (var i = 0; i < nx; i++)
                    for (var j = 0; j < nz; j++)
                    {
                        var p = new Vector2(x0 + (i + 0.5f) * Grid, z0 + (j + 0.5f) * Grid);
                        foreach (var o in openings)
                        {
                            var line = o.AlongZ ? p.x : p.y;
                            var along = o.AlongZ ? p.y : p.x;
                            if (Mathf.Abs(along - o.Along) > o.Width / 2f || Mathf.Abs(line - o.Line) > gap + Grid * 2f) continue;
                            if (baseMask[i, j]) walk[i, j] = true;
                            else open[i, j] = true;
                            break;
                        }
                    }

            // pits are not floor (their bridges are)
            if (holes != null)
                for (var i = 0; i < nx; i++)
                    for (var j = 0; j < nz; j++)
                    {
                        if (!walk[i, j]) continue;
                        var p = new Vector2(x0 + (i + 0.5f) * Grid, z0 + (j + 0.5f) * Grid);
                        var inHole = false;
                        foreach (var h in holes) if (h.Contains(p)) { inHole = true; break; }
                        if (!inHole) continue;
                        var onBridge = false;
                        if (bridges != null) foreach (var b in bridges) if (b.Contains(p)) { onBridge = true; break; }
                        if (!onBridge) walk[i, j] = false;
                    }

            var root = (RectTransform)view.Root.transform;
            bool Walk(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && walk[i, j];
            bool Open(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && open[i, j];

            // fill: horizontal runs of floor, merged with identical runs above them
            var runs = new Dictionary<(int start, int end), int>();   // run -> row it started on
            for (var j = 0; j <= nz; j++)
            {
                var rowRuns = new HashSet<(int, int)>();
                if (j < nz)
                    for (var i = 0; i < nx; i++)
                    {
                        if (!walk[i, j]) continue;
                        var s = i;
                        while (i + 1 < nx && walk[i + 1, j]) i++;
                        rowRuns.Add((s, i));
                    }
                var ended = new List<(int, int)>();
                foreach (var pair in runs) if (!rowRuns.Contains(pair.Key)) ended.Add(pair.Key);
                foreach (var run in ended)
                {
                    var from = runs[run];
                    var r = Rect.MinMaxRect(x0 + run.Item1 * Grid, z0 + from * Grid, x0 + (run.Item2 + 1) * Grid, z0 + j * Grid);
                    view.Fills.Add(Box(root, r));
                    runs.Remove(run);
                }
                foreach (var run in rowRuns) if (!runs.ContainsKey(run)) runs[run] = j;
            }

            // outline: every cell side between floor and not-floor (unless it is a doorway), merged into lines
            for (var j = 0; j <= nz; j++)
            {
                var start = -1;
                for (var i = 0; i <= nx; i++)
                {
                    var edge = i < nx && Walk(i, j) != Walk(i, j - 1)
                        && !(Walk(i, j) ? Open(i, j - 1) : Open(i, j));
                    if (edge && start < 0) start = i;
                    if (!edge && start >= 0)
                    {
                        Segment(root, x0 + start * Grid, x0 + i * Grid, z0 + j * Grid, false, view.Edges, LineWidth);
                        start = -1;
                    }
                }
            }
            for (var i = 0; i <= nx; i++)
            {
                var start = -1;
                for (var j = 0; j <= nz; j++)
                {
                    var edge = j < nz && Walk(i, j) != Walk(i - 1, j)
                        && !(Walk(i, j) ? Open(i - 1, j) : Open(i, j));
                    if (edge && start < 0) start = j;
                    if (!edge && start >= 0)
                    {
                        Segment(root, z0 + start * Grid, z0 + j * Grid, x0 + i * Grid, true, view.Edges, LineWidth);
                        start = -1;
                    }
                }
            }
        }

        private void AddUnknown(RectTransform parent, Vector3 at, int from, long to, bool deck)
        {
            var text = MakeText("Unknown", parent, 26, TextAnchor.MiddleCenter);
            text.text = GameText.Get("map.unknown");
            text.rectTransform.anchoredPosition = ToUi(at.x, at.z);
            text.rectTransform.sizeDelta = new Vector2(30f, 30f);
            text.enabled = false;
            unknowns.Add(new Unknown { Text = text, From = from, To = (int)to, Deck = deck });
        }

        private static Group NewGroup(RectTransform parent, string name)
        {
            var root = MakeRect(name, parent);
            return new Group { Root = root.gameObject };
        }

        private static void Segment(RectTransform parent, float a, float b, float at, bool alongZ, List<Image> into, float width)
        {
            var image = MakeImage("Wall", parent, white);
            var rect = image.rectTransform;
            var length = (b - a) * PixelsPerMeter + width;
            var middle = (a + b) / 2f;
            rect.anchoredPosition = alongZ ? ToUi(at, middle) : ToUi(middle, at);
            rect.sizeDelta = alongZ ? new Vector2(width, length) : new Vector2(length, width);
            into.Add(image);
        }

        // Stairs: the ramp's outline and a few treads across it.
        private static void Ramp(GameObject parent, PlanRamp ramp, float alpha)
        {
            var p = (RectTransform)parent.transform;
            var color = new Color(0.4f, 1f, 0.55f, alpha);
            var rect = MapGenerator.RampRect(ramp);
            var lines = new List<Image>();
            Segment(p, rect.xMin, rect.xMax, rect.yMin, false, lines, 1.5f);
            Segment(p, rect.xMin, rect.xMax, rect.yMax, false, lines, 1.5f);
            Segment(p, rect.yMin, rect.yMax, rect.xMin, true, lines, 1.5f);
            Segment(p, rect.yMin, rect.yMax, rect.xMax, true, lines, 1.5f);
            var alongZ = Mathf.Abs(ramp.Direction.z) > 0.5f;
            const int treads = 6;
            for (var i = 1; i < treads; i++)
            {
                var at = ramp.Bottom + ramp.Direction * (ramp.Length * i / treads);
                if (alongZ) Segment(p, rect.xMin, rect.xMax, at.z, false, lines, 1.5f);
                else Segment(p, rect.yMin, rect.yMax, at.x, true, lines, 1.5f);
            }
            foreach (var image in lines) image.color = color;
        }

        private static Image Box(RectTransform parent, Rect r)
        {
            var image = MakeImage("Area", parent, white);
            image.rectTransform.anchoredPosition = ToUi(r.center.x, r.center.y);
            image.rectTransform.sizeDelta = new Vector2(r.width * PixelsPerMeter, r.height * PixelsPerMeter);
            image.color = Color.clear;
            image.rectTransform.SetAsFirstSibling();   // under the outline
            return image;
        }

        // ---------- frame ----------

        // The map itself is a canvas drawn by its own camera into a texture; that texture is the screen of the
        // handheld pad (PlayerMapView.Pad.cs), shown through the camcorder shader.
        private void BuildFrame()
        {
            MakeSprites();

            // drawn at twice the canvas size, smoothed, so turned lines and small writing stay clean on the pad
            texture = new RenderTexture(ScreenWidth * Sharp, ScreenHeight * Sharp, 0, RenderTextureFormat.ARGB32) { name = "PlayerMap", filterMode = FilterMode.Bilinear, antiAliasing = 4 };
            var camGo = new GameObject("PlayerMapCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(0f, -5000f, 0f);
            mapCamera = camGo.AddComponent<Camera>();
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = ScreenBack;
            mapCamera.cullingMask = 1 << MapLayer;
            mapCamera.orthographic = true;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = 10f;
            mapCamera.depth = -50f;
            mapCamera.targetTexture = texture;
            var data = mapCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            // the plain renderer (no PS1 screen pass, no SSAO), as the CCTV feeds use
            if (UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.rendererDataList.Length > CctvView.CctvRendererIndex)
                data.SetRenderer(CctvView.CctvRendererIndex);

            var mapGo = new GameObject("PlayerMapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            mapGo.layer = MapLayer;
            mapGo.transform.SetParent(transform, false);
            mapCanvas = mapGo.GetComponent<Canvas>();
            mapCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            mapCanvas.worldCamera = mapCamera;
            mapCanvas.planeDistance = 1f;
            var mapScaler = mapGo.GetComponent<CanvasScaler>();
            mapScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            mapScaler.scaleFactor = Sharp;
            var screen = (RectTransform)mapGo.transform;
            turn = MakeRect("Turn", screen);
            map = MakeRect("Map", turn);
            // a faint survey grid in the building's own 5 m cells, turning with the map
            var grid = MakeImage("Grid", map, gridTile);
            grid.type = Image.Type.Tiled;
            grid.rectTransform.sizeDelta = new Vector2(6000f, 6000f);
            grid.color = new Color(0.35f, 1f, 0.5f, 0.035f);
            // range rings round the player (10 m and 20 m), still
            foreach (var metres in new[] { 10f, 20f })
            {
                var ring = MakeImage("Range", screen, ringSprite);
                ring.rectTransform.sizeDelta = Vector2.one * metres * 2f * PixelsPerMeter;
                ring.color = new Color(0.35f, 1f, 0.5f, 0.05f);
            }
            // what the player looks at: a soft wedge ahead of the arrow
            var cone = MakeImage("Sight", screen, coneSprite);
            cone.rectTransform.pivot = new Vector2(0.5f, 0f);
            cone.rectTransform.sizeDelta = new Vector2(150f, 110f);
            cone.color = new Color(0.55f, 1f, 0.65f, 0.09f);
            var glow = MakeImage("Glow", screen, RadarDisplay.Ping);
            glow.rectTransform.sizeDelta = new Vector2(90f, 90f);
            glow.color = new Color(0.35f, 1f, 0.5f, 0.16f);
            me = MakeImage("Me", screen, arrow);
            me.rectTransform.sizeDelta = new Vector2(22f, 22f);
            // north, on the rim, going round as the player turns
            north = MakeText("North", screen, 26, TextAnchor.MiddleCenter);
            north.text = GameText.Get("map.north");
            north.rectTransform.sizeDelta = new Vector2(30f, 30f);
            BuildPointer(screen);
            SetLayer(mapGo.transform, MapLayer);

            BuildPad();
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        private static RectTransform MakeRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        private static Image MakeImage(string name, RectTransform parent, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Text MakeText(string name, RectTransform parent, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var text = go.GetComponent<Text>();
            text.font = GameText.UiFont;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = TextColor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void MakeSprites()
        {
            if (white == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color[16];
                for (var i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply(false, true);
                white = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            }
            if (rounded == null)
            {
                // a 64 px square with 24 px round corners, sliced so it stretches to any size
                const int size = 64;
                const float radius = 24f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius));
                        var dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius));
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f)));
                    }
                tex.Apply(false, true);
                rounded = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            }
            if (circle == null)
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - d)));
                    }
                tex.Apply(false, true);
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f);
            }
            if (arrow == null) arrow = Shape(32, (x, y) =>
            {
                // a plain triangle pointing up (where the player faces)
                var u = (x - 15.5f) / 15.5f;
                var v = (y - 15.5f) / 15.5f;
                return v < 0.9f && v > -0.8f && Mathf.Abs(u) < (0.9f - v) * 0.5f;
            });
            if (gridTile == null)
            {
                // one 5 m cell of the grid (60 canvas units): a line along its bottom and left
                var size = Mathf.RoundToInt(MapPlan.Cell * PixelsPerMeter);
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                        tex.SetPixel(x, y, x == 0 || y == 0 ? Color.white : Color.clear);
                tex.Apply(false, true);
                gridTile = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.zero, 100f, 0, SpriteMeshType.FullRect);
            }
            if (ringSprite == null)
            {
                const int size = 256;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1.6f - Mathf.Abs(d - (size / 2f - 2f)))));
                    }
                tex.Apply(false, true);
                ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f);
            }
            if (coneSprite == null)
            {
                // a 75 degree wedge from the bottom middle, fading out with distance
                const int w = 128, h = 96;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        var v = new Vector2(x + 0.5f - w / 2f, y + 0.5f);
                        var angle = Mathf.Abs(Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg);
                        var edge = Mathf.Clamp01((37.5f - angle) / 6f);
                        var fade = Mathf.Clamp01(1f - v.magnitude / h);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * fade * fade));
                    }
                tex.Apply(false, true);
                coneSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f));
            }
            if (diamond == null) diamond = Shape(16, (x, y) => Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f) < 7.5f);
        }

        private static Sprite Shape(int size, System.Func<int, int, bool> inside)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    tex.SetPixel(x, y, inside(x, y) ? Color.white : Color.clear);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f);
        }
    }
}
