using System.Collections.Generic;

namespace CoOpHorror.Map
{
    // Which country the next map is in: all four come round, in a drawn order, before one of them comes again, and
    // the first of a new round is never the last of the one before (2026-12-29; it was a free draw each stage, so the
    // same country could come three times running). The host keeps it for as long as the program runs: a team that
    // loses on stage 1 does not start in the same country again either.
    public static class CountryBag
    {
        private const int Countries = 4;
        private static readonly List<MapCountry> left = new();
        private static MapCountry? last;

        public static MapCountry Draw(System.Random random)
        {
            if (left.Count == 0) for (var i = 0; i < Countries; i++) left.Add((MapCountry)i);
            var pick = random.Next(left.Count);
            if (left[pick] == last && left.Count > 1) pick = (pick + 1 + random.Next(left.Count - 1)) % left.Count;
            var country = left[pick];
            Played(country);
            return country;
        }

        // A country that was asked for by name (dev tools, checks) counts as played.
        public static void Played(MapCountry country)
        {
            left.Remove(country);
            last = country;
        }
    }
}
