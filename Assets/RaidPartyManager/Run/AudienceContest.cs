using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Run
{
    // This ledger belongs to the expedition. Its random draws never advance the route or combat RNG.
    [Serializable]
    public sealed class AudienceContest
    {
        public const int FloorGrant = 10000, Minimum = 100;
        public List<Viewer> Viewers = new();
        public List<Market> Floors = new();

        [Serializable]
        public sealed class Viewer
        {
            public string Identity, Name, Avatar;
            public long Chips, Prizes;
        }

        [Serializable]
        public sealed class Market
        {
            public int Floor;
            public string Id, Region;
            public bool Locked, Settled;
            public PredictionQuestion[] Questions;
            public List<Entry> Entries = new();
            public Entry EntryFor(string identity) => Entries.Find(entry => entry.Identity == identity);
        }

        [Serializable]
        public sealed class Entry
        {
            public string Identity;
            public int Revision;
            public Slip[] Slips;
        }

        [Serializable]
        public sealed class Slip
        {
            public long[] Stakes;
            public bool Automatic;
            public long Prize, Refund;
            public long Total => Stakes.Sum();
        }

        public Market ForFloor(int floor) => Floors.Find(market => market.Floor == floor);

        public Market Open(AdventureRun run)
        {
            var previous = ForFloor(run.Floor);
            if (previous != null) return previous;
            var market = new Market
            {
                Id = Guid.NewGuid().ToString("N"), Floor = run.Floor, Region = run.RegionName,
                Questions = PredictionQuestion.Draw(run, new Random(Guid.NewGuid().GetHashCode()))
            };
            Floors.Add(market);
            return market;
        }

        public Viewer Named(string name) => Viewers.Find(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));

        public Viewer Admit(Market market, string identity, string name, string avatar)
        {
            var viewer = Named(name);
            if (viewer != null && viewer.Identity != identity) return null;
            // Arrivals after the deadline can watch the odds and results, and enter on the next floor.
            if (market.Locked)
            {
                if (viewer != null) viewer.Avatar = avatar;
                return viewer;
            }
            if (viewer == null)
            {
                viewer = new Viewer { Identity = identity, Name = name, Avatar = avatar };
                Viewers.Add(viewer);
            }
            viewer.Avatar = avatar;
            if (market.EntryFor(identity) != null) return viewer;
            market.Entries.Add(new Entry
            {
                Identity = identity,
                Slips = market.Questions.Select(q => new Slip { Stakes = new long[q.Options.Length] }).ToArray()
            });
            viewer.Chips += FloorGrant;
            return viewer;
        }

        public string Bet(int floor, string identity, int revision, int question, int option, long amount)
        {
            var market = ForFloor(floor);
            if (market == null || market.Locked) return "本层已封盘";
            var entry = market.EntryFor(identity);
            if (entry == null) return "本层尚未入场";
            if (entry.Revision != revision) return "注单已更新，请核对已下注金额";
            if (question < 0 || question >= entry.Slips.Length) return "请选择本层的一道题目";
            var slip = entry.Slips[question];
            if (option < 0 || option >= slip.Stakes.Length) return "请选择有效答案";
            if (amount <= 0 || slip.Total == 0 && amount < Minimum) return "每题首次至少下注 100 注币，追加须为正整数";
            var viewer = Viewers.Find(v => v.Identity == identity);
            int unanswered = entry.Slips.Count(s => s != slip && s.Total == 0);
            if (amount > viewer.Chips) return "注币余额不足";
            if (amount > viewer.Chips - unanswered * Minimum) return "请为每道未下注的题目留足 100 注币";
            Place(viewer, market.Questions[question], slip, option, amount);
            entry.Revision++;
            return null;
        }

        static void Place(Viewer viewer, PredictionQuestion question, Slip slip, int option, long amount)
        {
            viewer.Chips -= amount;
            slip.Stakes[option] += amount;
            question.Pools[option] += amount;
        }

        public void Lock(Market market)
        {
            if (market == null || market.Locked) return;
            var random = new Random(Guid.NewGuid().GetHashCode());
            foreach (var entry in market.Entries)
            {
                var viewer = Viewers.Find(v => v.Identity == entry.Identity);
                for (int i = 0; i < entry.Slips.Length; i++)
                {
                    var slip = entry.Slips[i];
                    if (slip.Total != 0) continue;
                    Place(viewer, market.Questions[i], slip, random.Next(slip.Stakes.Length), Minimum);
                    slip.Automatic = true;
                }
                entry.Revision++;
            }
            market.Locked = true;
        }

        public void Settle(Market market, IReadOnlyList<FloorBattleRating> history, BattleResult result, string boss)
        {
            if (market == null || market.Settled) return;
            Lock(market);
            for (int i = 0; i < market.Questions.Length; i++)
            {
                var q = market.Questions[i];
                q.Answer = q.Resolve(history, result, boss);
                foreach (var entry in market.Entries)
                {
                    var slip = entry.Slips[i];
                    var viewer = Viewers.Find(v => v.Identity == entry.Identity);
                    if (q.Answer < 0)
                    {
                        slip.Refund = slip.Total;
                        viewer.Chips += slip.Refund;
                        continue;
                    }
                    slip.Prize = (long)decimal.Floor((decimal)slip.Stakes[q.Answer] * q.OddsHundredths(q.Answer) / 100);
                    viewer.Prizes += slip.Prize;
                }
            }
            market.Settled = true;
        }

        public Viewer[] Standings() => Viewers.OrderByDescending(v => v.Prizes)
            .ThenBy(v => v.Name, StringComparer.Ordinal).ToArray();

        public Viewer[] Champions()
        {
            if (ForFloor(4)?.Settled != true || Viewers.Count == 0) return Array.Empty<Viewer>();
            var best = Viewers.Max(v => v.Prizes);
            return Standings().TakeWhile(v => v.Prizes == best).ToArray();
        }
    }
}
