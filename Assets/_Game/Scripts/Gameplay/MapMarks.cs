using System.Collections.Generic;
using CoOpHorror.Map;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum MarkKind : byte { Watcher, Danger, Appliance, Meet }

    // Marks the team shares on the Tab map (PlayerMapView draws them). Local copies: whoever makes one tells
    // everyone through an RPC of the thing it was made with, and each peer keeps them until they run out.
    public static class MapMarks
    {
        public const float WatcherSeconds = 20f;   // pointed out over the CCTV
        public const int WatcherMost = 3;

        public sealed class Mark
        {
            public MarkKind Kind;
            public Vector3 Position;
            public ulong Owner;
            public float Until;
        }

        public static readonly List<Mark> All = new();
        public static int Version { get; private set; }

        static MapMarks() => StageMap.Rebuilt += Clear;

        public static void Clear()
        {
            All.Clear();
            Version++;
        }

        public static void AddWatcher(Vector3 at, ulong owner)
        {
            Expire();
            var mine = All.FindAll(m => m.Kind == MarkKind.Watcher);
            if (mine.Count >= WatcherMost) All.Remove(mine[0]);
            All.Add(new Mark { Kind = MarkKind.Watcher, Position = at, Owner = owner, Until = Time.time + WatcherSeconds });
            Version++;
        }

        public static void Expire()
        {
            if (All.RemoveAll(m => Time.time >= m.Until) > 0) Version++;
        }
    }
}
