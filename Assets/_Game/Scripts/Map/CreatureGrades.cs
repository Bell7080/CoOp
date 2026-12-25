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
            // The first stage has the TV and nothing smaller of its own: the clock spider comes in early there.
            if (fit.Count == 0 && spider != null) fit.Add(spider);
            return fit;
        }
    }
}
