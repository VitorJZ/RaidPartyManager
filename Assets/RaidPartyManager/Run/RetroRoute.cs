using System;
using System.Collections.Generic;
using System.Linq;
using static RaidPartyManager.Run.NodeKind;

namespace RaidPartyManager.Run
{
    // A layer still lasts ten stops. Draw a complete, valid itinerary instead
    // of placing each service independently and repairing collisions later.
    internal static class RetroRoute
    {
        private readonly struct Layout
        {
            public readonly int TownAt, Chest, EarlyCamp, LateCamp, Elite, Regular, Fork;
            public Layout(int town, int chest, int early, int late, int elite, int regular)
            {
                TownAt = town; Chest = chest; EarlyCamp = early; LateCamp = late;
                Elite = elite; Regular = regular;
                Fork = 42 - (town + chest + early + late + elite + regular); // sum of stops 3–9
            }
        }

        private static readonly Layout[][] Regions = { Layouts(1), Layouts(2), Layouts(3) };
        private static readonly Layout[] Funded = Regions[0].Where(l => l.Chest < l.TownAt).ToArray();

        private static Layout[] Layouts(int floor)
        {
            var list = new List<Layout>();
            for (int town = floor + 2; town <= (floor == 1 ? 5 : 6); town++)
            for (int chest = 3; chest <= (floor == 2 ? 7 : 5); chest++)
            for (int camp = 3; camp <= 6; camp++)
            for (int rest = 8; rest <= 9; rest++)
            for (int elite = Math.Max(6, town + (floor == 3 ? 1 : 2)); elite <= 8; elite++)
            for (int regular = 3; regular <= 8; regular++)
            {
                if (Math.Abs(town - camp) < 2 || rest - town < 2 || rest - camp < 2 ||
                    Math.Abs(regular - elite) < 2) continue;
                int slots = 0;
                if (!Place(town) || !Place(chest) || !Place(camp) || !Place(rest) || !Place(elite) || !Place(regular)) continue;
                list.Add(new Layout(town, chest, camp, rest, elite, regular));

                bool Place(int number)
                {
                    int bit = 1 << number;
                    if ((slots & bit) != 0) return false;
                    slots |= bit;
                    return true;
                }
            }
            return list.ToArray();
        }

        internal static void Assign(RouteNode[] nodes, Random random, int floor)
        {
            var layouts = floor == 1 && random.Next(2) == 0 ? Funded : Regions[floor - 1];
            var plan = layouts[random.Next(layouts.Length)];
            Set(2, NormalBattle, Event);
            Set(plan.TownAt, Town, floor == 1 ? (NodeKind?)null : Event);
            Set(plan.Chest, TreasureChest);
            Set(plan.Elite, EliteBattle);
            // Move the middle rumour to the fight fork on some layouts. A
            // training-first party would otherwise never see the forge or lock.
            bool trade = floor == 1 && plan.Regular is >= 4 and <= 6 && plan.Fork >= 7 && random.Next(3) != 0;
            Set(plan.Regular, NormalBattle, trade ? Event : (NodeKind?)null);
            // A normal/elite fork still forces a fight. Keep that choice away
            // from both unavoidable battles and the final boss.
            bool extraElite = plan.Fork is >= 5 and <= 8 && Math.Abs(plan.Elite - plan.Fork) > 1 &&
                (trade || Math.Abs(plan.Regular - plan.Fork) > 1) && random.Next(2) == 0;
            Set(plan.Fork, NormalBattle, extraElite ? EliteBattle : Event);
            Set(plan.EarlyCamp, Camp, !trade && (extraElite || plan.Fork > 6 || random.Next(2) == 0) ? Event : NormalBattle);
            Set(plan.LateCamp, Camp, plan.Fork >= 7 && !extraElite && random.Next(2) == 0 ? NormalBattle : Event);

            void Set(int number, NodeKind kind, NodeKind? alternative = null)
            {
                var stop = nodes[number - 1];
                stop.Kind = kind;
                stop.IsFork = alternative.HasValue;
                stop.Alternative = alternative;
                if (alternative == Event)
                {
                    // Seeding another System.Random with consecutive runs'
                    // outputs makes the first draw nearly identical on Mono.
                    uint bits = (uint)random.Next(1, int.MaxValue);
                    bits = unchecked((bits ^ (bits >> 16)) * 0x9e3779b9u);
                    stop.StorySeed = 1 + (int)((bits ^ (bits >> 16)) % int.MaxValue);
                }
            }
        }
    }
}
