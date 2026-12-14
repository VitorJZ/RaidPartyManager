using System;
using RaidPartyManager.Domain;
using UnityEngine;
using static RaidPartyManager.Presentation.RetroInk;

namespace RaidPartyManager.Presentation
{
    // Follow the same cue that schedules the opening sound and releases combat.
    // Eight pose keys per reveal, with faster subframes for particles and arcs.
    internal static class RetroEntrance
    {
        private const int Floor = 144, Black = 0x0f, White = 0x30, Ice = 0x2c, Sun = 0x38, Fire = 0x27,
            Scarlet = 0x16, Rose = 0x25, Wine = 0x06, Green = 0x29, Mist = 0x31, Violet = 0x23;

        internal static void Draw(NesCanvas c, string id, BossEntranceCue cue, int home, int height, float t, float time)
        {
            bool twin = id == BloodMoonHunt.Twins && home > 192;
            int frame = Mathf.Clamp((int)(t * 8), 0, 7);
            int f = Mathf.Clamp((int)(t * 32), 0, 31);
            int beat = f - Mathf.RoundToInt(cue.Beat * 32);
            var pose = cue.Actor(t, twin);
            int size = Mathf.RoundToInt(height * pose.Scale);
            int x = home + Mathf.RoundToInt(pose.X * height), feet = Floor + Mathf.RoundToInt(height * pose.Y);
            int y = feet - size / 2;
            bool visible = pose.Alpha >= .12f;
            bool poseAttack = beat >= 0 && beat < 6;
            bool moving = false;

            switch (id)
            {
                case "EnemyBlockadeAdmiral":
                    // Two descending signal flags, then a broadside.
                    for (int i = -1; i <= 1; i += 2)
                    {
                        int pole = home + i * 28, top = 125 - Math.Min(12, f) * 5;
                        c.Rect(pole, top, 2, Floor - top, Black);
                        for (int j = 0; j < 13; j++)
                            c.Rect(pole + 1 + j * i, top + 2 + Sin(2 * f + j, 2), 1, 13 - j / 2, j % 5 == 0 ? White : Scarlet);
                        Drop(c, pole, top, 2, Sun);
                    }
                    if (beat < 0) Glint(c, home - 31, 129, 1 + f % 3, Sun);
                    break;
                case "EnemyDrownedLanternRay":
                    for (int i = 1; i <= 5; i++)
                    {
                        int age = f - 2 * i;
                        if (age < 0 || age > 23) continue;
                        var old = cue.Actor(age / 32f);
                        int u = home + Mathf.RoundToInt(height * old.X), v = Floor + Mathf.RoundToInt(height * old.Y);
                        Arc(c, u, v - 2 * i, 2 + (i & 1), 2 + (i & 1), Ice);
                        c.Pixel(u - 1, v - 2 * i - 1, White);
                    }
                    if (f < 14) Splash(c, home - height, f);
                    break;
                case "EnemyNamelessKing":
                    int w = 9 + Math.Min(12, f * 2);
                    c.Rect(home - w, 136, w * 2, 9, Black);
                    Arc(c, home, 136, w, 4, Violet);
                    if (f < 20)
                    {
                        int lid = Math.Min(12, Math.Max(0, f - 6));
                        c.Line(home + w, 136, home - w + lid * 2, 136 - lid * 3, Sun);
                        c.Line(home + w, 135, home - w + lid * 2, 135 - lid * 3, Black);
                    }
                    for (int i = -2; i <= 2; i++)
                    {
                        int rise = (f * 3 + (i + 2) * 7) % 32;
                        c.Rect(home + i * 9, 136 - rise, 1, rise, 0x13);
                        Glint(c, home + i * 9, 136 - rise, 2, Violet);
                    }
                    break;
                case "EnemySepulchralMatron":
                    // Chained censer swings in front of three lancet windows.
                    for (int i = -1; i <= 1; i++)
                    {
                        int u = home + 23 * i;
                        int open = Math.Min(8, f);
                        c.Rect(u - open, 77, 2 * open, 54, 0x03);
                        for (int j = -open; j <= open; j++)
                            c.Rect(u + j, 67 + Math.Abs(j), 1, 51 - Math.Abs(j), j == 0 ? Black : (i == 0 ? 0x23 : 0x13));
                        c.Rect(u-open, 85, 2*open, 2, Black);
                        Glint(c, u, 77, 3, White);
                    }
                    break;
                case "EnemyRoyalEngine":
                    moving = f < 21;
                    for (int j = 0; j < 2; j++) c.Rect(112, 139 + j * 5, 144, 2, 0x10);
                    for (int j = 0; j < 16; j++)
                        c.Rect(116 + j * 10 - Math.Min(f * 4, 72) % 10, 140, 3, 4, 0x07);
                    for (int i = 0; i < 6; i++)
                    {
                        int age = (f + i * 4) % 24;
                        Drop(c, Math.Min(274, x + 4 + age * 2), Math.Max(47, feet - size - age), 2 + age / 4, i % 2 == 0 ? 0x10 : 0x00);
                    }
                    break;
                case "EnemyAstralGovernor":
                    Orrery(c, x, y, f, height, false);
                    break;
                case "EnemyCrucibleRegent":
                    int door = Math.Min(28, Math.Max(0, f - 4) * 3);
                    c.Rect(home - door, 71, 2 * door, 72, Scarlet);
                    c.Rect(home - door / 2, 78, door, 65, Fire);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        c.Rect(home + door * i - 4, 68, 9, 76, Black);
                        for (int j = 72; j < 143; j += 10)
                            c.Rect(home + door * i - 2, j, 5, 2, 0x17);
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        int rise = (f * 4 + i * 9) % 64;
                        c.Rect(home + Sin(f + i * 9, door), 139 - rise, 2, 4, Sun);
                    }
                    break;
                case BloodMoonHunt.Wolf:
                    moving = f < 20;
                    if (frame < 2)
                    {
                        visible = false;
                        for (int eye = -1; eye <= 1; eye += 2)
                        {
                            c.Line(x + 3 * eye, y, x + 8 * eye, y - 2, Scarlet);
                            c.Rect(x + 4 * eye, y - 1, 2, 2, (f & 1) == 0 ? White : 0x26);
                        }
                    }
                    else if (frame < 6)
                        for (int i = 0; i < 3; i++)
                            c.Line(x + 1, y - 4 + i * 4, x + 30 + i * 5, y - 14 + i * 7, i == 1 ? Scarlet : White);
                    if (beat >= 0 && beat < 12)
                    {
                        int r = 5 + beat * 2;
                        Arc(c, x - 13, y - 8, r, r, White, 13, 7);
                        Arc(c, x - 13, y - 8, r + 4, r + 4, 0x26, 13, 7);
                    }
                    break;
                case BloodMoonHunt.Bear:
                    moving = f < 22;
                    if (beat >= 0)
                    {
                        for (int i = -1; i <= 1; i += 2)
                        {
                            int u = home + (18 + beat * 3) * i;
                            c.Line(home, Floor, u, 140, Black);
                            c.Line(u, 140, u + 6 * i, 144, Black);
                            for (int j = 0; j < 4; j++)
                            {
                                int age = beat - 2 * j;
                                if (age < 0) continue;
                                int h = (int)(Mathf.Sin(Mathf.Clamp01(age / 9f) * Mathf.PI) * 24);
                                int thorn = home + i * (22 + j * 7);
                                c.Line(thorn - 3, 142, thorn + i * 6, 142 - h, 0x19);
                                c.Line(thorn + 2, 142, thorn + i * 6, 142 - h, Green);
                            }
                        }
                    }
                    break;
                case BloodMoonHunt.Spider:
                    Web(c, home, 89, 18 + Math.Min(21, f), 0x15, frame + 1);
                    c.Line(home, 39, x, y, White);
                    c.Line(home + 4, 40, x + 1, y, 0x26);
                    break;
                case BloodMoonHunt.Bat:
                    for (int i = 1; i <= 7; i++)
                    {
                        int u = 132 + Cos(f * 2 + i * 5, f * i / 2);
                        int v = 60 + Sin(f * 2 + i * 5, Math.Min(f, 24)) + f / 2;
                        int flap = ((f+i) & 2) == 0 ? -3 : 2;
                        c.Line(u - 4, v + flap, u, v, Black);
                        c.Line(u, v, u + 4, v + flap, Black);
                        c.Rect(u - 1, v, 3, 2, Black);
                    }
                    break;
                case BloodMoonHunt.Knight:
                    moving = f < 19;
                    if (moving)
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            int u = x + 9 + i * 9;
                            c.Line(u,y-10 + i*6,u+26,y-13 + i*6,i % 2 == 0 ? 0x23 : 0x25);
                            c.Line(u, 142, u + 4, 130 - i * 4, Fire);
                        }
                    }
                    else if (beat < 14)
                    {
                        Arc(c, x - 25, y, 11 + beat, 25, White, 9 + beat/3, 11);
                        Arc(c, x - 25, y, 9 + beat, 24, Rose, 9 + beat/3, 11);
                    }
                    break;
                case BloodMoonHunt.Twins:
                    // Both figures emerge from the very same seal, then draw
                    // apart while the link between them becomes taut.
                    x = 192 + Mathf.RoundToInt((home - 192) * Mathf.SmoothStep(0, 1, (t-.18f)/.49f));
                    if (!twin)
                    {
                        int separation = 192 - x;
                        c.Line(x, y, 192 + separation, y, 0x32);
                        c.Line(x, y+1, 192 + separation, y+1, Scarlet);
                        for (int i = 0; i < 4; i++) Glint(c, x + 2 * separation * ((f + 8*i) % 32)/32, y, 2, Sun);
                        Arc(c, 192, y, 12 + separation, 22, 0x23, f, 24);
                    }
                    break;
                case BloodMoonHunt.Prophet:
                    Eye(c, home, 64, Math.Min(16, 2 + f), f, Rose);
                    for (int i = 0; i < 3; i++)
                    {
                        int a = f + 11 * i;
                        Eye(c, home + Cos(a, 28), y + Sin(a, 16), 5, f, Violet);
                    }
                    break;
                case BloodMoonHunt.King:
                    if (frame < 2) visible = false;
                    int distance = Math.Max(0, 20 - f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int u = x + side * (21 + distance * 2);
                        c.Line(u, 86, u + side * 10, 139, Wine);
                        c.Line(u, 86, u + side * 19, 135, Scarlet);
                        c.Line(u, 86, u + side * 25, 121, Fire);
                        c.Line(u, 86, u + side * 16, 76, Fire);
                        if (f > 5) Bolt(c, u + 9 * side, 55, u, 117, f/2, Rose);
                    }
                    Crown(c, home, 58 + Math.Min(f, 22) * 2, Sun);
                    break;
            }

            if (visible)
            {
                int radius = Math.Max(4, size / 3);
                c.Rect(x - radius, Floor, radius * 2, 2, Black);
                RetroCast.DrawTo(c, id, null, x, feet, size, true, time, poseAttack, false, moving, false,
                    id == "EnemyNamelessKing" ? 139 : 146);
            }

            switch (id)
            {
                case "EnemyBlockadeAdmiral":
                    int gun = home - 32 + (beat is >= 0 and <= 3 ? 4 : 0);
                    c.Rect(gun,127,23,7,Black);
                    c.Rect(gun+1,128,21,2,0x10);
                    c.Rect(gun-1,126,4,9,Black);
                    Drop(c, gun+14, 137, 6, Black);
                    Drop(c, gun+14, 137, 4, 0x17);
                    Drop(c, gun+14, 137, 1, Sun);
                    if (beat is >= 0 and < 9)
                    {
                        Shards(c, gun - 2, 130, beat, 17, Fire);
                        Drop(c, gun - 12 * beat, 130 - beat * 2, 3, Black);
                    }
                    break;
                case "EnemyDrownedLanternRay":
                    if (f >= 21) Splash(c, home, f - 21);
                    break;
                case "EnemyNamelessKing":
                    if (f < 24)
                    {
                        c.Rect(home-21,138,42,6,0x07);
                        c.Rect(home-21,138,42,2,Sun);
                        c.Rect(home-2,137,5,5,Violet);
                    }
                    break;
                case "EnemySepulchralMatron":
                    int censer = x - 15 + Sin(f, 18);
                    c.Line(x, y - 4, censer, feet - 10, Sun);
                    Stamp(c, censer-4, feet-11, "...+++.../..aabaa../.baabaaab/bbbbbbbbb/.#aaaaa#./..#####..", 0x17, Sun);
                    for (int i = 0; i < 5; i++)
                        Glint(c, censer + Sin(f + i * 3, 9), feet - 13 - (f + i * 8) % 39, 1+i%2, Mist);
                    break;
                case "EnemyRoyalEngine":
                    if (beat >= 0)
                        for (int i = 0; i < 5; i++)
                        {
                            int age = (beat + i * 3) % 12;
                            c.Line(x-19-age,141-age, x-19-2*age, 141-2*age, i%2 == 0 ? Sun : Fire);
                        }
                    break;
                case "EnemyAstralGovernor":
                    Orrery(c, x, y, f, height, true);
                    break;
                case "EnemyCrucibleRegent":
                case BloodMoonHunt.Bear:
                case BloodMoonHunt.King:
                    if (beat >= 0 && beat < 10)
                    {
                        Arc(c, home, 141, beat * 6 + 8, 2 + beat/2, id == BloodMoonHunt.Bear ? Green : Sun);
                        Shards(c, home, 136, beat, 29, Fire);
                    }
                    break;
            }
        }

        private static void Splash(NesCanvas c, int x, int f)
        {
            Arc(c, x, Floor - 3, 5 + f * 3, 4, Ice, 16, 16);
            for (int i = -4; i <= 4; i++)
            {
                int rise = Math.Max(0, Sin(f + 3, 14 - Math.Abs(i))) * 2;
                int u = x + i * (2 + f / 2);
                c.Line(u, 143 - rise, u - i, 143 - rise * 2 / 3, Ice);
                c.Rect(u, 141 - rise, 2, 2, White);
            }
        }

        private static void Orrery(NesCanvas c, int x, int y, int f, int height, bool front)
        {
            int r = height / 2 + 25 - Math.Min(16, f);
            Arc(c, x, y, r, r / 3, Sun, front ? 0 : 16, 16);
            if (!front) Arc(c, x, y, r, r, Mist);
            for (int k = 0; k < 3; k++)
            {
                int a = 2 * f + 11 * k, h = Sin(a, r / 3);
                if ((h >= 0) != front) continue;
                Drop(c, x + Cos(a, r), y + h, k + 2, Black);
                Drop(c, x + Cos(a, r), y + h, k + 1, k == 0 ? Sun : Ice);
            }
            if (front) Shards(c, x, y, f - 16, r + 12, Mist, 12);
        }

        internal static void Eye(NesCanvas c, int x, int y, int r, int f, int color)
        {
            int h = f % 15 == 0 ? 1 : r / 2;
            for (int i = -r; i <= r; i++)
            {
                int size = h - h * i * i / (r * r);
                c.Rect(x + i, y - size - 1, 1, 2 * size + 3, Black);
                c.Rect(x + i, y - size, 1, 2 * size + 1, color);
            }
            c.Rect(x - 1, y - h, 3, h * 2 + 1, Black);
            c.Pixel(x - 1, y - 1, White);
        }

        internal static void Web(NesCanvas c, int x, int y, int r, int color, int spokes)
        {
            for (int k = 0; k < Math.Min(spokes, 8); k++)
            {
                int a = k * 4;
                c.Line(x, y, x + Cos(a, r), y + Sin(a, r), color);
                for (int j = 1; j <= 3; j++)
                {
                    int radius = j * r / 4, u = x + Cos(a + 2, radius - 2), v = y + Sin(a + 2, radius - 2);
                    c.Line(x + Cos(a, radius), y + Sin(a, radius), u, v, color);
                    c.Line(u, v, x + Cos(a + 4, radius), y + Sin(a + 4, radius), color);
                }
            }
        }

        internal static void Crown(NesCanvas c, int x, int y, int color) =>
            Stamp(c, x - 10, y - 6,
                "..........+........../.+.......+a+.......+./.aa......aaa......aa./.aaa....aaaaa....aaa./" +
                "..aaaa.aaabaaa.aaaa../..aaaaaaabbbaaaaaaa../...aaaaaabbbaaaaaa.../...aaaaaaabaaaaaaa.../" +
                "...###############.../...+aaaaaaaaaaaaa+...", color, Scarlet);
    }
}
