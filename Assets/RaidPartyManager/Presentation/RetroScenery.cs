using System;

namespace RaidPartyManager.Presentation
{
    // The whole set is built on the 256 x 240 playfield. The last visible row of the
    // terrain is also the common baseline for the cast. All inks are 2C02 indices.
    internal static partial class RetroScenery
    {
        private const int Black = 0x0f, White = 0x30, Ground = 145;

        internal static void Draw(NesCanvas c, string scene, int floor, float time)
        {
            int t = (int)(time * 8f);
            switch (scene)
            {
                case "MainMenu": Harbour(c, t, true); return;
                case "DockShop": Shop(c, t); return;
                case "Tavern": Tavern(c, t); return;
                case "TalentMarket": Guild(c, t); return;
                case "Town": Town(c, floor, t); return;
                case "Camp": Camp(c, floor, t); return;
                case "EventSelect": Road(c, floor, t); return;
                case "BattlePrototype": floor = 1; break;
                case "WhisperingGraveyard": floor = 2; break;
                case "ClockworkCapital": floor = 3; break;
                case "BloodMoonHunt": floor = 4; break;
            }
            switch (floor)
            {
                case 2: Cemetery(c, t); break;
                case 3: Foundry(c, t); break;
                case 4: Hunt(c, t); break;
                default: Harbour(c, t, false); break;
            }
        }

        // Stamp a monochrome 8 x 8 character, most significant pixel first.
        private static void Tile(NesCanvas c, int x, int y, int ink, ulong tile)
        {
            for (int j = 0; j < 8; j++, tile <<= 8)
            {
                int row = (int)(tile >> 56);
                for (int i = 0; i < 8; i++)
                    if ((row & (128 >> i)) != 0) c.Pixel(x + i, y + j, ink);
            }
        }

        private static void Disk(NesCanvas c, int x, int y, int radius, int ink)
        {
            for (int j = -radius; j <= radius; j++)
            {
                int dx = (int)Math.Sqrt(radius * radius - j * j);
                c.Rect(x - dx, y + j, 2 * dx + 1, 1, ink);
            }
        }

        private static void Sky(NesCanvas c, int floor, int t, bool menu = false)
        {
            bool dark = floor == 2 || floor == 4 || menu;
            int sky = menu ? 0x01 : floor == 2 ? 0x02 : floor == 3 ? 0x27 : floor == 4 ? 0x05 : 0x21;
            c.Clear(sky);
            if (dark)
            {
                for (int i = 0; i < 40; i++)
                {
                    int x = (i * 101 + 19) & 255;
                    int y = 16 + (i * i * 11 + 7 * i) % 63;
                    if (((i * 11 + t) & 31) < 2)
                        Tile(c, x - 3, y - 3, 0x37, 0x0010107c10100000);
                    else c.Pixel(x, y, floor == 4 ? 0x26 : 0x31);
                }
            }
            int moonX = menu ? 226 : floor == 2 ? 62 : floor == 3 ? 187 : floor == 4 ? 132 : 209;
            int moonY = menu ? 38 : floor == 4 ? 60 : 48;
            int r = floor == 4 ? 35 : floor == 3 ? 23 : 17;
            int shade = floor == 4 ? 0x16 : floor == 3 ? 0x28 : 0x31;
            Disk(c, moonX, moonY, r + 2, shade);
            Disk(c, moonX, moonY, r, floor == 4 ? 0x26 : floor == 3 ? 0x37 : White);
            if (dark)
            {
                Disk(c, moonX + 7, moonY + 5, 4, shade);
                Disk(c, moonX + 2, moonY + 10, 2, shade);
                Disk(c, moonX - 6, moonY - 9, 2, shade);
            }
            int cloud = menu ? 0x11 : dark ? (floor == 4 ? 0x06 : 0x12) : floor == 3 ? 0x28 : 0x31;
            int crest = menu ? 0x1c : dark ? (floor == 4 ? 0x16 : 0x13) : floor == 3 ? 0x37 : White;
            for (int i = 0; i < 6; i++)
            {
                int x = ((i * 93 + t / (menu ? 4 : 6)) % 336) - 64;
                int y = 27 + (i * 17) % 41;
                if (menu) y += 44;
                c.Rect(x, y + 8, 60, 2, cloud);
                c.Rect(x + 9, y + 5, 45, 3, cloud);
                c.Rect(x + 16, y + 2, 19, 3, cloud);
                c.Rect(x + 20, y, 11, 2, crest);
                c.Rect(x + 36, y + 4, 11, 2, crest);
                c.Rect(x + 4, y + 12, 17, 1, cloud);
            }
        }

        private static void Hills(NesCanvas c, int horizon, int ink, int light, int offset)
        {
            for (int x = 0; x < 256; x += 2)
            {
                int a = x + offset;
                int slope = Math.Abs((a & 63) - 30) / 2;
                int tooth = Math.Abs(((a + 8) & 31) - 14) / 3;
                int y = horizon + slope + tooth + (((a >> 5) & 3) * 3);
                c.Rect(x, y, 2, 102, ink);
                if ((a & 63) < 30) c.Rect(x, y, 2, 2 + tooth, light);
            }
        }

        private static void Water(NesCanvas c, int y, int t, bool night)
        {
            c.Rect(0, y, 256, Ground - y, night ? 0x01 : 0x11);
            c.Rect(0, y, 256, 5, night ? 0x11 : 0x1c);
            for (int j = 0; j < 10; j++)
            {
                int crest = y + 2 + 4 * j;
                int scroll = ((j % 2 == 0 ? t : -t) + 19 * j) & 63;
                for (int x = scroll - 64; x < 256; x += 64)
                {
                    c.Rect(x, crest, 9, 1, night ? 0x11 : 0x2c);
                    c.Rect(x + 13, crest, 3, 1, night ? 0x11 : 0x2c);
                    c.Rect(x + 28, crest + 1, 16, 1, night ? 0x0c : 0x1c);
                    if (((j + t / 3) & 3) == 0) c.Rect(x + 4, crest - 1, 4, 1, 0x31);
                }
                int glimmer = 215 + ((j * 29 + t / 2) & 15);
                c.Rect(glimmer, crest, (j * 7) % 11 + 3, 1, night ? 0x37 : White);
            }
        }

        private static void Pennant(NesCanvas c, int x, int y, int t)
        {
            int lift = t / 2 & 1;
            c.Rect(x, y, 1, 13, Black);
            c.Rect(x + 1, y, 6, 5, 0x16);
            c.Rect(x + 6, y + lift, 5, 4, 0x16);
            c.Rect(x + 1, y, 5, 1, 0x27);
            c.Rect(x + 1, y + 2, 4, 1, 0x37);
        }

        private static void Harbour(NesCanvas c, int t, bool menu)
        {
            Sky(c, 1, t, menu);
            Hills(c, menu ? 79 : 55, menu ? 0x01 : 0x11, menu ? 0x11 : 0x31, menu ? t / 5 : 0);
            int tide = menu ? 110 : 99;
            int far = menu ? (t / 2) & 255 : 0;
            for (int i = -1; i <= 9; i++)
            {
                int x = 32 * i - (far & 31);
                int h = 8 + ((i + far / 32 + 8) * 7 & 15);
                c.Rect(x, tide - h, 32, h, 0x0c);
                c.Rect(x - 1, tide - h, 30, 2, 0x1c);
                for (int n = 0; n < 3; n++)
                    c.Rect(x + 3 + n * 9, tide - h + 5, 3, 3, (i + n) % 2 == 0 ? 0x37 : 0x11);
            }
            Water(c, tide, t, menu);
            for (int i = 0; i < 2; i++)
            {
                int x = 38 + 288 * i - (menu ? t % 288 : 0);
                Beacon(c, x, tide, t);
                int shipX = 182 + 352 * i - (menu ? 2 * t % 352 : 0);
                Ship(c, shipX, tide + 10 + ((t >> 2) & 1), t, menu ? 31 : 51);
            }
            for (int i = 0; i < 3; i++)
                Tile(c, ((t * 2 + i * 11 + 75) % 272) - 8, (menu ? 84 : 39) - i * 4,
                    menu ? 0x31 : Black, ((t / 2 + i) & 1) == 0 ? 0x0081422418000000UL : 0x0000006699000000UL);
            Deck(c, menu ? 3 * t : 0);
            int drift = menu ? (3 * t % 288) : 0;
            for (int i = -1; i < 3; i++)
            {
                int x = 8 + i * 144 - drift;
                if (!menu && i != 0) continue;
                if (x < -50 || x > 255) continue;
                Crate(c, x, 127);
                if ((i & 1) == 0) Crate(c, x + 18, 127);
            }
        }

        private static void Beacon(NesCanvas c, int x, int y, int t)
        {
            if (x < -37 || x > 290) return;
            for (int i = 0; i < 4; i++)
            {
                c.Rect(x - i - 6, y - 36 + i * 9, 13 + 2 * i, 9, Black);
                c.Rect(x - i - 5, y - 36 + i * 9, 11 + i * 2, 9, (i & 1) == 0 ? White : 0x16);
                c.Rect(x + i + 2, y - 36 + i * 9, 4, 9, (i & 1) == 0 ? 0x11 : Black);
            }
            c.Rect(x - 8, y - 51, 17, 15, Black);
            c.Rect(x - 10, y - 39, 21, 3, Black);
            c.Rect(x - 5, y - 48, 11, 8, (t & 7) < 2 ? White : 0x37);
            c.Rect(x + 1, y - 48, 1, 8, Black);
            for (int i = 0; i <= 4; i++) c.Rect(x - i * 2, y - 56 + i, 4 * i + 1, 1, 0x16);
            c.Rect(x - 22, y - 3, 44, 6, 0x0c);
            c.Rect(x - 17, y - 5, 33, 3, Black);
            if ((t & 7) < 2) c.Rect(x + 9, y - 45, 13, 1, 0x37);
        }

        private static void Ship(NesCanvas c, int x, int y, int t, int height)
        {
            if (x < -39 || x > 294) return;
            int top = y - height;
            c.Rect(x - 1, top, 3, height - 2, 0x07);
            Pennant(c, x, top - 7, t);
            c.Line(x, top, x - 33, y - 9, 0x07);
            c.Line(x, top, x + 32, y - 10, 0x07);
            for (int i = 0; i < height - 13; i++)
            {
                int w = (height - 13 - i) * 21 / (height - 13);
                c.Rect(x - w - 4, y - i - 13, w + 1, 1, 0x37);
                c.Rect(x + 3, y - i - 13, w + 2, 1, White);
                c.Rect(x + w + 2, y - i - 13, 3, 1, 0x31);
            }
            c.Rect(x - 23, y - 4, 47, 5, Black);
            c.Rect(x - 28, y - 8, 57, 5, 0x07);
            c.Rect(x - 33, y - 11, 67, 4, Black);
            c.Rect(x - 30, y - 10, 61, 2, 0x27);
            for (int i = -2; i <= 2; i++) c.Rect(x + i * 9, y - 6, 2, 2, 0x37);
            c.Rect(x - 25, y, 51, 1, 0x31);
        }

        private static void Pine(NesCanvas c, int x, int y, int size, int ink, int rim)
        {
            c.Rect(x - 1, y - size, 3, size, ink);
            for (int tier = 0; tier < 4; tier++)
            {
                int top = y - size + tier * size / 5;
                int width = size / 7 + tier;
                for (int i = 0; i < width; i++)
                {
                    c.Rect(x - i, top + i * 2, 2 * i + 1, 2, ink);
                    if ((i & 3) != 0) c.Rect(x - i, top + i * 2, 2, 2, rim);
                }
            }
        }

        private static void Forest(NesCanvas c, int y, int ink, int rim, int seed)
        {
            c.Rect(0, y - 9, 256, Ground - y + 9, ink);
            for (int i = 0; i <= 16; i++)
                Pine(c, i * 16, y, 21 + ((i * 13 + seed) & 15), ink, rim);
        }

        private static void Spire(NesCanvas c, int x, int y, int h, int color, int lit)
        {
            c.Rect(x - 7, y - h, 15, h, color);
            for (int i = 0; i < 11; i++) c.Rect(x - i, y - h - 21 + 2 * i, i * 2 + 1, 2, color);
            c.Rect(x, y - h - 27, 1, 8, color);
            c.Rect(x - 3, y - h - 24, 7, 1, color);
            for (int i = 4; i < h - 8; i += 14)
            {
                c.Rect(x - 4, y - h + i, 2, 6, lit);
                c.Rect(x + 2, y - h + i, 2, 6, lit);
            }
        }

        private static void Cemetery(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            Hills(c, 72, 0x03, 0x13, 9);
            Forest(c, 112, 0x01, 0x12, 8);
            // Narrow lancet windows and a rose window above the nave.
            Spire(c, 163, 105, 41, Black, 0x38);
            Spire(c, 205, 105, 58, Black, 0x38);
            for (int i = 0; i < 23; i++) c.Rect(184 - i, 52 + i, 1 + 2 * i, 1, Black);
            c.Rect(162, 74, 45, 31, Black);
            Disk(c, 184, 71, 7, 0x13);
            Disk(c, 184, 71, 5, 0x38);
            c.Rect(178, 70, 13, 2, Black);
            c.Rect(183, 65, 2, 12, Black);
            Disk(c, 184, 93, 7, 0x03);
            c.Rect(177, 93, 15, 12, 0x03);
            for (int i = 0; i < 4; i++)
                Tile(c, (87 + i * 9 - t * 2 & 255), 37 + i * 5 + (t / 3 & 1), Black,
                    ((i + t / 2) & 1) == 0 ? 0x0081c35a7e240000UL : 0x000000245ac38100UL);
            for (int x = 0; x < 256; x += 8)
            {
                c.Rect(x, 107, 8, 1, 0x13);
                c.Rect(x, 116, 8, 1, 0x13);
                c.Rect(x + 3, 102, 1, 23, 0x13);
                c.Rect(x + 2, 103, 3, 2, 0x13);
            }
            c.Rect(0, 125, 256, 20, 0x02);
            for (int x = 6; x < 256; x += 33)
            {
                int y = 118 + (x * 7 % 13);
                Disk(c, x, y - 9, 6, 0x13);
                c.Rect(x - 6, y - 9, 13, 12, 0x13);
                c.Rect(x - 6, y - 10, 2, 12, 0x23);
                c.Rect(x, y - 11, 1, 8, 0x01);
                c.Rect(x - 2, y - 8, 5, 1, 0x01);
                c.Rect(x - 8, y + 2, 17, 3, Black);
            }
            for (int i = 0; i < 8; i++)
            {
                int x = (i * 47 + t) % 336 - 67;
                int y = 110 + 4 * i;
                c.Rect(x, y, 38, 1, 0x12);
                c.Rect(x + 18, y + 1, 50, 1, 0x12);
            }
            Stone(c, true);
        }

        private static void Smoke(NesCanvas c, int x, int y, int t, int ink)
        {
            for (int i = 0; i < 3; i++)
            {
                int age = (t + i * 8) % 24;
                Disk(c, x + age / 2 + (age / 4 & 1), y - age, 1 + age / 7, ink);
            }
        }

        private static void Foundry(NesCanvas c, int t)
        {
            Sky(c, 3, t);
            for (int x = 0; x < 256; x += 16)
            {
                int y = 48 + (x * 7 / 8 % 29);
                c.Rect(x, y, 16, 84, 0x17);
                c.Rect(x + 1, y - 3, 9, 4, 0x17);
                c.Rect(x + 2, y, 2, 46, 0x27);
                for (int j = y + 4; j < 91; j += 7) c.Rect(x + 6, j, 6, 2, 0x38);
            }
            for (int i = 0; i < 5; i++)
            {
                int x = 12 + 47 * i;
                int y = 40 + i * 23 % 31;
                Smoke(c, x, y - 3, t + i * 3, 0x10);
                c.Rect(x - 5, y, 11, 76, 0x07);
                c.Rect(x - 4, y, 2, 76, 0x17);
                for (int j = y; j < 103; j += 18) c.Rect(x - 7, j, 15, 4, Black);
            }
            // Iron viaduct, with a clock wound by the two visible cogs.
            c.Rect(0, 82, 256, 6, 0x0c);
            c.Rect(0, 88, 256, 57, Black);
            for (int x = 16; x < 256; x += 32)
            {
                Disk(c, x, 105, 12, 0x0c);
                c.Rect(x - 12, 105, 25, 24, 0x0c);
                c.Rect(x - 13, 83, 4, 1, 0x37);
                c.Rect(x - 16, 76, 2, 7, Black);
            }
            c.Rect(0, 76, 256, 1, Black);
            // A hanging conduit below the bridge and a chimney cap on the tower.
            c.Rect(0, 112, 256, 5, 0x07);
            c.Rect(0, 112, 256, 1, 0x17);
            for (int x = 4; x < 256; x += 32)
                c.Rect(x, 111, 3, 7, 0x00);
            c.Rect(95, 46, 66, 82, Black);
            c.Rect(99, 48, 58, 79, 0x0c);
            c.Rect(91, 43, 74, 5, Black);
            c.Rect(94, 43, 68, 2, 0x37);
            for (int i = 0; i < 15; i++) c.Rect(126 - 2 * i, 28 + i, 5 + i * 4, 1, 0x0c);
            Pennant(c, 128, 18, t);
            Disk(c, 128, 65, 23, Black);
            Disk(c, 128, 65, 21, 0x27);
            Disk(c, 128, 65, 18, 0x37);
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                c.Rect(127 + (int)(16 * Math.Cos(a)), 64 + (int)(16 * Math.Sin(a)), 2, 2, 0x07);
            }
            double minute = t / 3 % 60 * Math.PI / 30;
            c.Line(128, 65, 120, 60, Black);
            c.Line(128, 65, 128 + (int)(13 * Math.Sin(minute)), 65 - (int)(13 * Math.Cos(minute)), Black);
            Disk(c, 128, 65, 2, 0x16);
            for (int i = 0; i < 2; i++)
            {
                int x = 114 + 27 * i;
                for (int j = 0; j < 8; j++)
                {
                    double a = (j + (t % 16) / 16.0 * (i == 0 ? 1 : -1)) * Math.PI / 4;
                    int dx = (int)Math.Round(11.5 * Math.Cos(a)), dy = (int)Math.Round(11.5 * Math.Sin(a));
                    c.Rect(x - 2 + dx, 104 + dy, 5, 5, 0x17);
                    c.Rect(x - 1 + dx, 104 + dy, 3, 1, 0x27);
                }
                Disk(c, x, 106, 10, 0x17);
                Disk(c, x, 106, 6, Black);
                Disk(c, x, 106, 3, 0x27);
                c.Pixel(x - 1, 105, 0x37);
            }
            for (int x = 0; x < 256; x += 16)
            {
                c.Rect(x, 129, 16, 4, 0x0c);
                c.Rect(x, 144, 16, 96, 0x0c);
                c.Rect(x, 145, 16, 2, 0x27);
                c.Rect(x, 151, 16, 4, Black);
                c.Rect(x, 147, 1, 5, Black);
                c.Rect(x + 3, 148, 2, 2, 0x10);
                c.Rect(x + 12, 148, 2, 2, 0x10);
                for (int j = 0; j < 5; j++) c.Rect(x + j, 155 + j, 8, 1, 0x07);
            }
        }

        private static void Hunt(NesCanvas c, int t)
        {
            Sky(c, 4, t);
            Hills(c, 68, 0x06, 0x16, 18);
            Spire(c, 47, 114, 46, Black, 0x26);
            Spire(c, 66, 114, 31, Black, 0x26);
            Forest(c, 124, Black, 0x06, 13);
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? 9 : 246;
                int d = i == 0 ? 1 : -1;
                Pine(c, x, 138, 108, Black, 0x06);
                Pine(c, x + 17 * d, 138, 62, Black, 0x06);
                for (int j = 0; j < 9; j++)
                {
                    int thorn = x + d * j * 6;
                    c.Line(thorn, 144, thorn - 9 * d, 128 + j, 0x16);
                    c.Line(thorn, 140, thorn + 6 * d, 134 + j, 0x06);
                }
            }
            for (int i = 0; i < 32; i++)
            {
                int x = (i * 73 + t / 2) & 255;
                int y = 144 - ((i * 39 + t) & 63);
                c.Pixel(x, y, (i & 1) == 0 ? 0x27 : 0x16);
            }
            c.Rect(0, Ground, 256, 96, 0x06);
            for (int x = 0; x < 256; x += 8)
            {
                Tile(c, x, 139, 0x16, 0x004480a5997effff);
                Tile(c, x, 146, Black, 0x0036c30108240108);
            }
        }

        private static void Road(NesCanvas c, int floor, int t)
        {
            Sky(c, floor, t);
            bool dusk = floor == 2 || floor == 4;
            int trees = floor == 4 ? 0x06 : floor == 2 ? 0x01 : floor == 3 ? 0x07 : 0x0a;
            int edge = dusk ? (floor == 4 ? 0x16 : 0x13) : floor == 3 ? 0x17 : 0x1a;
            Hills(c, 63, trees, edge, 13);
            if (floor == 1) Beacon(c, 151, 99, t);
            else
            {
                Spire(c, 135, 101, 27, Black, 0x27);
                Spire(c, 160, 101, 43, Black, 0x27);
            }
            Forest(c, 117, trees, edge, 7);
            c.Rect(0, 113, 256, 127, trees);
            for (int i = 0; i < 50; i++)
            {
                int y = 100 + i;
                int half = 2 + i * i / 49;
                int centre = 127 + (int)(Math.Cos(i * .145) * 19);
                c.Rect(centre - half - 2, y, half * 2 + 4, 1, edge);
                c.Rect(centre - half, y, half * 2, 1, dusk ? 0x00 : 0x27);
                if ((i & 3) == 2) c.Rect(centre + i / 4, y, 4, 1, dusk ? 0x10 : 0x37);
            }
            for (int i = 0; i < 6; i++)
            {
                int x = 15 + (i % 3) * 24;
                Pine(c, i < 3 ? x : 255 - x, 142 - i % 3 * 8, 103 - i % 3 * 21, Black, trees);
            }
            Stone(c, dusk);
        }

        private static void Town(NesCanvas c, int floor, int t)
        {
            Sky(c, floor, t);
            int roof = floor == 4 ? 0x05 : floor == 3 ? 0x07 : floor == 2 ? 0x02 : 0x16;
            int foliage = floor == 2 ? 0x02 : 0x0a;
            Hills(c, 66, foliage, 0x10, 19);
            for (int i = 0; i < 4; i++)
            {
                int x = 5 + 63 * i, y = 66 - (i & 1) * 8;
                c.Rect(x, y + 9, 55, 130 - y, Black);
                c.Rect(x + 2, y + 11, 51, 111 - y, floor == 2 ? 0x10 : 0x37);
                c.Rect(x + 4, y + 11, 2, 111 - y, 0x17);
                c.Rect(x + 49, y + 11, 2, 111 - y, 0x17);
                c.Rect(x, y + 31, 55, 3, 0x07);
                c.Rect(x + 37, y - 22, 8, 22, 0x07);
                c.Rect(x + 36, y - 25, 10, 4, Black);
                Smoke(c, x + 39, y - 26, t + i * 5, 0x31);
                // Three staggered courses of scalloped roof tiles.
                for (int j = 0; j < 4; j++)
                {
                    int start = x + 8 - 4 * j, top = y - 12 + 6 * j;
                    int span = 40 + 8 * j;
                    c.Rect(start, top, span, 7, Black);
                    c.Rect(start + 1, top, span - 2, 5, roof);
                    for (int k = 0; k < span; k += 8)
                        c.Rect(start + k + 1, top, 5, 1, floor == 2 ? 0x31 : 0x27);
                }
                if (i == 0) Pennant(c, x + 18, y - 25, t);
                for (int j = 0; j < 2; j++)
                {
                    int wx = x + 7 + 30 * j;
                    c.Rect(wx, y + 17, 11, 11, Black);
                    Tile(c, wx + 2, y + 18, 0x37, 0xe7e7e700e7e7e7e7);
                    c.Rect(wx - 1, y + 28, 13, 2, 0x17);
                    Tile(c, wx + 2, 115, foliage, 0x00104a5a7eff7e3c);
                }
                c.Rect(x + 18, y + 36, 19, 92 - y, Black);
                c.Rect(x + 20, y + 37, 14, 88 - y, 0x07);
                c.Rect(x + 22, y + 39, 1, 85 - y, 0x17);
                c.Rect(x + 28, y + 39, 1, 85 - y, 0x17);
                c.Rect(x + 31, 114, 2, 2, 0x37);
                if (i == 1)
                {
                    // The shop has a striped sunshade, unlike the other three doorways.
                    for (int n = 0; n < 9; n++)
                    {
                        int color = n % 2 == 0 ? 0x16 : 0x37;
                        c.Rect(x + 5 + n * 5, y + 33, 5, 6, color);
                        c.Rect(x + 6 + n * 5, y + 39, 3, 1, color);
                    }
                }
                if (i == 3)
                {
                    c.Line(x + 4, 112, x + 15, y + 35, 0x17);
                    c.Line(x + 50, 112, x + 39, y + 35, 0x17);
                }
                // Guild shield, shop coin, camp tent, tavern mug.
                c.Rect(x + 20, y + 13, 15, 16, Black);
                c.Rect(x + 21, y + 14, 13, 14, roof);
                ulong motif = i == 0 ? 0xff99bd9981422418UL : i == 1 ? 0x3c7ee7e7e7e77e3cUL :
                    i == 2 ? 0x18183c3c6666c3ffUL : 0x7cfc7f7d7d7f7c38UL;
                Tile(c, x + 24, y + 17, 0x37, motif);
            }
            c.Rect(0, 128, 256, 18, 0x00);
            for (int i = 0; i < 4; i++) c.Rect(i * 63 + 15, 128, 33, 3, 0x10);
            Stone(c, false);
        }

        private static void Camp(NesCanvas c, int floor, int t)
        {
            int leaves = floor == 4 ? 0x06 : floor == 3 ? 0x07 : floor == 2 ? 0x02 : 0x0c;
            Sky(c, floor == 1 ? 2 : floor, t);
            Hills(c, 70, floor > 2 ? 0x06 : 0x01, floor > 2 ? 0x16 : 0x12, 26);
            Forest(c, 108, leaves, floor > 2 ? 0x16 : 0x01, 3);
            c.Rect(0, 113, 256, Ground - 113, 0x07);
            for (int x = 0; x < 256; x += 8)
                Tile(c, x, 108, leaves, 0x000440529abf7eff);
            for (int i = 0; i < 4; i++)
                Pine(c, i < 2 ? 12 + 23 * i : 242 - 19 * (i - 2), 115, 93 - 21 * (i & 1), Black, leaves);
            // Rope, two joined tent sheets and an open tent flap.
            c.Line(20, 120, 56, 64, 0x27);
            c.Line(56, 64, 105, 117, 0x27);
            for (int y = 0; y < 49; y++)
            {
                int w = y / 2;
                c.Rect(57 - w, 66 + y, 31 + 2 * w, 1, 0x17);
                c.Rect(57 - w, 66 + y, 1 + 2 * w, 1, 0x27);
                c.Rect(57 - y / 4, 66 + y, 1 + y / 2, 1, Black);
            }
            c.Rect(55, 65, 33, 2, 0x37);
            c.Rect(55, 61, 2, 57, 0x07);
            Crate(c, 198, 104);
            Crate(c, 216, 107);
            c.Rect(0, Ground, 256, 96, Black);
            for (int x = 0; x < 256; x += 16)
            {
                c.Rect(x, Ground, 13, 2, 0x17);
                Tile(c, x, 134 + (x / 2 % 7), 0x17, 0x0000304007003000);
            }
            for (int i = 0; i < 6; i++) Disk(c, 110 + i * 7, 126 + (i & 1) * 2, 4, 0x17);
            Fire(c, 128, 124, t);
        }

        private static void Fire(NesCanvas c, int x, int y, int t)
        {
            c.Rect(x - 15, y, 30, 4, 0x07);
            for (int i = -2; i <= 2; i++)
            {
                int height = 25 - Math.Abs(i) * 6 + ((t + i * 17) * 3 & 7);
                for (int j = 0; j < height; j++)
                {
                    int radius = 6 - 6 * j / height;
                    int dx = x + i * 5 + ((t + j / 5) & 3);
                    c.Rect(dx - radius, y - j, 2 * radius, 1, i % 2 == 0 ? 0x16 : 0x27);
                }
            }
            for (int j = 0; j < 17; j++)
            {
                int width = 11 - 2 * j / 3, x0 = x - width + ((j / 4 + t) & 3);
                c.Rect(x0, y - j, width * 2, 1, 0x27);
                if (j < 8) c.Rect(x0 + 4, y - j, width, 1, 0x37);
            }
            for (int i = 0; i < 4; i++)
                c.Pixel(x + (i * 11 + t / 2 & 15) - 8, y - 18 - ((i * 9 + t) & 31), 0x37);
        }

        private static void Interior(NesCanvas c, bool stone)
        {
            c.Clear(Black);
            for (int j = 0; j < 16; j++)
                for (int x = -(j & 1) * 12; x < 256; x += 24)
                {
                    int y = j * 8;
                    c.Rect(x, y, 23, 7, stone ? 0x0c : 0x07);
                    if ((j + x / 4) % 3 == 0)
                        c.Rect(x + 2, y + 1, 7, 1, stone ? 0x1c : 0x17);
                }
            c.Rect(0, 128, 256, 17, stone ? 0x0c : 0x07);
            if (stone) Stone(c, false);
            else Deck(c, 0);
        }

        private static void Shop(NesCanvas c, int t)
        {
            Interior(c, false);
            Disk(c, 128, 53, 31, Black);
            Disk(c, 128, 53, 29, 0x27);
            Disk(c, 128, 53, 26, 0x11);
            Disk(c, 140, 44, 6, White);
            for (int j = 0; j < 4; j++)
                c.Rect(111 + (j * 11 + t) % 15, 58 + j * 4, 15, 1, 0x31);
            c.Rect(126, 26, 4, 54, Black);
            c.Rect(101, 52, 54, 3, Black);
            for (int side = 0; side < 2; side++)
            {
                int x = 3 + 167 * side;
                c.Rect(x, 29, 83, 66, Black);
                for (int j = 0; j < 3; j++)
                {
                    int y = 47 + j * 21;
                    c.Rect(x, y, 83, 3, 0x17);
                    c.Rect(x, y, 83, 1, 0x27);
                    for (int k = 0; k < 6; k++)
                    {
                        int bx = x + 7 + 12 * k;
                        int dye = (k + j) % 3 == 0 ? 0x1c : (k + j) % 3 == 1 ? 0x16 : 0x19;
                        if (j == side)
                        {
                            c.Rect(bx, y - 14, 9, 14, dye);
                            c.Rect(bx + 1, y - 13, 1, 11, 0x37);
                            c.Rect(bx, y - 10, 9, 2, 0x27);
                        }
                        else
                        {
                            c.Rect(bx + 2, y - 13, 4, 7, dye);
                            c.Rect(bx + 1, y - 14, 6, 2, 0x37);
                            Tile(c, bx, y - 8, dye, 0x3c7effffffffff7e);
                            c.Rect(bx + 1, y - 6, 2, 3, 0x37);
                        }
                    }
                }
                if ((t % 24) < 3) Tile(c, x + 7 + (t / 24 % 6) * 12, 36, White, 0x10107c3810000000);
            }
            c.Rect(0, 95, 256, 33, Black);
            c.Rect(0, 95, 256, 5, 0x17);
            c.Rect(0, 95, 256, 1, 0x37);
            for (int x = 0; x < 256; x += 16)
            {
                c.Rect(x, 102, 15, 24, 0x07);
                c.Rect(x + 2, 103, 1, 18, 0x17);
                c.Rect(x + 6, 105, 3, 2, 0x27);
            }
        }

        private static void Tavern(NesCanvas c, int t)
        {
            Interior(c, false);
            c.Rect(86, 16, 84, 116, 0x00);
            for (int j = 0; j < 8; j++)
                c.Rect(86, 22 + j * 8, 84, 1, 0x2d);
            Disk(c, 128, 98, 34, Black);
            c.Rect(94, 98, 69, 30, Black);
            c.Rect(80, 53, 96, 6, Black);
            c.Rect(80, 53, 96, 3, 0x17);
            Disk(c, 128, 35, 13, Black);
            Disk(c, 128, 35, 11, 0x27);
            Disk(c, 128, 35, 9, 0x07);
            Tile(c, 124, 30, 0x37, 0x7efc7f7d7d7f7c38);
            for (int i = 0; i < 2; i++)
            {
                int x = 97 + i * 60;
                c.Rect(x, 44, 3, 9, 0x37);
                Disk(c, x + 1, 41, 2, 0x27);
                c.Rect(x + (t / 2 & 1), 39, 1, 4, 0x38);
            }
            Fire(c, 128, 121, t);
            c.Rect(83, 128, 90, 4, 0x10);
            for (int i = 0; i < 2; i++)
            {
                int x = 39 + 177 * i;
                Disk(c, x, 55, 23, Black);
                Disk(c, x, 55, 20, 0x27);
                c.Rect(x - 20, 55, 41, 25, 0x27);
                for (int j = -1; j <= 1; j++)
                {
                    c.Rect(x + j * 10 - 1, 34, 3, 46, Black);
                    c.Rect(x - 20, 55 + j * 9, 41, 2, Black);
                }
                c.Rect(x - 26, 79, 53, 5, Black);
                for (int j = 0; j < 2; j++)
                {
                    int bx = x - 29 + 31 * j;
                    c.Rect(bx, 93, 29, 39, Black);
                    for (int k = 0; k < 5; k++) c.Rect(bx + 2 + 5 * k, 95, 4, 35, 0x17);
                    c.Rect(bx, 101, 29, 4, 0x00);
                    c.Rect(bx, 121, 29, 4, 0x00);
                    c.Rect(bx, 101, 29, 1, 0x10);
                    c.Rect(bx, 121, 29, 1, 0x10);
                }
            }
        }

        private static void Guild(NesCanvas c, int t)
        {
            Interior(c, true);
            c.Rect(58, 29, 140, 71, Black);
            c.Rect(60, 31, 136, 67, 0x27);
            c.Rect(64, 35, 128, 59, 0x07);
            for (int i = 0; i < 10; i++)
            {
                int x = 69 + 25 * (i % 5), y = 38 + 27 * (i / 5) + (i * 7 % 5);
                c.Rect(x + 2, y + 2, 17, 20, Black);
                c.Rect(x, y, 17, 20, 0x37);
                Tile(c, x + 4, y + 2, 0x17, 0x183c3c18187eff00);
                c.Rect(x + 3, y + 12, 10, 1, 0x07);
                c.Rect(x + 3, y + 15, 7, 1, 0x07);
                c.Rect(x + 8, y - 1, 2, 2, 0x16);
            }
            for (int x = 9; x < 256; x += 214)
            {
                c.Rect(x - 3, 25, 30, 3, 0x27);
                c.Rect(x, 28, 24, 48, 0x16);
                c.Rect(x + 2, 28, 2, 48, 0x27);
                c.Rect(x + 20, 28, 2, 48, 0x27);
                for (int j = 0; j < 12; j++) c.Rect(x + j, 76 + j, 24 - 2 * j, 1, 0x16);
                Disk(c, x + 11, 49, 8, 0x27);
                Tile(c, x + 8, 46, Black, 0x99ff7e3c3c7eff00);
                if ((t & 15) < 3) Tile(c, x + 2, 39, White, 0x10107c3810000000);
            }
            for (int x = 40; x < 256; x += 164)
            {
                c.Rect(x, 22, 13, 108, 0x00);
                c.Rect(x + 2, 22, 2, 108, 0x10);
                c.Rect(x - 3, 22, 19, 8, 0x10);
                c.Rect(x - 3, 123, 19, 8, 0x10);
            }
        }

        private static void Crate(NesCanvas c, int x, int y)
        {
            c.Rect(x, y, 18, 18, Black);
            c.Rect(x + 1, y + 1, 16, 16, 0x17);
            c.Rect(x + 3, y + 3, 12, 12, 0x07);
            c.Line(x + 2, y + 2, x + 15, y + 15, 0x27);
            c.Line(x + 2, y + 15, x + 15, y + 2, 0x17);
            c.Rect(x + 1, y + 1, 16, 1, 0x27);
        }

        private static void Deck(NesCanvas c, int offset)
        {
            c.Rect(0, Ground, 256, 96, 0x07);
            for (int j = 0; j < 12; j++)
            {
                int y = Ground + j * 8;
                c.Rect(0, y, 256, 1, 0x27);
                c.Rect(0, y + 1, 256, 2, 0x17);
                c.Rect(0, y + 7, 256, 1, Black);
                for (int x = -((offset + j * 16) & 31); x < 256; x += 32)
                {
                    c.Rect(x, y, 1, 7, Black);
                    c.Rect(x + 2, y + 2, 2, 2, Black);
                    c.Rect(x + 8, y + 4, 14, 1, 0x17);
                }
            }
        }

        private static void Stone(NesCanvas c, bool night)
        {
            c.Rect(0, Ground, 256, 96, Black);
            for (int j = 0; j < 12; j++)
                for (int x = -12 * (j & 1); x < 256; x += 24)
                {
                    int y = Ground + j * 8;
                    c.Rect(x, y, 23, 7, night ? 0x01 : 0x00);
                    c.Rect(x + 1, y, 20, 1, night ? 0x12 : 0x10);
                    c.Rect(x + 2, y + 1, 1, 3, night ? 0x12 : 0x10);
                    c.Rect(x + 17, y + 5, 5, 1, Black);
                }
        }
    }
}
