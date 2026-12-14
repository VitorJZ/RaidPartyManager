using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Offline four-voice tracker. GameAudio owns both the clip and its lifetime.
    internal static partial class RetroMusic
    {
        private const int Rate = 22050;
        private enum Feel
        {
            March, Ripple, Sway, Hearth, Waltz, Jig, Lullaby, Polka,
            Raid, Gallop, Omen, Clock, Forge, Stomp, Chase, Thread, Ride, Rush
        }
        private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };
        private static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };

        private readonly struct Score
        {
            public readonly int Root, Bpm;
            public readonly int[] Scale;
            public readonly Feel Style;
            public readonly string Bars;

            public Score(int root, int bpm, int[] scale, Feel style, string bars)
            {
                Root = root;
                Bpm = bpm;
                Scale = scale;
                Style = style;
                Bars = bars;
            }

            public int Pitch(int degree)
            {
                int index = degree + 6;
                return Root + Scale[index % 7] + (index / 7 - 1) * 12;
            }
        }

        // A bar is root/ followed by one symbol per eighth note. 1 is the tonic, lmn are the three notes
        // below it, abc extend 89 upwards. A dash holds, a dot rests. V and s use
        // the raised leading tone for a dominant cadence in a minor-key phrase.
        private const string PortAnswer =
            "6/6-8-9-a- 3/5--3532- 4/4-654-32 1/3-1--.35 " +
            "6/6-8-9-a9 4/8-656-43 2/2-4-6898 V/s-5--.35";
        private const string VaultAnswer =
            "4/8--68-9- 1/a-9-8-53 7/7--5798- 3/5-3---.5 " +
            "4/468-6-4- 6/3-6-8-98 2/4-2-4-65 V/2-s-5--.";
        private const string GearAnswer =
            "3/3.575.35 7/2.579-75 1/3.58a-98 5/5-7-2--. " +
            "6/6.8a9.86 4/4.68b-a9 2/8-6-4-32 V/5.25s-95";
        private const string HuntAnswer =
            "6/8-3-6-8- 7/9--87572 1/a-589-85 3/7-5--.35 " +
            "6/6-38a-68 4/b-a98-64 2/2-46b-98 V/s-5-2-5.";

        private static Score Scene(string region, string setting)
        {
            if (setting == "Elite") return Elite(region);
            if (setting == "MainMenu")
                return new(60, 124, Major, Feel.March,
                    "1/3-5-8-9a 5/9-5--.35 6/6-856-3- 4/4-3-2-12 " +
                    "1/3-5-8-9a 3/7-5--.57 4/8-6-4-3- 5/2--.lmn2 " +
                    "6/3.356-89 3/a-9-7-5- 4/6.468-6- 1/5--32-1- " +
                    "2/2-436-89 1/8-535-68 5/9-7-5257 1/8---.123");

            if (setting == "Battle")
                return region switch
                {
                    "Graveyard" => new(59, 140, Minor, Feel.Omen,
                        "1/1--5358- 7/7-52n-2- 6/3--1368- V/s-5-2-5. " +
                        "1/1--535a9 4/8-646-8- 2/9--62465 V/5-2-5-s- " + VaultAnswer),
                    "Capital" => new(60, 156, Minor, Feel.Gallop,
                        "1/1.351.58 3/3.575.a7 4/4.684.68 7/9-75.752 " +
                        "6/3.683.a8 2/2.464.98 4/6-438-64 V/5.2.5-s- " + GearAnswer),
                    "BloodMoon" => new(57, 160, Minor, Feel.Raid,
                        "1/8-3.5358 6/6-3.1368 7/7-2.5798 5/5---.235 " +
                        "1/8-3.53a8 4/6-4.68b8 6/6-3.6863 V/5-s-95s- " + HuntAnswer),
                    _ => new(62, 148, Dorian, Feel.Raid,
                        "1/1-3.5-68 7/7-5-2797 4/6-4.6-86 1/5---.321 " +
                        "3/3-5.7-a9 4/8-6-4-46 2/98642-46 V/5-2-5-s- " + PortAnswer)
                };

            // Each district has its own melodies as well as its own dance rhythms.
            return (region, setting) switch
            {
                ("Graveyard", "Town") => new(58, 98, Major, Feel.Waltz,
                    "1/5-3-12 4/4-6-8- 5/7-2579 1/8--.35 " +
                    "6/6-83-1 2/2-46-8 5/9-75-2 1/3---.5"),
                ("Graveyard", "Shop") => new(64, 116, Dorian, Feel.Ripple,
                    "4/4.684..6 1/5.385..3 7/2.5.7-97 3/a--.7-5. " +
                    "6/68a.8-63 4/468.6-41 2/2468.642 V/5--.2.s."),
                ("Graveyard", "TalentMarket") => new(60, 128, Major, Feel.Jig,
                    "1/83.58. 3/75.37. 6/68a986 4/4--654 " +
                    "1/3.5358 2/4.6424 5/5-2797 1/8---.5"),
                ("Graveyard", "Camp") => new(55, 62, Dorian, Feel.Lullaby,
                    "1/1---3- 4/6--5-4 7/2-.l-- 1/1----. " +
                    "6/3--6-8 4/6---4- 5/2-5-32 1/1----."),
                ("Graveyard", "Tavern") => new(62, 118, Minor, Feel.Waltz,
                    "3/a-759a 7/9-5797 1/8--53- V/2--.5s " +
                    "1/8-35a8 4/6-1464 2/2-6486 V/5--.29"),
                ("Graveyard", "RecruitmentWheel") => new(63, 124, Minor, Feel.Sway,
                    "1/5.35.8a8 6/6.36.8a8 4/4.64.68b V/9-5-s-2- " +
                    "3/357a.7.5 4/468b.8.6 2/642.468. V/5--.s-95"),

                ("Capital", "Town") => new(60, 114, Major, Feel.March,
                    "1/3.35.8-5 4/6.64.1-4 5/7.57.9-7 1/8---5358 " +
                    "6/a.89.a-6 2/4.24.6-4 5/2.57.9-7 1/8--.5.1."),
                ("Capital", "Shop") => new(65, 113, Major, Feel.Clock,
                    "1/135.8.5 3/357.9.7 4/468.6.4 5/57.9-75 " +
                    "6/368.a.8 4/164.8.6 5/27.5.72 1/3-1..l2"),
                ("Capital", "TalentMarket") => new(58, 126, Major, Feel.Polka,
                    "1/5-8.8-35 5/2-7.7-25 6/3-6.6-86 4/4--.6-54 " +
                    "2/2.46.4-2 5/7.59.7-5 1/8-53.1.3 5/5.75.257"),
                ("Capital", "Camp") => new(60, 82, Major, Feel.Hearth,
                    "6/6---3--5 2/4---2-34 5/5--72-5- 1/3---1--. " +
                    "4/4--68-64 3/3--57-53 2/2-4-6--4 5/5----.23"),
                ("Capital", "Tavern") => new(59, 124, Dorian, Feel.Sway,
                    "1/.35-8.53 7/.25-7.52 4/.46-8.64 1/5--3.1.2 " +
                    "6/.68-a.86 4/.48-b.86 2/9864.2-4 V/5-2-s.5."),
                ("Capital", "RecruitmentWheel") => new(62, 138, Major, Feel.Clock,
                    "1/8.5.358 4/b.8.468 5/9.7.257 3/a.7.357 " +
                    "6/68a.9-6 2/469.8-4 5/579.7-2 1/1-.3589"),

                ("BloodMoon", "Town") => new(62, 103, Dorian, Feel.Jig,
                    "1/1-58-5 4/4-68-6 7/7-29-7 1/8--.53 " +
                    "6/3-68a8 7/5-79a9 4/6-8642 V/5---2s"),
                ("BloodMoon", "Shop") => new(59, 119, Minor, Feel.Polka,
                    "1/1.1.35.8 7/2.2.57.9 6/3.3.68.a V/5-2-s-95 " +
                    "1/8.53.185 4/6.41.468 2/9.64.246 V/5--.s.2."),
                ("BloodMoon", "TalentMarket") => new(57, 120, Dorian, Feel.Stomp,
                    "1/5.5-135. 4/6.6-146. 7/7.7-257. 1/8-5-3--. " +
                    "3/a.a-753. 7/9.9-752. 4/8.8-6468 V/5-2-s--."),
                ("BloodMoon", "Camp") => new(58, 73, Minor, Feel.Lullaby,
                    "1/8--53- 7/7--52- 6/6--83- V/5---s- " +
                    "1/1--35- 4/6--48- 2/9-8-64 V/5---.s"),
                ("BloodMoon", "Tavern") => new(57, 130, Minor, Feel.Jig,
                    "1/3.1583 6/6.38a6 7/7.2597 3/a-75-3 " +
                    "4/4.1684 6/6.38a6 2/9-8642 V/5-2s-5"),
                ("BloodMoon", "RecruitmentWheel") => new(60, 142, Dorian, Feel.Ripple,
                    "1/8-35a.85 4/6-48b.86 7/9-57a.97 3/7-53.357 " +
                    "6/6.8a.863 4/4.68.641 2/2.46.429 V/s--.525s"),

                (_, "Town") => new(60, 102, Major, Feel.Sway,
                    "1/5-353-12 4/4-6--.46 1/8-5-3-53 5/2---.l12 " +
                    "6/3-6-8-9a 4/8-646-4- 5/2-357-9- 1/8---.135"),
                (_, "Shop") => new(65, 122, Major, Feel.Jig,
                    "1/3.5351 4/4.6468 2/6.4246 5/5--212 " +
                    "1/3.5898 6/6.38a8 5/9-7572 1/1--.12"),
                (_, "TalentMarket") => new(60, 108, Major, Feel.March,
                    "1/1-1.3-58 5/7-9-5--. 6/6-6.8-9a 3/7-5-3--. " +
                    "4/4-6.8-68 1/a-8-5-3- 2/4-2.4-68 5/7---.752"),
                (_, "Camp") => new(60, 76, Major, Feel.Hearth,
                    "1/3---2-1- 6/m--13--- 4/4--3654- 1/3---.l12 " +
                    "2/4---6-5- 6/3--56-8- 5/7-5-2-3- 1/1----..2"),
                (_, "Tavern") => new(62, 119, Major, Feel.Polka,
                    "1/8-5.3.58 5/7-5.2.57 6/6-38.6.3 4/4.6.8--. " +
                    "1/3-58.a.8 4/6-48.b.8 2/9-64.2.4 5/5.7.9-75"),
                (_, "RecruitmentWheel") => new(60, 132, Major, Feel.Waltz,
                    "1/135853 4/468b86 6/368a86 5/579-75 " +
                    "1/358a85 2/469b96 5/7.9.75 1/8--.53"),

                ("Graveyard", _) => new(57, 85, Minor, Feel.Hearth,
                    "1/5--3.1-2 4/4---6-8- 7/7--2.5-7 3/3----.35 " +
                    "6/8--6.3-6 4/4-6--.43 2/2--42-65 V/5---s-9-"),
                ("Capital", _) => new(62, 110, Minor, Feel.March,
                    "1/1.3-5.85 5/2.5-7.97 3/3.5-a.75 7/2--752.. " +
                    "4/4.6-8.b8 6/6.3-a.86 2/4-2-6-42 V/5--.s-52"),
                ("BloodMoon", _) => new(59, 98, Minor, Feel.Omen,
                    "1/1---5.35 6/6--38--- 7/7---2.57 1/8--53-1- " +
                    "4/4---6.48 6/a--68-6- 2/4-2-6498 V/s---5-2."),
                _ => new(60, 96, Major, Feel.Ripple,
                    "1/5-3-1--3 6/6-3-.135 4/6-8-6-4- 5/5---.235 " +
                    "1/8-5-3--5 4/6-8--.64 5/2-5-7-9- 1/8---.653")
            };
        }

        // The middle eight develops each boss's opening call, without dropping
        // into a shared regional battle loop.
        private static Score Boss(string id) => id switch
        {
            BrokenCrown => new(62, 184, Minor, Feel.Rush,
                "1/8.88853. 7/9.99975. 4/b.864.68 V/s-5.25s5 " +
                "1/a-8.5835 6/8-6.3686 2/9-642.46 V/s-52s.25 " +
                "4/b.a89.64 5/9.752.57 6/a.863.68 7/975.2579 " +
                "1/35a.8531 4/46b.8641 2/469.8642 V/5.s.952s"),
            SeveredTwins => new(62, 168, Dorian, Feel.Raid,
                "1/8..53585 4/b..64686 7/9..72579 3/a..75357 " +
                "6/8.368a8. 4/b.468b8. 2/9.24696. V/5.25s95. " +
                "1/13.58a8. 7/25.7975. 6/36.8a86. 4/46.8b86. " +
                "3/a..7535. 4/b..8646. 2/9..6424. V/s.52.s52"),
            "EnemyBlockadeAdmiral" => new(60, 148, Dorian, Feel.March,
                "1/1-1.5-58 4/6-6.4--6 1/5-3.1-35 7/2-7-5-2. " +
                "1/8-8.5-8a 4/b-a98-6- 2/4-4.6-98 V/s-5-2--5 " +
                "3/7-7.357a 7/9-9.5--7 4/8-6.4-68 1/5--.3531 " +
                "6/3-3.6-8a 4/8-8.b-86 2/9-9.6-42 V/5.55s-5."),
            "EnemyDrownedLanternRay" => new(60, 126, Minor, Feel.Jig,
                "1/8--5a9 7/7--598 6/6--386 4/4-1643 " +
                "1/3--58a 7/9-7587 4/4--689 V/5--2s5 " +
                "6/a--986 4/b--986 1/8--531 3/3-57a9 " +
                "4/8-6486 6/6-38a8 2/9--642 V/5--s59"),
            "EnemyNamelessKing" => new(55, 128, Minor, Feel.Omen,
                "1/1---.135 6/6-3.8-63 4/4---.468 V/s-5.2--5 " +
                "1/8---.58a 3/7-a.7-53 4/6-4.68b8 V/9-s-5--. " +
                "6/a---8-63 7/9---7-52 1/8---5-31 5/2----.35 " +
                "4/6-86b--8 2/4-649--6 V/5-2-s--- V/s---.52s"),
            "EnemySepulchralMatron" => new(62, 116, Minor, Feel.Waltz,
                "4/6-8.64 1/5-3135 7/7-9.75 3/3-57a7 " +
                "6/8-a.86 4/6-4864 2/2-4986 V/5--2s- " +
                "1/8--.53 6/a--.86 3/c-a753 7/9--.75 " +
                "4/b-8.64 1/a-8.53 2/98642- V/s---25"),
            "EnemyRoyalEngine" => new(57, 166, Minor, Feel.Gallop,
                "1/131.535. 7/272.575. 6/363.868. 5/525.7-97 " +
                "1/131.858. 4/464.b8b. 2/646.9-86 V/525.s-95 " +
                "3/357.753. 7/579.975. 6/68a.a86. 4/b86.468. " +
                "1/818.515. 7/727.525. 6/636.8a86 V/525.525s"),
            "EnemyAstralGovernor" => new(62, 149, Dorian, Feel.Clock,
                "1/1358a-9 3/357a7-5 4/468b8-6 7/25797-5 " +
                "6/368a8-3 1/58ac8-5 2/2469b-9 V/s-259s5 " +
                "3/a-75.37 4/b-86.48 1/c-a8.58 5/9-75.25 " +
                "4/864.68b 6/a86.38a 2/964.246 V/5-2-s95"),
            "EnemyCrucibleRegent" => new(58, 145, Minor, Feel.Forge,
                "1/1.1.3-5-31 4/4.4.6-8-64 6/3.3.8-a-86 V/5-2-s--.25 " +
                "1/8.8.5-35-1 7/7.7.5-27-2 4/6-4-8-6-4- V/s.5.2-s.5. " +
                "6/6.3.6-a--8 7/7.5.7-9--7 3/3.7.a-c--7 1/8---5.3.1. " +
                "4/b.8.6-8-64 2/9.6.4-6-42 V/5-2-s-5-2- V/s---5.5.25"),
            "EnemyRedEyeWolf" => new(64, 151, Minor, Feel.Chase,
                "1/1.1585 7/2.2579 6/3.368a V/5--2s5 " +
                "1/1.158a 4/4.468b 2/9.6464 V/5.25s- " +
                "3/a-7535 4/b-8646 6/a-8636 7/9-7525 " +
                "4/68b.86 1/58a.85 2/469.64 V/s.52s5"),
            "EnemyThornBear" => new(55, 112, Minor, Feel.Stomp,
                "1/1-1.351. 6/3-3.683. 4/4-4.684. V/5--s5-2. " +
                "1/8-8.538. 7/7-7.527. 6/6-6.8a86 V/5-2.5-s- " +
                "4/4.4.6--- 1/3.3.5--- 2/2.2.4-64 V/s---5.25 " +
                "6/8-6.3-36 4/6-4.1-14 2/4-2.6-42 V/5-5.s.5."),
            "EnemySilkMother" => new(61, 144, Minor, Feel.Thread,
                "1/3.185.3 4/4.186.4 6/3.6a8.6 7/2.759.7 " +
                "1/3.58a.8 4/4.68b.8 2/2.469.6 V/5-s.9s5 " +
                "3/.7a.357 7/.79.257 6/.68.368 4/.68.468 " +
                "1/85.38.5 7/75.27.5 2/64.29.6 V/s5.25.s"),
            "EnemyMoonBat" => new(66, 153, Minor, Feel.Ripple,
                "1/.858.353 7/.979.575 6/.a86.368 V/s-5-2-52 " +
                "1/.a85.135 3/.7a7.535 4/.b86.468 V/95s5.252 " +
                "6/.8.6a-86 4/.6.4b-86 7/.7.59-75 3/.5.3a-75 " +
                "1/8.53.853 4/6.41.864 2/4.62.964 V/5.25.s5."),
            "EnemyHeadlessRider" => new(56, 158, Minor, Feel.Ride,
                "1/1-115-85 6/3-336-86 7/2-225-97 5/7-552-52 " +
                "1/8-885-a8 4/6-668-b8 2/9-664-64 V/5-55s-95 " +
                "4/b-886-48 6/a-886-38 7/9-775-27 1/8-553-15 " +
                "2/2-224-64 4/4-446-86 6/6-668-a8 V/s-552-55"),
            "EnemyTwinHunter" => new(62, 154, Dorian, Feel.Raid,
                "1/135.853. 4/468.864. 7/257.975. 3/a75.357. " +
                "1/358.a85. 6/368.a86. 4/468.b86. V/s52.25s. " +
                "1/1-35.8a8 7/2-57.979 4/4-68.b8b 6/6-8a.686 " +
                "3/a75.753. 4/b86.864. 2/964.642. V/s52.s52."),
            "EnemyBloodProphet" => new(57, 93, Minor, Feel.Lullaby,
                "6/8---a9 7/7---97 1/a--853 3/7--357 " +
                "4/b---8b 6/a--863 2/9-64-2 V/5--s-9 " +
                "3/7--.53 4/8--.64 6/6--.83 7/9--.75 " +
                "1/a-8-53 4/b-8-64 2/9-6-42 V/s----5"),
            "EnemyRedMoonKing" => new(60, 172, Minor, Feel.Rush,
                "1/3-5-8-9a V/9-5-.25s 6/8-a-8-63 4/4-6.8-b8 " +
                "1/a-8-5-38 7/9-7-5-27 6/8-6-3-68 V/s-9525s- " +
                "3/a.7a357a 4/b.8b468b 1/c.a858a8 V/9-s5.25s " +
                "6/368-a.86 4/468-b.86 2/469-b.96 V/s-525s95"),
            _ => new(59, 150, Minor, Feel.Raid, VaultAnswer + " " + HuntAnswer)
        };

        // Pulse tables use a short harmonic roll-off to keep the high
        // notes rounded, and the bass follows the chip's 32-step triangle cycle.
        private const int WaveSize = 512;
        private static readonly float[] Reed = Pulse(.50, 7);
        private static readonly float[] Chime = Pulse(.25, 6);
        private static readonly float[] Pluck = Pulse(.25, 10);
        private static readonly float[] Pipe = Pulse(.125, 9);
        private static readonly float[] Bass = Triangle();

        private static float[] Pulse(double duty, int harmonics)
        {
            var wave = new float[WaveSize];
            for (int h = 1; h <= harmonics; h++)
            {
                double roll = h / (harmonics + 1.0);
                double gain = 2 * Math.Sin(Math.PI * h * duty) / (Math.PI * h) * (1 - roll * roll);
                for (int i = 0; i < WaveSize; i++)
                    wave[i] += (float)(gain * Math.Cos(2 * Math.PI * h * i / WaveSize));
            }
            return wave;
        }

        private static float[] Triangle()
        {
            var wave = new float[WaveSize];
            for (int i = 0; i < WaveSize; i++)
            {
                int step = i * 32 / WaveSize;
                wave[i] = (step < 16 ? step : 31 - step) / 7.5f - 1;
            }
            return wave;
        }

        internal static AudioClip Compose(string region, string setting, string bossId)
        {
            bool boss = !string.IsNullOrEmpty(bossId);
            string cue = boss ? bossId : region + "-" + setting;
            var samples = RenderExpedition(cue) ??
                Render(boss ? Boss(bossId) : Bridge(Scene(region, setting), setting), region, setting, bossId);
            var clip = AudioClip.Create("FC-" + cue, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] Render(Score score, string region, string setting, string boss)
        {
            // Numbers select successive chord tones. A rest leaves the other
            // channels space for the tune. Only the four monophonic parts mix.
            var (reply, bass, drums) = score.Style switch
            {
                Feel.March => (".1.2.123", "0-2.302.", "k.h.s.hk"),
                Feel.Ripple => ("01-232-1", "0--2.2-3", "k..h..h."),
                Feel.Sway => (".12..21.", "0-.22-.2", "k.h.s.h."),
                Feel.Hearth => ("0-1-2--1", "0---2--.", "........"),
                Feel.Waltz => ("..12.1", "0-2.2.", "k.h.h."),
                Feel.Jig => (".12.21", "0-.2.3", "k.hshh"),
                Feel.Lullaby => ("0123-2", "0--2--", "......"),
                Feel.Polka => (".2.1.2.3", "0.2.0.2.", "kh.hsh.h"),
                Feel.Raid => ("01213212", "030.2032", "khshkksh"),
                Feel.Gallop => (".213.123", "0.030.32", "k.shkhsh"),
                Feel.Clock => ("3.2.123", "0.2.0-2", "khshkhh"),
                Feel.Forge => (".1.2.30-21", "0-0-2.0-3.", "k.k.s.k.hh"),
                Feel.Stomp => ("0---2.1.", "0--.0.2-", "k..hk.s."),
                Feel.Chase => ("3.2121", "0.3023", "khsksk"),
                Feel.Thread => (".313.21", "0-.2.3.", "k.hshkh"),
                Feel.Ride => ("0-.2.132", "0.330.22", "k.hhk.ss"),
                Feel.Rush => ("32102312", "03023032", "kkshkksh"),
                _ => ("0-21.321", "0-0.2-32", "k.hks.hh")
            };
            bool quiet = score.Style is Feel.Hearth or Feel.Lullaby;
            bool fast = score.Style is Feel.Raid or Feel.Gallop or Feel.Omen or Feel.Rush or Feel.Chase or Feel.Ride;
            bool shortNotes = score.Style is Feel.Sway or Feel.Clock or Feel.Polka or Feel.Thread;
            var lead = score.Style switch
            {
                Feel.Ripple or Feel.Sway or Feel.Gallop or Feel.Waltz or Feel.Lullaby => Chime,
                Feel.Clock or Feel.Jig or Feel.Thread or Feel.Chase => Pipe,
                _ => Reed
            };
            // The accompaniment defines the metre. For example Clock and Thread
            // accent two different ways of grouping seven eighth notes.
            int beats = reply.Length;
            int stride = beats + 3;
            int step = (Rate * 30 + score.Bpm / 2) / score.Bpm;
            int swing = score.Style == Feel.Sway || (setting == "Tavern" && beats == 8 && boss == null) ? step / 6 : 0;
            int count = (score.Bars.Length + 1) / stride;
            var samples = new float[count * beats * step];
            int noise = 1;
            int At(int i) => i * step + (i & 1) * swing;
            for (int bar = 0; bar < count; bar++)
            {
                var part = Arrange(region, setting, boss, bar, lead, reply, bass, drums);
                int offset = bar * stride;
                bool dominant = score.Bars[offset] == 'V';
                int root = dominant ? 5 : score.Bars[offset] - '0';
                int bassPitch = score.Pitch(root) - 24;
                if (bassPitch < 35) bassPitch += 12;
                int arpPitch = score.Pitch(root) - 12;
                float energy = (bar & 7) >= 4 ? 1f : .88f;
                int Chord(int note)
                {
                    int index = note % 3;
                    if (dominant && index == 1) return 4 + 12 * (note / 3);
                    return score.Pitch(root + 2 * index) - score.Pitch(root) + 12 * (note / 3);
                }
                for (int beat = 0; beat < beats; beat++)
                {
                    int where = bar * beats * step + At(beat);
                    int width = At(beat + 1) - At(beat);
                    int note = offset + 2 + beat;
                    char key = score.Bars[note];
                    if (key != '.' && key != '-')
                    {
                        int until = beat + 1;
                        while (until < beats && score.Bars[offset + 2 + until] == '-') until++;
                        int pitch = key == 's' ? score.Root + 11 : score.Pitch("lmn123456789abc".IndexOf(key) - 2);
                        int length = At(until) - At(beat);
                        int gate = until > beat + 1 ? 97 : shortNotes ? 68 : fast ? 88 : 93;
                        float gain = part.Drums[beat] == 'k' || (beat & 1) == 0 ? .242f : .215f;
                        var voice = part.Alternate != null && beat >= beats / 2 ? part.Alternate : part.Voice;
                        bool plucked = shortNotes || part.Staccato;
                        int duration = length * (part.Staccato ? Math.Min(gate, 56) : gate) / 100;
                        Tone(samples, where, duration, pitch + part.Octave, voice,
                            gain * (quiet ? .82f : voice == Pipe ? 1.16f : 1f), plucked ? .38f : .66f,
                            slide: part.Bend && length > step);
                    }
                    if (part.Reply[beat] >= '0')
                    {
                        int until = beat + 1;
                        while (until < beats && part.Reply[until] == '-') until++;
                        int pitch = arpPitch + Chord(part.Reply[beat] - '0') + part.ReplyOctave;
                        float gain = (key is '.' or '-') ? .127f : .095f;
                        Tone(samples, where, (At(until) - At(beat)) * 9 / 10, pitch, part.Voice == Reed ? Pluck : Reed,
                            gain * energy, quiet ? .33f : .44f);
                    }
                    if (part.Bass[beat] >= '0')
                    {
                        int until = beat + 1;
                        while (until < beats && part.Bass[until] == '-') until++;
                        int pitch = bassPitch + Chord(part.Bass[beat] - '0');
                        Tone(samples, where, (At(until) - At(beat)) * 95 / 100, pitch, Bass,
                            quiet ? .135f : .18f, .87f, part.Drums[beat] == 'k');
                    }
                    char drum = part.Drums[beat];
                    bool fill = (fast || part.Roll) && (bar & 3) == 3 && beat >= beats - 2;
                    if (drum != '.') Noise(samples, where, fill ? 's' : drum, energy, ref noise);
                    if (fill) Noise(samples, where + width / 2, beat == beats - 2 ? 's' : 'h', .65f, ref noise);
                    else if (drum == 'g') Noise(samples, where + width / 2, 'k', .74f, ref noise);
                }
            }
            return samples;
        }

        // Each note starts and ends at zero with a short ramp. All gates close
        // inside the final cell, so sample zero follows the tail without a click.
        private static void Tone(float[] pcm, int start, int length, int pitch, float[] wave,
            float gain, float sustain, bool kick = false, bool slide = false, bool vibrato = false)
        {
            uint step = (uint)(4294967296.0 * 440 / Rate * Math.Pow(2, (pitch - 69) / 12.0));
            uint phase = 0;
            int attack = kick ? 32 : 92;
            int decay = Math.Min(length / 3, Rate / 9);
            int release = Math.Min(length / 4, Rate / 45);
            float faded = gain * sustain;
            float rise = gain / attack, fall = (gain - faded) / decay, tail = faded / (release - 1);
            uint drop = kick ? step / 110 : 0;
            // Slide a held note up a semitone, like an arpeggiator pitch command.
            uint bend = slide ? step / 18 : 0;
            uint increment = step;
            for (int i = 0; i < length; i++)
            {
                float level = i < attack ? i * rise :
                    i < attack + decay ? gain - (i - attack) * fall :
                    i >= length - release ? (length - i - 1) * tail : faded;
                pcm[start + i] += wave[phase >> 23] * level;
                // Let the pitch settle first. Update the 5 Hz detune at control rate.
                if (vibrato && i >= 4096 && (i & 63) == 0)
                    increment = (uint)(step * (1 + .004 * Math.Sin((i - 4096) * (10 * Math.PI / Rate))));
                phase = unchecked(phase + increment);
                if (kick && i < 330) phase = unchecked(phase + drop * (uint)(330 - i));
                if (slide && i < 1800) phase = unchecked(phase - bend / 1800 * (uint)(1800 - i));
            }
        }

        // One short register burst per hit. The longest burst fits half an eighth
        // note even at the final boss's tempo, including the two-note drum fills.
        private static void Noise(float[] pcm, int start, char drum, float gain, ref int register)
        {
            bool snare = drum == 's', hat = drum == 'h';
            int duration = snare ? 1780 : hat ? 780 : 1030;
            int clock = snare ? 3 : hat ? 1 : 8;
            float peak = gain * (snare ? .087f : hat ? .028f : .06f);
            float value = 0f;
            for (int i = 0; i < duration; i++)
            {
                if (i % clock == 0)
                {
                    int bit = (register ^ (register >> 1)) & 1;
                    register = (register >> 1) | (bit << 14);
                }
                float release = 1 - (float)i / duration;
                value += (((register & 1) == 0 ? -peak : peak) - value) * (hat ? .68f : .37f);
                pcm[start + i] += value * release * release * Math.Min(1f, i / 32f);
            }
        }
    }
}
