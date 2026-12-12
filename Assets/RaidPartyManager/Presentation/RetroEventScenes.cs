using System;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    // The prompt can cover the sky down to row 75. Keep the story's focal point
    // below it and to the right of the party, or behind the interactive props.
    internal static partial class RetroScenery
    {
        internal static bool DrawVisit(NesCanvas c, string scene, AdventureVisit visit, float time)
        {
            if (visit == null) return false;
            int t = (int)(time * 8);
            // The recruitment wheel lives in DockShop even though it is a road event.
            if (scene == "DockShop" && visit.Event == AdventureEventKind.RecruitmentWheel)
            {
                StarArcade(c, t);
                return true;
            }
            if (scene != "EventSelect") return false;
            if (visit.Kind == NodeKind.TreasureChest)
            {
                TreasureVault(c, t);
                return true;
            }
            if (visit.Event is not { } kind) return false;
            switch (kind)
            {
                case AdventureEventKind.Investor: Shipyard(c, t); break;
                case AdventureEventKind.Ambush: Alley(c, t, visit.Battle != null); break;
                case AdventureEventKind.LostTraveler: MistBridge(c, t); break;
                case AdventureEventKind.FoundCoins: GullPier(c, t, visit.Resolved); break;
                case AdventureEventKind.HatTrick: MagicStage(c, t); break;
                case AdventureEventKind.Forge: Smithy(c, t); break;
                case AdventureEventKind.LockedChest: SmugglersCove(c, t); break;
                case AdventureEventKind.AscensionTrial: TrialGate(c, t, visit.Battle == null); break;
                case AdventureEventKind.Alchemist: StillRoom(c, t); break;
                case AdventureEventKind.TidePact: MoonTide(c, t, visit.Resolved); break;
                default: return GraveEvent(c, kind, t) || CapitalEvent(c, kind, t);
            }
            return true;
        }

        private static void Shipyard(NesCanvas c, int t)
        {
            Sky(c, 1, t);
            Hills(c, 79, 0x11, 0x31, 11);
            Water(c, 110, t, false);
            Beacon(c, 63, 114, t);
            // Timber gantry, diagonal struts and a pair of pulleys over the launch slip.
            for (int i = 0; i < 2; i++)
            {
                int post = 12 + i * 219, dir = i == 0 ? 1 : -1;
                c.Rect(post, 41, 12, 104, Black);
                c.Rect(post + 1, 42, 9, 103, 0x07);
                c.Rect(post + 1, 42, 3, 103, 0x17);
                for (int j = 0; j < 6; j++)
                    c.Line(post + 4, 105 + j, post + 40 * dir, 69 + j, j == 0 ? 0x27 : 0x07);
                int x = 157 + i * 46;
                c.Rect(x, 67, 2, 54, 0x07);
                Disk(c, x, 83, 5, Black);
                Disk(c, x, 83, 4, 0x17);
                Disk(c, x, 83, 1, 0x37);
                c.Rect(x - 3, 128, 7, 17, 0x07);
                c.Rect(x - 2, 128, 2, 17, 0x17);
            }
            c.Rect(0, 65, 256, 10, 0x07);
            c.Rect(0, 66, 256, 2, 0x17);
            Ship(c, 180, 129, t, 45);
            for (int x = 143; x <= 216; x += 12)
            {
                c.Rect(x, 119, 3, 15, 0x07);
                c.Rect(x, 119, 1, 15, 0x27);
            }
            c.Rect(139, 132, 82, 3, Black);
            c.Rect(139, 131, 82, 2, 0x17);
            Crate(c, 218, 127);
            Crate(c, 12, 127);
            Deck(c, 0);
        }

        private static void Alley(NesCanvas c, int t, bool fighting)
        {
            c.Clear(0x02);
            Disk(c, 141, 83, 18, 0x23);
            Disk(c, 146, 79, 16, 0x02);
            Hills(c, 97, 0x01, 0x12, 0);
            for (int i = 0; i < 7; i++)
            {
                int x = (i & 1) == 0 ? i * 15 - 22 : 232 - i * 12;
                int y = 37 + 13 * i;
                c.Rect(x, y, 42, 145 - y, Black);
                c.Rect(x + 3, y + 3, 36, 5, 0x01);
                c.Rect(x + 7, y + 14, 28, 16, 0x04);
                for (int j = 0; j < 4; j++)
                    c.Rect(x + 8 + j * 7, y + 16, 4, 12, j == 1 && i == 3 ? 0x27 : 0x03);
                c.Rect(x - 5, y - 2, 52, 3, 0x13);
            }
            c.Rect(0, 132, 256, 13, Black);
            for (int i = 0; i < 3; i++)
            {
                int x = 161 + 36 * i, y = i == 1 ? 111 : 122;
                Disk(c, x, y, 12, Black);
                c.Rect(x - 15, y + 7, 31, 15, Black);
                if (fighting || ((t + 5 * i) & 31) == 0) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    c.Line(x + side * 2, y + 1, x + side * 7, y - 1, 0x16);
                    c.Rect(x + side * 4 - 1, y, 3, 2, 0x26);
                }
            }
            for (int i = 0; i < 36; i++)
            {
                int x = (53 * i - t) & 255, y = (i * 17 + t * 5) % 142;
                c.Line(x, y, x - 1, y + 4, i % 5 == 0 ? 0x22 : 0x11);
            }
            Stone(c, true);
        }

        private static void MistBridge(NesCanvas c, int t)
        {
            c.Clear(0x3c);
            Hills(c, 60, 0x2c, 0x3b, 20);
            Forest(c, 112, 0x1c, 0x2c, 4);
            for (int i = 0; i < 10; i++)
            {
                int x = ((i * 73 + t / 2) % 342) - 86, y = 80 + i * 5;
                c.Rect(x, y, 85, 2, 0x3c);
                c.Rect(x + 14, y - 2, 36, 2, 0x3c);
            }
            // A footbridge winding into the mist.
            for (int i = 0; i < 47; i++)
            {
                int x = 136 + i, half = 3 + i * i / 44;
                c.Rect(x - half, 98 + i, 2 * half, 1, i % 4 == 3 ? 0x0c : 0x17);
                c.Pixel(x - half + 2, 98 + i, 0x37);
                if (i % 8 == 5)
                    for (int d = -1; d <= 1; d += 2)
                        c.Rect(x + d * half - 1, 92 + i - i/4, 1 + i/12, 7 + i/4, 0x0c);
            }
            Pine(c, 8, 146, 116, 0x0c, 0x0b);
            Pine(c, 247, 145, 96, 0x0c, 0x0b);
            c.Rect(207, 82, 6, 63, 0x07);
            c.Rect(208, 83, 2, 62, 0x17);
            for (int i = 0; i < 2; i++)
            {
                int y = 90 + i * 14, x = 178 + i * 13;
                c.Rect(x, y, 44, 11, 0x07);
                c.Rect(x + 1, y + 1, 42, 8, 0x27);
                for (int n = 0; n < 7; n++)
                    c.Rect(i == 0 ? x - n : x + 43 + n, y - 1 + n, 1, 13 - n * 2, 0x07);
                c.Rect(x + 20, y + 3, 3, 4, 0x07);
            }
            for (int i = 0; i < 17; i++)
                c.Rect(213 + i, 117 + (int)(2 * Math.Sin((i - t) * .44)), 1, 5, i < 5 ? 0x16 : 0x26);
            Deck(c, 0);
        }

        private static void GullPier(NesCanvas c, int t, bool collected)
        {
            Sky(c, 1, t);
            Water(c, 91, t, false);
            Ship(c, 53, 106 + ((t >> 2) & 1), t, 35);
            for (int i = 0; i < 3; i++)
                Tile(c, (i * 19 + t + 98) & 255, 83 - (i & 1) * 5, 0x0c,
                    ((t / 2 + i) & 1) == 0 ? 0x0081422418000000UL : 0x0000006699000000UL);
            Deck(c, 0);
            for (int i = 0; i < 2; i++)
            {
                int x = 9 + i * 226;
                c.Rect(x, 110, 12, 35, 0x07);
                c.Rect(x + 1, 110, 3, 34, 0x17);
                c.Rect(x - 2, 109, 16, 3, 0x37);
                c.Rect(x - 1, 114, 14, 5, 0x27);
            }
            if (!collected)
            {
                Disk(c, 171, 134, 11, 0x07);
                Disk(c, 170, 133, 9, 0x17);
                Disk(c, 168, 132, 6, 0x27);
                c.Rect(164, 117, 14, 7, 0x17);
                c.Rect(163, 122, 16, 3, 0x07);
                c.Rect(166, 123, 8, 1, 0x37);
                for (int i = 0; i < 6; i++)
                {
                    int x = 149 + i * 8, y = 141 + ((i * 7) & 3);
                    c.Rect(x, y, 6, 2, 0x27);
                    c.Rect(x, y - 1, 5, 1, 0x38);
                    if (((t + i * 5) & 15) < 3) Tile(c, x, y - 8, White, 0x0010107c10100000);
                }
            }
            // The gull dips its beak into the purse, then looks up.
            bool peck = !collected && (t & 15) < 5;
            c.Rect(209, 133, 2, 10, 0x27);
            c.Rect(205, 142, 8, 2, 0x27);
            Disk(c, 209, 126, 10, White);
            c.Rect(201, 122, 21, 9, White);
            for (int i = 0; i < 10; i++)
                c.Rect(209, 119 + i, 19 - i, 1, i < 2 ? Black : 0x31);
            int xh = peck ? 197 : 202, yh = peck ? 128 : 114;
            Disk(c, xh, yh, 7, White);
            c.Rect(xh - 4, yh - 3, 2, 2, Black);
            c.Rect(xh - 14, yh, 10, 3, 0x27);
        }

        private static void Smithy(NesCanvas c, int t)
        {
            Interior(c, false);
            c.Rect(77, 20, 60, 125, Black);
            for (int row = 0; row < 8; row++)
                for (int x = 67; x < 140; x += 20)
                    c.Rect(x + (row & 1) * 4, 65 + 10 * row, 19, 9, row % 3 == 0 ? 0x16 : 0x17);
            Disk(c, 108, 110, 29, 0x07);
            Disk(c, 108, 110, 24, Black);
            c.Rect(84, 110, 49, 30, Black);
            Fire(c, 106, 132, t);
            c.Rect(76, 130, 64, 4, 0x27);
            for (int i = 0; i < 5; i++)
            {
                int x = 12 + i * 11;
                c.Rect(x, 65, 2, 31 + i * 4, Black);
                Disk(c, x + 1, 96 + i * 4, 5, Black);
                Disk(c, x + 1, 96 + i * 4, 3, 0x17);
            }
            c.Rect(173, 129, 50, 16, Black);
            c.Rect(176, 132, 44, 13, 0x17);
            for (int i = 0; i < 8; i++)
            {
                int width = 27 - i * 2;
                c.Rect(198 - width, 109 + i, 2 * width, 1, 0x2d);
                c.Rect(198 - width, 129 - i, 2 * width, 1, 0x00);
                c.Rect(153 + i * 3, 108 + i, 38 - i * 3, 1, 0x10);
            }
            c.Rect(185, 116, 26, 8, 0x2d);
            c.Rect(155, 107, 71, 3, 0x31);
            c.Rect(175, 103, 35, 4, 0x16);
            c.Rect(178, 103, 23, 3, 0x27);
            c.Rect(180, 103, 12, 2, 0x37);
            for (int i = 0; i < 12; i++)
            {
                int age = (t + i * 9) & 15;
                c.Rect(190 + (i * 7 % 13 - 6) * age / 2, 102 - age * (16 - age) / 3, 2, 2, age > 9 ? 0x16 : 0x37);
            }
            Stone(c, false);
        }

        private static void SmugglersCove(NesCanvas c, int t)
        {
            c.Clear(Black);
            // Phosphorescent stalactites over the tide pool.
            for (int i = 0; i < 25; i++)
            {
                int x = i * 11, h = 79 + i * 37 % 46;
                for (int j = 0; j < 7; j++)
                {
                    c.Rect(x - 7 + j, 0, 14 - 2 * j, h - 5 * (7 - j), 0x0c);
                    c.Pixel(x + 6 - j, h - 5 * (7 - j), 0x1c);
                }
                int drip = h + (t * 3 + i * 17) % 53;
                if (drip < 125) c.Rect(x, drip, 1, 3, 0x2c);
            }
            Water(c, 123, t, true);
            Disk(c, 194, 127, 40, 0x0c);
            c.Rect(152, 139, 84, 6, Black);
            c.Rect(158, 140, 72, 4, 0x00);
            c.Window(161, 101, 66, 38, Black, 0x17);
            for (int j = 0; j < 4; j++) c.Rect(164, 106 + j * 8, 60, 2, 0x07);
            c.Rect(163, 116, 62, 4, Black);
            for (int x = 169; x <= 214; x += 45)
            {
                c.Rect(x, 103, 5, 33, 0x27);
                c.Rect(x + 1, 103, 1, 33, 0x37);
                for (int j = 0; j < 11; j++)
                {
                    int link = x + 2 + (x < 190 ? 3 : -3) * j;
                    c.Window(link - 4, 82 + j * 4, 9, 9, 0x10);
                }
            }
            Disk(c, 194, 116, 10, Black);
            Disk(c, 194, 116, 8, 0x37);
            Disk(c, 194, 116, 5, Black);
            c.Window(181, 115, 26, 20, 0x37, 0x27);
            Disk(c, 194, 123, 3, Black);
            c.Rect(192, 125, 5, 5, Black);
            Tile(c, 181, 112, White, (t & 7) < 3 ? 0x0010107c10100000UL : 0x0000001000000000UL);
            Stone(c, true);
        }

        private static void TrialGate(NesCanvas c, int t, bool gift)
        {
            Sky(c, 3, t);
            Hills(c, 59, 0x16, 0x26, 17);
            Forest(c, 126, 0x07, 0x17, 9);
            Disk(c, 194, 115, 31, 0x27);
            Disk(c, 194, 115, 29, 0x37);
            Disk(c, 194, 115, 24, 0x38);
            for (int j = 0; j < 4; j++)
            {
                c.Rect(160 - j * 4, 129 + j * 4, 68 + 8 * j, 4, 0x17);
                c.Rect(160 - j * 4, 129 + j * 4, 68 + 8 * j, 2, 0x37);
            }
            for (int i = 0; i < 2; i++)
            {
                int x = 152 + i * 73;
                c.Rect(x, 79, 11, 65, Black);
                c.Rect(x + 2, 79, 7, 59, 0x16);
                c.Rect(x + 3, 79, 2, 59, 0x26);
                c.Rect(x - 3, 135, 17, 8, Black);
            }
            c.Rect(143, 93, 102, 6, Black);
            c.Rect(144, 94, 100, 2, 0x16);
            for (int j = 0; j < 17; j++)
                c.Rect(140 + j, 75 + j / 2, 109 - j * 2, 6, j == 16 ? 0x16 : Black);
            c.Window(185, 82, 18, 19, 0x27);
            Tile(c, 190, 87, 0x37, 0x1824429918181818);
            for (int i = 0; i < 14; i++)
                c.Rect(169 + (i * 13 % 51), 127 - ((t + i * 3) % 28), 2, 2, White);
            if (gift)
            {
                c.Window(138, 124, 23, 20, Black, 0x16);
                c.Rect(141, 130, 17, 3, 0x37);
                c.Rect(148, 126, 3, 15, 0x37);
                Tile(c, 146, 119, 0x37, 0x0042663c18000000);
            }
            Stone(c, false);
        }

        private static void MoonTide(NesCanvas c, int t, bool resolved)
        {
            c.Clear(0x02);
            for (int i = 0; i < 32; i++)
                Tile(c, i * 29 & 255, 22 + i * 41 % 86, 0x31,
                    (t + i * 3 & 31) < 3 ? 0x0010107c10100000UL : 0x0000001000000000UL);
            Disk(c, 194, 89, 41, 0x11);
            Disk(c, 194, 89, 38, 0x2c);
            Disk(c, 194, 89, 35, 0x3c);
            Water(c, 113, t, true);
            for (int i = 0; i < 16; i++)
            {
                int x = 169 + ((i * 41 + t) % 30);
                c.Rect(x, 114 + i * 2, 12, 1, (i & 1) == 0 ? White : 0x2c);
            }
            if (!resolved)
                RetroCast.Draw(c, AdventureRun.TideSingerId, null, 194, 135 + (t / 3 & 1), 51, true, t / 8f);
            for (int i = 0; i < 3; i++)
            {
                for (int x = 0; x < 256; x++)
                {
                    int y = 129 + 6 * i + (int)(Math.Sin((x + t * (i+1)) * .11) * 3);
                    c.Rect(x, y, 1, 146 - y, i == 0 ? 0x1c : i == 1 ? 0x11 : 0x01);
                    c.Pixel(x, y, 0x3c);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                int x = 143 + i * 9, y = 137 - ((t + i * 19) % 56);
                Tile(c, x, y, 0x3c, i % 3 == 0 ? 0x0030484848300000UL : 0x0000304830000000UL);
            }
            Deck(c, 0);
        }

        private static void MagicStage(NesCanvas c, int t)
        {
            c.Clear(0x04);
            for (int x = 0; x < 256; x += 12)
            {
                c.Rect(x, 0, 5, 119, 0x03);
                c.Rect(x + 6, 0, 1, 119, 0x13);
            }
            for (int i = 0; i < 12; i++)
            {
                int x = 22 + i * 19, y = 80 + (i * 13 % 33);
                Tile(c, x, y, ((t + i) & 7) < 3 ? White : 0x27, 0x0010107c10100000);
            }
            for (int x = 0; x < 287; x += 32)
            {
                Disk(c, x, 62, 21, 0x27);
                Disk(c, x, 60, 21, 0x16);
                Disk(c, x, 56, 21, 0x06);
            }
            for (int i = 0; i < 2; i++)
            {
                int x = i * 255, dir = 1 - 2 * i;
                for (int y = 20; y < 146; y++)
                {
                    int w = 13 + Math.Abs(105 - y) / 2;
                    c.Line(x, y, x + dir * w, y, 0x16);
                    c.Line(x + dir * (w - 5), y, x + dir * w, y, 0x06);
                    c.Pixel(x + dir * (w - 6), y, 0x26);
                }
                c.Rect(i * 238, 103, 18, 5, 0x27);
            }
            c.Rect(18, 115, 220, 31, 0x13);
            c.Rect(18, 115, 220, 2, 0x23);
            Deck(c, 0);
        }

        private static void StillRoom(NesCanvas c, int t)
        {
            Interior(c, true);
            for (int i = 0; i < 4; i++)
            {
                int x = 14 + 76 * i;
                c.Rect(x - 5, 30, 11, 75, Black);
                c.Rect(x - 3, 30, 7, 75, 0x17);
                c.Rect(x - 1, 30, 2, 75, 0x27);
                int fluid = i % 3 == 0 ? 0x1b : i % 3 == 1 ? 0x14 : 0x11;
                Disk(c, x, 98, 14, Black);
                Disk(c, x, 98, 12, 0x3c);
                Disk(c, x, 98, 11, fluid);
                c.Rect(x - 8, 93, 3, 6, White);
                for (int j = 0; j < 4; j++)
                    c.Rect(x + j * 3 - 3, 105 - ((t + 5 * j + i) & 15), 2, 2, fluid + 16);
                c.Rect(x - 6, 82, 13, 5, 0x27);
                c.Rect(x - 11, 110, 22, 5, 0x17);
            }
            c.Rect(0, 116, 256, 10, 0x1c);
            c.Rect(0, 119, 256, 1, 0x3c);
            for (int x = 52; x < 256; x += 76)
            {
                c.Window(x - 20, 80, 40, 43, 0x1c);
                c.Rect(x - 15, 119, 30, 2, 0x2c);
            }
        }

        private static void TreasureVault(NesCanvas c, int t)
        {
            Interior(c, false);
            for (int i = 0; i < 2; i++)
            {
                int x = 23 + 209 * i;
                Disk(c, x, 97, 20, 0x06);
                Fire(c, x, 106, t);
                c.Rect(x - 13, 106, 26, 7, Black);
                c.Rect(x - 12, 107, 24, 2, 0x27);
                c.Rect(x - 5, 112, 10, 33, Black);
            }
            for (int i = 0; i < 50; i++)
            {
                int x = (i * 31 % 172) + 37, y = 122 - i * 7 % 12;
                c.Rect(x, y, 9, 5, 0x27);
                c.Rect(x, y, 8, 2, (t + i) % 8 == 0 ? White : 0x38);
                c.Pixel(x + 6, y + 3, 0x17);
            }
        }

        private static void StarArcade(NesCanvas c, int t)
        {
            c.Clear(0x03);
            for (int i = 0; i < 47; i++)
                Tile(c, (i * 73 + 3) & 255, (i * 17 + t) % 144, i % 3 == 0 ? 0x23 : 0x32,
                    ((t + i) & 15) < 3 ? 0x0010107c10100000UL : 0x0000001000000000UL);
            for (int i = 0; i < 2; i++)
            {
                int x = 45 + 166 * i;
                Disk(c, x, 92, 35, Black);
                Disk(c, x, 92, 33, 0x27);
                Disk(c, x, 92, 29, 0x06);
                Disk(c, x, 92, 26, 0x11);
                for (int n = 0; n < 16; n++)
                {
                    double angle = Math.PI * n / 8;
                    int dx = (int)(31 * Math.Cos(angle)), dy = (int)(31 * Math.Sin(angle));
                    Disk(c, x + dx, 92 + dy, 1, ((t + n) & 3) == 0 ? White : 0x06);
                    if ((n & 1) != 0) continue;
                    c.Line(x, 92, x + dx * 4 / 5, 92 + dy * 4 / 5, 0x37);
                    Disk(c, x + dx / 2, 92 + dy / 2, 4, (n + t / 2) % 8 < 4 ? 0x16 : 0x1b);
                }
                Disk(c, x, 92, 9, Black);
                Disk(c, x, 92, 7, 0x27);
                Tile(c, x - 4, 88, White, 0x18187e3c3c667e00);
            }
            Deck(c, 0);
        }
    }
}
