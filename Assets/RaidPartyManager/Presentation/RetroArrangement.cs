using System;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroMusic
    {
        internal const string BrokenCrown = BloodMoonHunt.King + "-Coda";
        internal const string SeveredTwins = BloodMoonHunt.Twins + "-Solo";

        // Short facility tunes have an A-B-A' form. Recall the last four bars of
        // the location's own tune after the bridge, preserving its pickup at the loop.
        private static Score Bridge(Score score, string setting)
        {
            int stride = score.Bars.IndexOf(' ') + 1;
            if (score.Bars.Length + 1 != stride * 8) return score;
            string bridge = (stride - 3, setting) switch
            {
                (6, "Camp") => "4/6--8-- 3/7-5--3 2/4--6-4 5/2---.3",
                (6, "Shop") => "6/368.86 3/357.75 4/468.64 5/279.75",
                (6, "TalentMarket") => "4/b.8-64 1/8.5-31 2/4.6462 5/75-2.5",
                (6, "Tavern") => "3/3.5753 6/6.8a86 2/4.6424 5/5-7975",
                (6, "RecruitmentWheel") => "4/8b8.64 6/a8a.63 2/969.64 5/797.52",
                (6, _) => "6/a--868 4/b--864 2/64.264 5/57.975",
                (7, "Shop") => "3/5.3.753 6/8.6.a86 2/6.4.964 5/7.5.975",
                (7, _) => "4/468.b86 1/358.a85 2/469.b96 5/257.975",
                (8, "Tavern") => "4/8.6.b868 1/8.5.a858 2/9.6.4.26 5/75.27975",
                (8, "Camp") => "6/3--68--6 3/7--53--. 4/4--68--4 5/5----.23",
                (8, "Shop") => "4/4.6.8b86 1/3.5.8a85 6/3.6.a8.6 5/7.52.57.",
                (8, "TalentMarket") => "6/6-6.38a8 3/7-7.3575 4/8-6.464- 5/2-5.7975",
                (8, "Town") => "4/8--64-68 1/5--31-35 2/6--42964 5/7-525--.",
                (8, "RecruitmentWheel") => "4/468b864. 3/357a753. 2/2469642. 5/579.752.",
                _ => null
            };
            if (bridge == null) return score;
            return new Score(score.Root, score.Bpm, score.Scale, score.Style,
                score.Bars + " " + bridge + " " + score.Bars.Substring(4 * stride));
        }

        // A different development of the district's answer phrase for elite battles.
        private static Score Elite(string district) => district switch
        {
            "Graveyard" => new(57, 134, Minor, Feel.March,
                "1/1---.358 7/7-5.2575 6/6-3.1368 V/s--52.s5 " +
                "4/4--68-b8 1/8-5.358a 2/9--64642 V/5-s.5.2. " + VaultAnswer),
            "Capital" => new(59, 170, Minor, Feel.Gallop,
                "1/135.1358 4/468.468b 3/357.357a V/525s52s. " +
                "6/68a.368a 7/579.2579 1/8-535.31 V/525.2s95 " + GearAnswer),
            "BloodMoon" => new(60, 164, Minor, Feel.Rush,
                "1/5.358.53 7/5.257.52 6/3.136.31 V/2.5s5-25 " +
                "1/8.358-53 4/8.468-64 2/6.246-42 V/s.25s952 " + HuntAnswer),
            _ => new(64, 154, Dorian, Feel.Ride,
                "1/1.355.68 4/6.488.64 7/7.255.97 1/8-53.135 " +
                "6/6.388.a8 4/6.488.b8 2/9.464.24 V/5.s525s5 " + PortAnswer)
        };

        // Two pulse channels, triangle bass and noise. Every part uses the same
        // metre as its tune. "g" is a pair of close hoof beats on the noise channel.
        private readonly struct Part
        {
            internal readonly float[] Voice, Alternate;
            internal readonly string Reply, Bass, Drums;
            internal readonly int Octave, ReplyOctave;
            internal readonly bool Staccato, Bend, Roll;

            internal Part(float[] voice, string reply, string bass, string drums, int octave = 0,
                int high = 0, bool shortGate = false, bool bend = false, bool roll = false, float[] alternate = null)
            {
                Voice = voice;
                Alternate = alternate;
                Reply = reply;
                Bass = bass;
                Drums = drums;
                Octave = octave;
                ReplyOctave = high;
                Staccato = shortGate;
                Bend = bend;
                Roll = roll;
            }
        }

        private static Part Arrange(string district, string scene, string boss, int bar, float[] lead,
            string reply, string bass, string drums)
        {
            bool answer = (bar & 1) != 0, development = bar >= 8;
            // Leave holes in the backing parts. The pulse reply can then become
            // a second character without needing another voice or a recorded pad.
            Part part = boss switch
            {
                "EnemyBlockadeAdmiral" => new(Reed, answer ? ".3.2.1.2" : "0--.2-32",
                    "0.020.32", answer ? "khs.khss" : "k...g.s.", roll: true),
                "EnemyDrownedLanternRay" => new(Chime, answer ? "321.01" : ".0123-",
                    "0--2.3", "k.h..h", high: 12, bend: true),
                "EnemyNamelessKing" => new(Reed, "0---2---", answer ? "0-2.0-2." : "0---0---",
                    "k...k..s", development ? 0 : -12, bend: true),
                "EnemySepulchralMatron" => new(Chime, answer ? ".21.12" : "3-.2-.",
                    "0-2.2.", development ? "k.h.hh" : "..h.h.", high: 12),
                "EnemyRoyalEngine" => new(Pipe, ".20.320.", "03020302",
                    answer ? "gshhgshs" : "ghk.ghks", shortGate: true, roll: true),
                "EnemyAstralGovernor" => new(Pluck, answer ? "312.021" : "0.1.2.3", "0.2.0-2",
                    "kh.hhsh", high: answer ? 0 : 12, shortGate: true),
                "EnemyCrucibleRegent" => new(Reed, "..20..20.3", "0-0.3.0-2.",
                    "k.g.s.k.gs", octave: answer ? 0 : -12, roll: true),
                BloodMoonHunt.Wolf => new(answer ? Pipe : Reed, ".3..21", "0.3023", "k.shkh",
                    bend: true, alternate: answer ? Reed : Pipe),
                BloodMoonHunt.Bear => new(Reed, "0-..2-..", "0--.0.2.", "k...g.s.",
                    octave: development ? 0 : -12, shortGate: !answer),
                BloodMoonHunt.Spider => new(Pluck, answer ? "213.021" : ".03.321",
                    "0..2.3.", "k.hh.sh", high: 12, shortGate: true),
                BloodMoonHunt.Bat => answer
                    ? new(Chime, "321.210.", "0--2.2.3", ".hh..h.h", bend: true)
                    : new(Reed, "0--.2-..", "0---2-3.", "k...k.sh", octave: -12),
                BloodMoonHunt.Knight => new(Pipe, ".2.1.23.", "0.330.22", "g.hkghss",
                    shortGate: true, roll: true),
                BloodMoonHunt.Twins => new(Reed, "....0123", "030.203.", "k.hsk.hs",
                    alternate: Pipe),
                SeveredTwins => new(answer ? Chime : Pipe, ".3.21210", "0.320232", "kgshkksh", shortGate: true),
                BloodMoonHunt.Prophet => new(Chime, "3-2-1-", "0-----", development ? "k...h." : "h.h.h.",
                    high: 12, bend: true),
                BloodMoonHunt.King => new(Reed, "0--32.32", "0-0.2-32",
                    development ? "kkshkgsh" : "k.ssk.hs", roll: true),
                BrokenCrown => new(Pipe, "32103212", "03023032", "kgshkgss", roll: true, alternate: Reed),
                _ => Place(district, scene, bar, lead, reply, bass, drums)
            };
            if (part.Reply.Length != reply.Length || part.Drums.Length != reply.Length || part.Bass.Length != reply.Length)
                throw new InvalidOperationException("Tracker part length mismatch in " + (boss ?? district + "/" + scene));
            return part;
        }

        private static Part Place(string district, string scene, int bar, float[] lead, string reply, string bass, string drums)
        {
            bool bridge = (bar & 7) >= 4;
            if (scene == "Camp")
                return new(bridge ? Chime : Reed, reply, bass, drums, high: bridge ? 12 : 0);
            if (scene == "Shop")
                return new(Pluck, reply, bass, drums, high: bridge ? 12 : 0, shortGate: true);
            if (scene == "Tavern")
                return new(Pipe, reply, bass, drums, roll: true, alternate: Reed);
            if (scene == "TalentMarket")
                return new(bridge ? Pipe : Reed, reply, bass, drums, shortGate: true, roll: true);
            if (scene == "RecruitmentWheel")
                return new(Chime, reply, bass, drums, high: 12, shortGate: true);
            if (scene == "Elite")
                return new(bridge ? Pipe : Reed, "321.3.21", "03.203.2", "ghshkgss", roll: true);
            if (scene == "Battle")
                return district switch
                {
                    "Graveyard" => new(Reed, "0--.32-1", "0--.2-3.", "k.h.k.ss", bend: true),
                    "Capital" => new(Pipe, ".302.102", "03020302", "g.hkghsh", shortGate: true),
                    "BloodMoon" => new(Reed, ".3.21312", "030.2032", "kkshghss", roll: true),
                    _ => new(bridge ? Chime : Pipe, ".12.321.", "0.320.32", "k.hhsksh", roll: true)
                };
            return new(lead, reply, bass, drums, high: scene == "Town" && bridge ? 12 : 0,
                bend: scene == "Exploration" && district == "Dock");
        }
    }
}
