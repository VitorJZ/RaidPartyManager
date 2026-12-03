using System;
using System.Linq;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    // The phone receives only published results, public pools, and the requesting viewer's slips.
    [Serializable]
    internal sealed class AudiencePredictionView
    {
        public long chips, prizes;
        public int floor;
        public bool finished;
        public Card[] floors;
        public Rank[] standings;

        [Serializable]
        internal sealed class Card
        {
            public string key, region;
            public int floor, revision;
            public bool entered, locked, settled;
            public Question[] questions;
        }

        [Serializable]
        internal sealed class Question
        {
            public string title, detail;
            public int answer;
            public long prize, refund;
            public Option[] options;
        }

        [Serializable]
        internal sealed class Option
        {
            public string name;
            public long odds, pool, mine, automatic;
        }

        [Serializable]
        internal sealed class Rank
        {
            public string name;
            public long prizes;
        }

        internal static AudiencePredictionView Read(AudienceContest book, string identity, int current, bool finished)
        {
            if (book == null) return null;
            var viewer = book.Viewers.Find(v => v.Identity == identity);
            return new AudiencePredictionView
            {
                chips = book.ForFloor(current)?.EntryFor(identity)?.Chips ?? 0, prizes = viewer?.Prizes ?? 0,
                floor = current, finished = finished,
                standings = book.Standings().Select(v => new Rank { name = v.Name, prizes = v.Prizes }).ToArray(),
                floors = book.Floors.Select(m =>
                {
                    var entry = m.EntryFor(identity);
                    return new Card
                    {
                        key = m.Id, floor = m.Floor, region = m.Region, entered = entry != null,
                        locked = m.Locked, settled = m.Settled, revision = entry?.Revision ?? 0,
                        questions = m.Questions.Select((q, i) =>
                        {
                            var slip = entry?.Slips[i];
                            return new Question
                            {
                                title = q.Title, detail = q.Detail, answer = m.Settled ? q.Answer : -1,
                                prize = slip?.Prize ?? 0, refund = slip?.Refund ?? 0,
                                options = q.Options.Select((label, j) => new Option
                                {
                                    name = label, odds = q.OddsHundredths(j), pool = q.Pools[j],
                                    mine = slip?.Stakes[j] ?? 0, automatic = slip?.AutomaticAt(j) ?? 0
                                }).ToArray()
                            };
                        }).ToArray()
                    };
                }).ToArray()
            };
        }
    }
}
