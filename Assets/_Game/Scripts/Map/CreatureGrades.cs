using System.Collections.Generic;

namespace CoOpHorror.Map
{
    // Creatures come in three grades by size and power: 1 small (1000-1500 W), 2 medium (3000 W), 3 large (5000 W).
    // The strong ones stay few however many creatures a stage has (2026-12-24, 우성: three TV walkers at once made a stage unplayable).
    public static class CreatureGrades
    {
        public const string TvId = "tvwalker", FanId = "fancrawler", StripId = "powerstrip";
        public const string CameraId = "snapcamera", MicrowaveId = "microwavewalker", VacuumId = "vacuumbeast", ClockManId = "clockman";

        public static int Of(string id) => id switch
        {
            TvId or ClockManId => 3,
            FanId or StripId or MicrowaveId or VacuumId => 2,
            _ => 1,
        };

        // The creatures of a stage, by grade, and how many of them are there from the start (2026-12-30, 우성: so many of
        // each grade for every stage, the kinds drawn anew every time; spawning after R.E.P.O. and Lethal Company).
        // As in R.E.P.O. a stage has a fixed set by grade that is decided when it is built, and what is there at the
        // start rests at first (RestSeconds). As in Lethal Company the others come in one by one while the crew is at
        // work, on the building's voltage (ArrivesAt), and are heard before they are there (StageMap.Respawn).
        private static readonly (int small, int medium, int large, int first)[] Stages =
        {
            (1, 0, 0, 1),
            (1, 1, 1, 1),
            (2, 1, 1, 2),
            (2, 2, 1, 2),
            (2, 3, 1, 3),
            (2, 3, 2, 3),
            (2, 4, 2, 4),
        };
        private static (int small, int medium, int large, int first) Row(int stage) => Stages[UnityEngine.Mathf.Clamp(stage, 1, Stages.Length) - 1];
        public static (int small, int medium, int large) CountOf(int stage) { var r = Row(stage); return (r.small, r.medium, r.large); }
        public static int FirstOf(int stage) => Row(stage).first;

        // The grades in the order they come in. Up to stage 4 the large one is the last; later it may be there at once.
        public static List<int> Order(int stage, System.Random random)
        {
            var count = CountOf(stage);
            var order = new List<int>();
            for (var g = 0; g < count.small; g++) order.Add(1);
            for (var g = 0; g < count.medium; g++) order.Add(2);
            if (stage < LargeAtOnce) MapGenerator.Shuffle(order, random);
            for (var g = 0; g < count.large; g++) order.Add(3);
            if (stage >= LargeAtOnce) MapGenerator.Shuffle(order, random);
            return order;
        }
        public const int LargeAtOnce = 5;

        // The voltage at which the index-th of `later` creatures comes in: evenly from 15 to 60, a single one at 30.
        public static float ArrivesAt(int index, int later) => later <= 1 ? 30f : 15f + 45f * index / (later - 1);

        // How long those there from the start stay where they are, unless somebody comes near or makes a noise. One in
        // five is up at once.
        public static float RestSeconds(int stage, System.Random random)
        {
            if (random.NextDouble() < 0.2) return 0f;
            var least = stage switch { <= 1 => 120f, 2 => 100f, 3 => 70f, 4 => 45f, 5 => 30f, 6 => 15f, _ => 0f };
            return least * (1f + 0.5f * (float)random.NextDouble());
        }

        // Seconds one that found nobody for a long time stays away before it comes in somewhere else.
        public static float AwaySeconds(int tier, float roll) => (tier >= 4 ? 30f : tier == 3 ? 45f : 60f) * (1f + 0.5f * roll);

        private static int StrongestOf(int stage) => CountOf(stage) switch { { large: > 0 } => 3, { medium: > 0 } => 2, _ => 1 };

        // How many of one kind may be up and about at once.
        public static int Most(string id) => Of(id) switch { 3 => 1, 2 => 2, _ => int.MaxValue };

        // One of a grade at random. `had` counts one kind among those drawn already: a kind that is not there yet comes
        // before one that is, so a stage shows as many different ones as it can. Null: none left.
        public static CreatureEntry Draw(IEnumerable<CreatureEntry> kinds, int grade, System.Random random, System.Func<string, int> had)
        {
            var fit = new List<CreatureEntry>();
            var fewest = int.MaxValue;
            foreach (var c in kinds)
            {
                if (c?.Prefab == null || Of(c.Id) != grade || had(c.Id) >= Most(c.Id) || had(c.Id) > fewest) continue;
                if (had(c.Id) < fewest) { fewest = had(c.Id); fit.Clear(); }
                fit.Add(c);
            }
            if (fit.Count == 0) return null;
            return fit[MapGenerator.Pick(fit.ConvertAll(c => c.Weight), random)];
        }

        // Seconds until a killed creature is back: the bigger, the later. The voltage it died at shortens the wait, on
        // stage 1 never. roll: 0..1, up to 15 % either way.
        public static float RespawnSeconds(string id, int stage, int tier, float roll)
        {
            var wait = Of(id) switch { 3 => 300f, 2 => 210f, _ => 120f };
            if (stage >= 2) wait *= tier >= 4 ? 0.7f : tier == 3 ? 0.85f : 1f;
            return wait * (0.85f + 0.3f * roll);
        }

        // The walking kinds that may still join. `alive` counts one kind.
        public static List<CreatureEntry> Joining(IEnumerable<CreatureEntry> kinds, int stage, int maxGrade, bool spidersOnly, System.Func<string, int> alive)
        {
            var fit = new List<CreatureEntry>();
            foreach (var c in kinds)
            {
                if (c == null || c.Disguised) continue;
                if (spidersOnly && c.Id != MapBuilder.SpiderId) continue;
                if (Of(c.Id) <= UnityEngine.Mathf.Min(maxGrade, StrongestOf(stage)) && alive(c.Id) < Most(c.Id)) fit.Add(c);
            }
            return fit;
        }
    }
}
