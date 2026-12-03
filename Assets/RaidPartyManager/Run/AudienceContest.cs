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
            public long Prizes;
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
            public long Chips => Math.Max(0L, FloorGrant - Slips.Sum(s => s.Total)) + Slips.Sum(s => s.Refund);
        }

        [Serializable]
        public sealed class Slip
        {
            public long[] Stakes;
            public bool Automatic;
            public int AutomaticOption;
            public long AutomaticAmount;
            public long Prize, Refund;
            public long Total => Stakes.Sum();

            public long AutomaticAt(int option)
            {
                if (!Automatic) return 0;
                // Older locked slips only auto-filled an empty question, so its entire stake was automatic.
                if (AutomaticAmount == 0) return Stakes[option];
                return option == AutomaticOption ? AutomaticAmount : 0;
            }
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
            int unanswered = entry.Slips.Count(s => s != slip && s.Total == 0);
            long balance = entry.Chips;
            if (amount > balance) return "注币余额不足";
            if (amount > balance - unanswered * Minimum) return "请为每道未下注的题目留足 100 注币";
            Place(market.Questions[question], slip, option, amount);
            entry.Revision++;
            return null;
        }

        static void Place(PredictionQuestion question, Slip slip, int option, long amount)
        {
            slip.Stakes[option] += amount;
            question.Pools[option] += amount;
        }

        public void Lock(Market market)
        {
            if (market == null || market.Locked) return;
            var random = new Random(Guid.NewGuid().GetHashCode());
            foreach (var entry in market.Entries)
            {
                int count = entry.Slips.Length;
                int reserved = entry.Slips.Count(s => s.Total == 0) * Minimum;
                int surplus = (int)Math.Max(0L, entry.Chips - reserved);
                // Random split points share the surplus between questions, down to the last chip.
                var cuts = new int[count + 1];
                cuts[count] = surplus;
                for (int i = 1; i < count; i++) cuts[i] = random.Next(surplus + 1);
                Array.Sort(cuts);
                for (int i = 0; i < count; i++)
                {
                    var slip = entry.Slips[i];
                    int amount = cuts[i + 1] - cuts[i] + (slip.Total == 0 ? Minimum : 0);
                    if (amount == 0) continue;
                    int option = random.Next(slip.Stakes.Length);
                    Place(market.Questions[i], slip, option, amount);
                    slip.Automatic = true;
                    slip.AutomaticOption = option;
                    slip.AutomaticAmount = amount;
                }
                entry.Revision++;
            }
            market.Locked = true;
        }

        public void Settle(Market market, IReadOnlyList<FloorBattleRating> history, BattleResult result, string boss)
        {
            if (market == null || market.Settled) return;
            // If the party fell before its floor boss, settle only what viewers actually wagered.
            if (string.IsNullOrEmpty(boss)) market.Locked = true;
            else Lock(market);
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
