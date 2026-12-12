using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Offline four-voice tracker. GameAudio owns both the clip and its lifetime.
    internal static class RetroMusic
    {
        private const int Rate = 22050;
        private enum Feel { March, Ripple, Sway, Hearth, Raid, Gallop, Omen }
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

        // Each bar is root/8 eighth notes. 1 is the tonic, lmn are the three notes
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

            // The facilities retain their own tunes, reharmonised for the current district.
            int key = region switch { "Graveyard" => 57, "Capital" => 62, "BloodMoon" => 59, _ => 60 };
            int[] mode = region switch { "Graveyard" => Minor, "BloodMoon" => Dorian, _ => Major };
            switch (setting)
            {
                case "Town":
                    return new(key, 102, mode, Feel.Sway,
                        "1/5-353-12 4/4-6--.46 1/8-5-3-53 5/2---.l12 " +
                        "6/3-6-8-9a 4/8-646-4- 5/2-357-9- 1/8---.135");
                case "Shop":
                    return new(key, 111, mode, Feel.Sway,
                        "1/3.5.3.51 4/4.6.468. 2/6.4.2.46 5/5--.2.12 " +
                        "1/3.5.8.98 6/6.3.68a. 5/9.7.5.72 1/1--.l.12");
                case "TalentMarket":
                    return new(key, 108, mode, Feel.March,
                        "1/1-1.3-58 5/7-9-5--. 6/6-6.8-9a 3/7-5-3--. " +
                        "4/4-6.8-68 1/a-8-5-3- 2/4-2.4-68 5/7---.752");
                case "Camp":
                    return new(key, 76, mode, Feel.Hearth,
                        "1/3---2-1- 6/m--13--- 4/4--3654- 1/3---.l12 " +
                        "2/4---6-5- 6/3--56-8- 5/7-5-2-3- 1/1----..2");
            }
            return region switch
            {
                "Graveyard" => new(57, 85, Minor, Feel.Hearth,
                    "1/5--3.1-2 4/4---6-8- 7/7--2.5-7 3/3----.35 " +
                    "6/8--6.3-6 4/4-6--.43 2/2--42-65 V/5---s-9-"),
                "Capital" => new(62, 110, Minor, Feel.March,
                    "1/1.3-5.85 5/2.5-7.97 3/3.5-a.75 7/2--752.. " +
                    "4/4.6-8.b8 6/6.3-a.86 2/4-2-6-42 V/5--.s-52"),
                "BloodMoon" => new(59, 98, Minor, Feel.Omen,
                    "1/1---5.35 6/6--38--- 7/7---2.57 1/8--53-1- " +
                    "4/4---6.48 6/a--68-6- 2/4-2-6498 V/s---5-2."),
                _ => new(60, 96, Major, Feel.Ripple,
                    "1/5-3-1--3 6/6-3-.135 4/6-8-6-4- 5/5---.235 " +
                    "1/8-5-3--5 4/6-8--.64 5/2-5-7-9- 1/8---.653")
            };
        }

        // Boss calls have individual eight-bar phrases. The answering eight bars
        // quote the region's battle tune, in the boss's own key, pace and rhythm.
        private static Score Boss(string id) => id switch
        {
            "EnemyBlockadeAdmiral" => new(60, 148, Dorian, Feel.March,
                "1/1-1.5-58 4/6-6.4--6 1/5-3.1-35 7/2-7-5-2. " +
                "1/8-8.5-8a 4/b-a98-6- 2/4-4.6-98 V/s-5-2--5 " + PortAnswer),
            "EnemyDrownedLanternRay" => new(57, 132, Minor, Feel.Ripple,
                "1/8--5a-98 7/7--59-87 6/6--38-65 4/4--16432 " +
                "1/3--589a- 7/9-75.752 4/4--68986 V/5--2s--5 " + PortAnswer),
            "EnemyNamelessKing" => new(58, 138, Minor, Feel.Omen,
                "1/1---.135 6/6-3.8-63 4/4---.468 V/s-5.2--5 " +
                "1/8---.58a 3/7-a.7-53 4/6-4.68b8 V/9-s-5--. " + VaultAnswer),
            "EnemySepulchralMatron" => new(62, 136, Minor, Feel.Ripple,
                "4/6-8--.64 1/5-3-1-35 7/7-9--.75 3/3--57-a7 " +
                "6/8-a--.86 4/6-4-8-64 2/2-469-86 V/5---2-s- " + VaultAnswer),
            "EnemyRoyalEngine" => new(57, 166, Minor, Feel.Gallop,
                "1/131.535. 7/272.575. 6/363.868. 5/525.7-97 " +
                "1/131.858. 4/464.b8b. 2/646.9-86 V/525.s-95 " + GearAnswer),
            "EnemyAstralGovernor" => new(60, 150, Dorian, Feel.Raid,
                "1/1358a-98 3/357a7-53 4/468b8-64 7/25797-52 " +
                "6/368a8-36 1/58ac8-53 2/2469b-98 V/s-259-s5 " + GearAnswer),
            "EnemyCrucibleRegent" => new(59, 146, Minor, Feel.Omen,
                "1/1.1.3-5- 4/4.4.6-8- 6/3.3.8-a- V/5-2-s--. " +
                "1/8.8.5-35 7/7.7.5-27 4/6-4-8-6- V/s.5.2-s. " + GearAnswer),
            "EnemyRedEyeWolf" => new(62, 164, Minor, Feel.Gallop,
                "1/1.15858. 7/2.25797. 6/3.368a86 V/5--.25s5 " +
                "1/1.158a85 4/4.468b86 2/9.646-42 V/5.25s--- " + HuntAnswer),
            "EnemyThornBear" => new(57, 132, Minor, Feel.Omen,
                "1/1-1.351. 6/3-3.683. 4/4-4.684. V/5--s5-2. " +
                "1/8-8.538. 7/7-7.527. 6/6-6.8a86 V/5-2.5-s- " + HuntAnswer),
            "EnemySilkMother" => new(61, 152, Minor, Feel.Raid,
                "1/3.185.38 4/4.186.48 6/3.6a8.63 7/2.759.75 " +
                "1/3.58a.85 4/4.68b.86 2/2.469.64 V/5-s.9s52 " + HuntAnswer),
            "EnemyMoonBat" => new(59, 158, Minor, Feel.Gallop,
                "1/.858.353 7/.979.575 6/.a86.368 V/s-5-2-52 " +
                "1/.a85.135 3/.7a7.535 4/.b86.468 V/95s5.252 " + HuntAnswer),
            "EnemyHeadlessRider" => new(60, 168, Minor, Feel.Gallop,
                "1/1-115-85 6/3-336-86 7/2-225-97 5/7-552-52 " +
                "1/8-885-a8 4/6-668-b8 2/9-664-64 V/5-55s-95 " + HuntAnswer),
            "EnemyTwinHunter" => new(62, 154, Dorian, Feel.Raid,
                "1/135.853. 4/468.864. 7/257.975. 3/a75.357. " +
                "1/358.a85. 6/368.a86. 4/468.b86. V/s52.25s. " + HuntAnswer),
            "EnemyBloodProphet" => new(57, 144, Minor, Feel.Omen,
                "6/8---.a98 7/7--5.979 1/a--85-35 3/7--.357- " +
                "4/b---.8b8 6/a-986-36 2/9-6-4-24 V/5---s-9. " + HuntAnswer),
            "EnemyRedMoonKing" => new(60, 172, Minor, Feel.Raid,
                "1/3-5-8-9a V/9-5-.25s 6/8-a-8-63 4/4-6.8-b8 " +
                "1/a-8-5-38 7/9-7-5-27 6/8-6-3-68 V/s-9525s- " + HuntAnswer),
            _ => new(59, 150, Minor, Feel.Raid, VaultAnswer + " " + HuntAnswer)
        };

        // 50% / 25% pulse tables use a short harmonic roll-off to keep the high
        // notes rounded, and the bass follows the chip's 32-step triangle cycle.
        private const int WaveSize = 512;
        private static readonly float[] Reed = Pulse(.50, 7);
        private static readonly float[] Chime = Pulse(.25, 6);
        private static readonly float[] Pluck = Pulse(.25, 10);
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
            var score = boss ? Boss(bossId) : Scene(region, setting);
            var samples = Render(score);
            var clip = AudioClip.Create("FC-" + (boss ? bossId : region + "-" + setting),
                samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] Render(Score score)
        {
            // Numbers select successive chord tones. A rest leaves the other
            // channels space for the tune. Only the four monophonic parts mix.
            var (reply, bass, drums) = score.Style switch
            {
                Feel.March => (".1.2.123", "0-2.302.", "k.h.s.hk"),
                Feel.Ripple => ("01-232-1", "0--2.2-3", "k..h..h."),
                Feel.Sway => (".12..21.", "0-.22-.2", "k.h.s.h."),
                Feel.Hearth => ("0-1-2--1", "0---2--.", "........"),
                Feel.Raid => ("01213212", "030.2032", "khshkksh"),
                Feel.Gallop => (".213.123", "0.030.32", "k.shkhsh"),
                _ => ("0-21.321", "0-0.2-32", "k.hks.hh")
            };
            bool quiet = score.Style == Feel.Hearth;
            bool fast = score.Style is Feel.Raid or Feel.Gallop or Feel.Omen;
            bool bell = score.Style is Feel.Ripple or Feel.Sway or Feel.Gallop;
            int step = (Rate * 30 + score.Bpm / 2) / score.Bpm;
            int swing = score.Style == Feel.Sway ? step / 6 : 0;
            int count = (score.Bars.Length + 1) / 11;
            var samples = new float[count * 8 * step];
            int noise = 1;
            int At(int i) => i * step + (i & 1) * swing;
            for (int bar = 0; bar < count; bar++)
            {
                int offset = bar * 11;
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
                for (int beat = 0; beat < 8; beat++)
                {
                    int where = bar * 8 * step + At(beat);
                    int width = At(beat + 1) - At(beat);
                    int note = offset + 2 + beat;
                    char key = score.Bars[note];
                    if (key != '.' && key != '-')
                    {
                        int until = beat + 1;
                        while (until < 8 && score.Bars[offset + 2 + until] == '-') until++;
                        int pitch = key == 's' ? score.Root + 11 : score.Pitch("lmn123456789abc".IndexOf(key) - 2);
                        int length = At(until) - At(beat);
                        int gate = until > beat + 1 ? 97 : score.Style == Feel.Sway ? 74 : fast ? 88 : 93;
                        float gain = (beat & 1) == 0 ? .242f : .215f;
                        Tone(samples, where, length * gate / 100, pitch, bell ? Chime : Reed,
                            gain * (quiet ? .82f : 1f), .66f);
                    }
                    if (reply[beat] >= '0')
                    {
                        int until = beat + 1;
                        while (until < 8 && reply[until] == '-') until++;
                        int pitch = arpPitch + Chord(reply[beat] - '0');
                        float gain = (key is '.' or '-') ? .127f : .095f;
                        Tone(samples, where, (At(until) - At(beat)) * 9 / 10, pitch, bell ? Reed : Pluck,
                            gain * energy, quiet ? .33f : .44f);
                    }
                    if (bass[beat] >= '0')
                    {
                        int until = beat + 1;
                        while (until < 8 && bass[until] == '-') until++;
                        int pitch = bassPitch + Chord(bass[beat] - '0');
                        Tone(samples, where, (At(until) - At(beat)) * 95 / 100, pitch, Bass,
                            quiet ? .135f : .18f, .87f, drums[beat] == 'k');
                    }
                    char drum = drums[beat];
                    bool fill = fast && (bar & 3) == 3 && beat >= 6;
                    if (drum != '.') Noise(samples, where, fill ? 's' : drum, energy, ref noise);
                    if (fill) Noise(samples, where + width / 2, beat == 6 ? 's' : 'h', .65f, ref noise);
                }
            }
            return samples;
        }

        // Each note starts and ends at zero with a short ramp. All gates close
        // inside the final cell, so sample zero follows the tail without a click.
        private static void Tone(float[] pcm, int start, int length, int pitch, float[] wave,
            float gain, float sustain, bool kick = false)
        {
            uint step = (uint)(4294967296.0 * 440 / Rate * Math.Pow(2, (pitch - 69) / 12.0));
            uint phase = 0;
            int attack = kick ? 32 : 92;
            int decay = Math.Min(length / 3, Rate / 9);
            int release = Math.Min(length / 4, Rate / 45);
            float faded = gain * sustain;
            float rise = gain / attack, fall = (gain - faded) / decay, tail = faded / (release - 1);
            uint drop = kick ? step / 110 : 0;
            for (int i = 0; i < length; i++)
            {
                float level = i < attack ? i * rise :
                    i < attack + decay ? gain - (i - attack) * fall :
                    i >= length - release ? (length - i - 1) * tail : faded;
                pcm[start + i] += wave[phase >> 23] * level;
                phase = unchecked(phase + step);
                if (kick && i < 330) phase = unchecked(phase + drop * (uint)(330 - i));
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
