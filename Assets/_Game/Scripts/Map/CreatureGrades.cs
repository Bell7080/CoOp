using System.Collections.Generic;

namespace CoOpHorror.Map
{
    // Creatures come in three grades by size and power: 1 small (1000-1500 W), 2 medium (3000 W), 3 large (5000 W).
    // The strong ones stay few however many creatures a stage has, and what the voltage lets in later is weaker than
    // what the stage began with (2026-12-24, 우성: three TV walkers at once made a stage unplayable).
    public static class CreatureGrades
    {
        public const string TvId = "tvwalker", FanId = "fancrawler", StripId = "powerstrip";

        public static int Of(string id) => id switch
        {
            TvId => 3,
            FanId or StripId => 2,
            _ => 1,
        };

        // How many of one kind may be up and about at once.
        public static int Most(string id) => Of(id) switch { 3 => 1, 2 => 2, _ => int.MaxValue };

        // How many extra creatures the voltage may have let in by now. Stage 1 keeps the one it began with, stage 2 gets
        // one in the surge, stages 3 and 4 one at tier 3, and only from stage 5 on there is one for each of the two steps
        // (2026-12-28, 우성: too many creatures from stage 1 on; it should get harder stage by stage).
        public static int ExtrasBy(int stage, int tier) => stage switch
        {
            <= 1 => 0,
            2 => tier >= 4 ? 1 : 0,
            3 or 4 => tier >= 3 ? 1 : 0,
            _ => tier >= 4 ? 2 : tier >= 3 ? 1 : 0,
        };

        // Seconds until a killed creature is back: the bigger, the later. The voltage it died at shortens the wait, on
        // stage 1 never. roll: 0..1, up to 15 % either way.
        public static float RespawnSeconds(string id, int stage, int tier, float roll)
        {
            var wait = Of(id) switch { 3 => 300f, 2 => 210f, _ => 120f };
            if (stage >= 2) wait *= tier >= 4 ? 0.7f : tier == 3 ? 0.85f : 1f;
            return wait * (0.85f + 0.3f * roll);
        }

        // The strongest grade an extra creature may have: the first of a stage is small, later ones up to medium.
        public static int ExtraGrade(int extrasSoFar) => extrasSoFar <= 0 ? 1 : 2;

        // The walking kinds that may still join. `alive` counts one kind.
        public static List<CreatureEntry> Joining(IEnumerable<CreatureEntry> kinds, int stage, int maxGrade, bool spidersOnly, System.Func<string, int> alive)
        {
            var fit = new List<CreatureEntry>();
            CreatureEntry spider = null;
            foreach (var c in kinds)
            {
                if (c == null || c.Disguised) continue;
                if (c.Id == MapBuilder.SpiderId) spider = c;
                if (spidersOnly ? c.Id != MapBuilder.SpiderId : c.MinLevel > stage) continue;
                if (Of(c.Id) <= maxGrade && alive(c.Id) < Most(c.Id)) fit.Add(c);
            }
            // The first stage has the TV and nothing smaller of its own (cursed capsule, checks): the clock spider comes in early there.
            if (fit.Count == 0 && spider != null) fit.Add(spider);
            return fit;
        }
    }
}
