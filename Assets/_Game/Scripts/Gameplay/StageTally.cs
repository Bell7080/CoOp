using System;
using System.Collections.Generic;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum TitleKind : byte { MostSucked, MostSent, Thief, Reviver, Abandoner, MostDeaths, Loudest, Coward }

    // One line of the results: who earned which title, and the number behind it. Replicated (late joiners too).
    public struct StageTitle : INetworkSerializable, IEquatable<StageTitle>
    {
        public TitleKind Kind;
        public ulong Player;   // OwnerClientId
        public int Value;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Kind);
            serializer.SerializeValue(ref Player);
            serializer.SerializeValue(ref Value);
        }

        public bool Equals(StageTitle other) => Kind == other.Kind && Player == other.Player && Value == other.Value;
        public override bool Equals(object obj) => obj is StageTitle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Player, Value);
    }

    // Host only: what each player did this stage. Read once, when the results are made.
    public static class StageTally
    {
        public const float CowardSeconds = 60f;   // less time than this aboard is nobody's title
        public const float LoudMetres = 50f;      // summed noise radius below this: nobody was loud

        public sealed class Counts
        {
            public float Sucked, Sent, Stolen, Noise, Aboard;
            public int Revives, Abandoned, Deaths;
        }

        private static readonly Dictionary<ulong, Counts> All = new();

        public static Counts Of(ulong player)
        {
            if (!All.TryGetValue(player, out var counts)) All[player] = counts = new Counts();
            return counts;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear() => All.Clear();

        // Titles nobody earned are left out. A tie goes to whoever has been in the room longer.
        public static List<StageTitle> Titles()
        {
            var titles = new List<StageTitle>();
            void Give(TitleKind kind, Func<Counts, float> of, float least)
            {
                ulong best = 0;
                var most = 0f;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || !All.TryGetValue(p.OwnerClientId, out var counts)) continue;
                    var value = of(counts);
                    if (value < least || value <= most) continue;
                    most = value;
                    best = p.OwnerClientId;
                }
                if (most > 0f) titles.Add(new StageTitle { Kind = kind, Player = best, Value = Mathf.RoundToInt(most) });
            }
            Give(TitleKind.MostSucked, c => c.Sucked, 1f);
            Give(TitleKind.MostSent, c => c.Sent, 1f);
            Give(TitleKind.Thief, c => c.Stolen, 1f);
            Give(TitleKind.Reviver, c => c.Revives, 1f);
            Give(TitleKind.Abandoner, c => c.Abandoned, 1f);
            Give(TitleKind.MostDeaths, c => c.Deaths, 1f);
            Give(TitleKind.Loudest, c => c.Noise, LoudMetres);
            Give(TitleKind.Coward, c => c.Aboard, CowardSeconds);
            return titles;
        }
    }
}
