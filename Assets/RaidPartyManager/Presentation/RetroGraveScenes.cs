using System;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroScenery
    {
        // The dialogue reaches y=75. Keep each landmark below it, to the right
        // of the party. These illustrations never choose an outcome for a visit.
        private static bool GraveEvent(NesCanvas c, AdventureEventKind kind, int t)
        {
            switch (kind)
            {
                case AdventureEventKind.Obituary: GravePress(c, t); break;
                case AdventureEventKind.Pallbearer: FuneralProcession(c, t); break;
                case AdventureEventKind.ClaimDesk: ClaimsCounter(c, t); break;
                case AdventureEventKind.Auction: AuctionHall(c, t); break;
                case AdventureEventKind.HoundWalk: HoundPath(c, t); break;
                case AdventureEventKind.DeadLetters: RainyPost(c, t); break;
                case AdventureEventKind.Ravens: RavenRoost(c, t); break;
                case AdventureEventKind.BellRope: Belfry(c, t); break;
                case AdventureEventKind.SoulWard: SpiritClinic(c, t); break;
                case AdventureEventKind.SoupQueue: SoupKitchen(c, t); break;
                case AdventureEventKind.WhisperWall: WhisperingStones(c, t); break;
                case AdventureEventKind.Epitaph: Stonemason(c, t); break;
                case AdventureEventKind.GraveSeed: Glasshouse(c, t); break;
                default: return false;
            }
            return true;
        }

        private static void GraveTaper(NesCanvas c, int x, int y, int t)
        {
            c.Rect(x - 4, y - 2, 9, 3, 0x17);
            c.Rect(x - 2, y - 12, 5, 10, 0x27);
            c.Rect(x - 2, y - 12, 3, 9, 0x37);
            int drift = (t + x) / 2 % 3 - 1;
            Disk(c, x, y - 16, 2, 0x16);
            c.Line(x + drift, y - 20, x, y - 15, 0x27);
            c.Rect(x, y - 17, 1, 3, White);
        }

        private static void GraveBench(NesCanvas c, int x, int top, int width)
        {
            c.Rect(x, top, width, 6, Black);
            c.Rect(x + 1, top + 1, width - 2, 3, 0x17);
            c.Rect(x + 1, top + 1, width - 2, 1, 0x27);
            for (int i = 0; i < 2; i++)
            {
                int leg = x + 5 + i * (width - 17);
                c.Rect(leg, top + 6, 7, Ground - top - 6, Black);
                c.Rect(leg + 1, top + 6, 3, Ground - top - 7, 0x17);
            }
        }

        private static void GravePress(NesCanvas c, int t)
        {
            Interior(c, false);
            c.Rect(0, 40, 256, 73, Black);
            // Hanging proofs, a brass roller and a fresh obituary winding out.
            for (int x = 4; x < 256; x += 22)
            {
                int y = 76 + (x % 5) + ((t / 4 + x / 2) & 1);
                c.Rect(x, y, 18, 24, 0x10);
                c.Rect(x + 2, y + 3, 14, 3, Black);
                for (int j = 0; j < 4; j++) c.Rect(x + 2, y + 9 + 3 * j, 11 + j % 3, 1, 0x00);
                c.Rect(x + 7, y - 2, 3, 4, 0x17);
            }
            GraveBench(c, 134, 135, 117);
            GraveTaper(c, 145, 134, t);
            c.Window(156, 76, 81, 59, 0x17, 0x0c);
            c.Rect(160, 82, 73, 12, Black);
            c.Rect(162, 83, 69, 9, 0x17);
            c.Rect(162, 84 + (t & 3), 69, 2, 0x27);
            c.Rect(167, 91, 59, 42, 0x37);
            c.Rect(170, 95, 53, 5, 0x07);
            c.Rect(170, 101, 53, 1, 0x07);
            c.Rect(170, 104, 18, 21, Black);
            Disk(c, 179, 111, 4, 0x10);
            Disk(c, 179, 123, 7, 0x10);
            for (int j = 0; j < 6; j++) c.Rect(191, 105 + 4 * j, 31 - j * 7 % 13, 2, 0x07);
            c.Rect(166, 131, 61, 3, White);
            Disk(c, 235, 105, 6, Black);
            Disk(c, 235, 105, 4, 0x27);
        }

        private static void FuneralProcession(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            Hills(c, 62, 0x03, 0x13, 15);
            Forest(c, 119, Black, 0x03, 19);
            for (int x = 12; x < 256; x += 39)
            {
                Spire(c, x, 124, 20 + x % 24, 0x02, 0x23);
                GraveTaper(c, x, 138, t);
            }
            Stone(c, true);
            // Faceted lid, brass cross, carrying poles and three handles.
            c.Rect(122, 131, 132, 5, 0x17);
            c.Rect(122, 131, 132, 1, 0x37);
            for (int x = 151; x <= 225; x += 74)
            {
                c.Rect(x, 136, 7, 9, 0x07);
                c.Rect(x, 143, 10, 2, 0x27);
            }
            for (int j = 0; j < 11; j++)
            {
                c.Rect(136 + j, 102 - j, 105 - 2 * j, 1, 0x05);
                c.Rect(140 + j, 101 - j, 97 - 2 * j, 1, j == 10 ? 0x27 : 0x15);
            }
            c.Rect(136, 103, 105, 28, Black);
            c.Rect(139, 106, 99, 22, 0x07);
            c.Rect(136, 104, 105, 2, 0x27);
            c.Rect(139, 127, 99, 1, 0x27);
            c.Rect(148, 95, 32, 2, 0x38);
            c.Rect(157, 93, 3, 8, 0x38);
            for (int x = 151; x <= 216; x += 32)
            {
                c.Rect(x, 113, 12, 6, 0x27);
                c.Rect(x + 2, 112, 8, 5, Black);
                c.Rect(x, 113, 12, 1, 0x37);
            }
        }

        private static void ClaimsCounter(NesCanvas c, int t)
        {
            Interior(c, true);
            for (int x = 8; x < 256; x += 34)
            {
                c.Window(x, 45, 33, 85, 0x07, 0x17);
                for (int y = 60; y < 126; y += 13)
                {
                    c.Rect(x + 3, y, 27, 1, 0x07);
                    c.Rect(x + 12, y - 7, 9, 3, 0x37);
                }
            }
            // Shield hanging over a brass grille, receipt stacks and red stamp.
            c.Window(141, 36, 103, 92, 0x27, Black);
            for (int x = 147; x < 242; x += 9) c.Rect(x, 39, 2, 81, 0x17);
            for (int y = 0; y < 32; y++)
            {
                int r = 17 - Math.Max(0, y - 15);
                c.Rect(192 - r, 78 + y, 2 * r + 1, 1, 0x38);
                if (y >= 3 && r > 3) c.Rect(195 - r, 78 + y, 2 * r - 5, 1, 0x11);
            }
            Tile(c, 188, 88, White, 0x181818ffff181818);
            c.Rect(0, 119, 256, 26, 0x07);
            for (int x = 1; x < 256; x += 13) c.Rect(x, 125, 10, 17, 0x17);
            c.Rect(0, 119, 256, 3, 0x27);
            for (int j = 0; j < 4; j++) c.Rect(148 + j % 2, 117 - j * 3, 26, 2, 0x37);
            Disk(c, 221, 108, 5, 0x16);
            c.Rect(219, 111, 5, 5, 0x16);
            c.Rect(212, 115, 19, 4, Black);
            Tile(c, 202, 81, White, (t & 7) < 3 ? 0x0010107c10100000UL : 0x0000001000000000UL);
            Stone(c, false);
        }

        private static void AuctionHall(NesCanvas c, int t)
        {
            c.Clear(0x03);
            for (int x = -4; x < 256; x += 16)
            {
                int y = 75 + Math.Abs((x & 63) - 32) / 3;
                c.Rect(x, 0, 16, y, 0x05);
                c.Rect(x + 1, 0, 8, y, 0x15);
                c.Rect(x + 1, y - 2, 15, 2, 0x27);
                c.Rect(x + 5, y, 6, 4, 0x37);
            }
            for (int x = 0; x < 256; x += 234)
            {
                c.Rect(x, 0, 22, Ground, 0x05);
                c.Rect(x + 5, 0, 7, Ground, 0x15);
                c.Rect(x, 88, 22, 6, 0x27);
                GraveTaper(c, x + 11, 113, t);
            }
            Disk(c, 128, 86, 20, 0x27);
            Disk(c, 128, 86, 18, Black);
            c.Line(120, 83, 139, 93, 0x27);
            c.Line(120, 84, 139, 94, 0x37);
            for (int i = 0; i < 13; i++)
                c.Rect(122 - i / 2, 78 + i, 10, 1, i < 2 || i > 10 ? 0x37 : 0x27);
            for (int x = 26; x < 248; x += 12) Disk(c, x, 97, 1, (x / 12 + t / 2) % 3 == 0 ? White : 0x27);
            c.Rect(14, 111, 228, 22, 0x05);
            c.Rect(14, 111, 228, 2, 0x27);
            c.Rect(14, 123, 228, 2, 0x15);
            Deck(c, 0);
        }

        private static void HoundPath(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            Forest(c, 115, 0x0c, 0x1c, 8);
            Forest(c, 134, Black, 0x0c, 12);
            Stone(c, true);
            for (int x = 12; x < 256; x += 21)
                Tile(c, x, 134 + x % 5, 0x1b, 0x0000804224181818);
            // The three clues, in command order. The visit text identifies the
            // correct one, so the dog waits at the head of the path.
            for (int x = 170; x <= 240; x += 33)
            {
                c.Window(x - 13, 88, 26, 39, 0x22, 0x32);
                c.Rect(x - 15, 125, 30, 5, 0x11);
                c.Rect(x - 15, 125, 30, 2, 0x32);
                c.Rect(x - 6, 114, 12, 1, 0x11);
                c.Rect(x - 4, 117, 8, 1, 0x11);
            }
            for (int j = 0; j < 9; j++) c.Rect(174 + j, 88 + j, 9 - j, 1, Black);
            c.Line(175, 89, 181, 97, 0x11);
            Tile(c, 199, 100, 0x01, 0x24248181183c7e66);
            for (int j = 0; j < 5; j++)
            {
                Disk(c, 228 + j * 4, 92, 4, 0x19);
                c.Rect(227 + j * 4, 92, 2, 5 + j * 9 % 13, 0x19);
            }
            int wag = (t / 2 & 1) * 3;
            c.Line(161, 129, 170, 126 - wag, 0x27);
            c.Line(161, 130, 170, 127 - wag, 0x17);
            c.Rect(142, 126, 22, 11, 0x17);
            c.Rect(143, 126, 19, 3, 0x27);
            for (int i = 0; i < 4; i++) c.Rect(144 + i / 2 * 12 + i % 2 * 5, 135, 3, 9 - i % 2, 0x17);
            Disk(c, 144, 125, 8, 0x27);
            Disk(c, 149, 124, 4, 0x07);
            c.Rect(134, 125, 10, 6, 0x37);
            c.Rect(134, 125, 3, 3, Black);
            c.Rect(140, 122, 2, 2, Black);
            Tile(c, 134, 130, 0x26, 0x3c4281818181423c);
        }

        private static void RainyPost(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            Forest(c, 125, 0x01, 0x11, 17);
            for (int i = 0; i < 67; i++)
            {
                int x = (i * 53 - t * 2) & 255, y = (29 * i + t * 6) % 126;
                c.Line(x, y, x - 2, y + 6, 0x21);
            }
            c.Rect(0, 123, 256, 22, 0x07);
            for (int x = 12; x < 256; x += 104)
            {
                c.Rect(x, 0, 11, Ground, 0x07);
                c.Rect(x + 1, 0, 2, Ground, 0x17);
            }
            c.Line(0, 75, 132, 88, 0x37);
            c.Line(132, 88, 255, 75, 0x37);
            for (int j = 0; j < 3; j++)
            {
                int x = 144 + j * 36, y = 89 - 4 * j + ((j + t / 4) & 1);
                c.Rect(x, y, 32, 23, Black);
                c.Rect(x + 1, y + 1, 30, 21, 0x37);
                c.Line(x + 1, y + 1, x + 16, y + 13, 0x17);
                c.Line(x + 30, y + 1, x + 16, y + 13, 0x17);
                Disk(c, x + 16, y + 13, 3, 0x16);
                c.Rect(x + 14, y - 5, 4, 9, 0x17);
            }
            for (int x = 140; x < 235; x += 37)
            {
                c.Window(x, 117, 36, 29, 0x17, 0x07);
                c.Rect(x + 5, 121, 26, 4, Black);
                c.Rect(x + 13, 130, 10, 4, 0x37);
            }
            Deck(c, 0);
        }

        private static void RavenRoost(NesCanvas c, int t)
        {
            c.Clear(0x15);
            Disk(c, 180, 84, 60, 0x26);
            Disk(c, 180, 84, 52, 0x37);
            Forest(c, 126, 0x05, 0x16, 8);
            Forest(c, 145, Black, 0x05, 24);
            Stone(c, true);
            for (int j = 0; j < 7; j++) c.Line(5, 115 + j, 255, 99 + j, Black);
            for (int i = 0; i < 3; i++)
            {
                int x = 132 + i * 43, y = 101 - i * 3, bob = (t / 3 + i) % 7 == 0 ? 2 : 0;
                Disk(c, x, y - 7, 8, Black);
                Disk(c, x - 5, y - 14 + bob, 6, Black);
                c.Line(x - 10, y - 15 + bob, x - 17, y - 12 + bob, Black);
                c.Rect(x - 15, y - 13 + bob, 7, 2, Black);
                c.Rect(x - 8, y - 16 + bob, 2, 2, White);
                for (int j = 0; j < 6; j++) c.Line(x, y - 10 + j, x + 15, y + j, j == 0 ? 0x13 : Black);
                c.Rect(x - 3, y - 1, 1, 7, Black);
                c.Rect(x + 1, y - 1, 1, 7, Black);
                c.Rect(x, y + 8, 1, 8, 0x27);
                c.Window(x - 7, y + 14, 15, 14, 0x27, 0x37);
                c.Rect(x - 3, y + 19, 7, 1, 0x07);
                c.Rect(x - 3, y + 22, 5, 1, 0x07);
            }
            c.Rect(74, 69, 2, 18, Black);
            c.Window(66, 85, 18, 22, Black, 0x27);
            Disk(c, 75, 96, 3 + (t & 1), 0x38);
        }

        private static void Belfry(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            for (int x = 10; x < 256; x += 23) Spire(c, x, 135, 19 + x % 27, 0x01, 0x22);
            c.Rect(0, 129, 256, 16, Black);
            c.Rect(0, 73, 256, 8, 0x07);
            c.Rect(0, 78, 256, 2, 0x17);
            for (int x = 2; x < 256; x += 77)
                for (int y = 19; y < Ground; y += 14)
                    c.Window(x, y, 18, 14, 0x00, 0x2d);
            int sway = (int)(3 * Math.Sin(t * .4));
            Disk(c, 198 + sway, 121, 6, 0x17);
            c.Line(198 + sway, 120, 199 + sway * 2, 142, 0x37);
            c.Line(199 + sway, 120, 200 + sway * 2, 142, 0x27);
            Disk(c, 199 + sway * 2, 140, 3, 0x27);
            for (int j = 0; j < 39; j++)
            {
                int x = 198 + sway * j / 36;
                int r = 9 + Math.Min(j, 9) + Math.Max(0, j - 25) / 2;
                c.Rect(x - r, 82 + j, r * 2, 1, Black);
                c.Rect(x - r + 2, 82 + j, r * 2 - 4, 1, j == 9 || j == 31 || j == 37 ? 0x37 : 0x27);
                c.Rect(x + r - 10, 82 + j, 7, 1, 0x17);
                c.Rect(x - r + 5, 82 + j, 4, 1, 0x38);
            }
            Tile(c, 194, 98, 0x07, 0x183c7effff7e3c18);
            Deck(c, 0);
        }

        private static void SpiritClinic(NesCanvas c, int t)
        {
            Interior(c, true);
            for (int x = 6; x < 256; x += 62)
            {
                c.Window(x, 29, 49, 76, 0x1c, 0x0c);
                c.Rect(x + 21, 32, 6, 69, 0x1c);
                c.Rect(x + 3, 84, 43, 4, 0x1c);
            }
            // A thread of light passes between the two floating hearts.
            for (int j = 0; j < 53; j++)
                c.Pixel(167 + j, 96 + (int)(4 * Math.Sin((j - t) * .32)), ((j - t) & 7) < 3 ? White : 0x2b);
            for (int i = 0; i < 2; i++)
            {
                int x = 141 + 53 * i;
                int y = 92 + (int)(Math.Sin(t * .45 + i * 3) * 2);
                int ink = i == 0 ? 0x26 : 0x2b;
                Disk(c, x + 20, y, 6, ink);
                Disk(c, x + 30, y, 6, ink);
                for (int j = 0; j < 11; j++) c.Rect(x + 15 + j, y + j + 2, 21 - j * 2, 1, ink);
                c.Rect(x + 17, y - 3, 4, 2, White);
                c.Rect(x, 111, 3, 34, 0x31);
                c.Rect(x + 46, 117, 3, 28, 0x31);
                Disk(c, x + 1, 111, 3, 0x3c);
                Disk(c, x + 47, 117, 3, 0x3c);
                c.Rect(x + 3, 122, 43, 10, White);
                c.Rect(x + 5, 118, 16, 6, 0x31);
                c.Rect(x + 21, 122, 24, 14, 0x2c);
                c.Rect(x + 21, 122, 24, 3, 0x3c);
                c.Rect(x + 24, 126, 2, 9, 0x1c);
            }
            Stone(c, true);
        }

        private static void SoupKitchen(NesCanvas c, int t)
        {
            Interior(c, false);
            for (int x = 13; x < 256; x += 26)
            {
                c.Rect(x, 41, 1, 51, Black);
                Disk(c, x, 94, 7, Black);
                Disk(c, x, 94, 5, 0x00);
                Disk(c, x + 1, 95, 4, 0x2d);
            }
            c.Window(154, 69, 90, 76, 0x17, Black);
            Fire(c, 193, 142, t);
            Disk(c, 193, 109, 23, 0x2d);
            c.Rect(166, 80, 54, 23, Black);
            Smoke(c, 175, 101, t + 4, 0x10);
            Smoke(c, 198, 102, t, 0x37);
            Smoke(c, 193, 103, t + 8, 0x10);
            c.Rect(165, 104, 56, 5, 0x10);
            c.Rect(170, 103, 46, 3, 0x27);
            c.Line(208, 109, 225, 86, 0x27);
            c.Line(209, 109, 226, 86, 0x37);
            c.Rect(174, 111, 3, 9, 0x10);
            c.Rect(179, 120, 3, 4, 0x10);
            GraveBench(c, 122, 128, 42);
            Disk(c, 145, 117, 11, White);
            c.Rect(131, 106, 28, 11, 0x07);
            c.Rect(134, 116, 23, 2, 0x27);
            c.Rect(136, 121, 19, 2, 0x11);
        }

        private static void WhisperingStones(NesCanvas c, int t)
        {
            c.Clear(Black);
            for (int y = 12; y < 140; y += 12)
                for (int x = -(y / 12 % 2) * 16; x < 256; x += 32)
                {
                    c.Rect(x, y, 31, 11, 0x03);
                    c.Rect(x, y, 28, 1, 0x13);
                }
            for (int x = 35; x < 256; x += 79)
            {
                Disk(c, x, 97, 30, Black);
                c.Rect(x - 30, 97, 61, 48, Black);
                for (int j = 0; j < 12; j++)
                    c.Rect(x - 26 + j * 4, 104 - j % 4 * 3, 2, 25, 0x03);
            }
            for (int i = 0; i < 2; i++)
            {
                int x = 161 + i * 66, ink = i == 0 ? 0x2c : 0x23;
                Disk(c, x, 111, 15, ink);
                c.Rect(x - 15, 111, 31, 31, ink);
                Disk(c, x, 111, 13, 0x03);
                c.Rect(x - 13, 111, 27, 28, 0x03);
                c.Rect(x - 18, 139, 37, 5, ink);
                Tile(c, x - 4, 107, White, 0x3c7effa5ff7e5a00);
                for (int j = 0; j < 3; j++) c.Rect(x - 8, 120 + 5 * j, 17 - j * 3, 1, ink);
                for (int j = 0; j < 34; j++)
                {
                    int y = 94 - j / 3 + (int)(4 * Math.Sin((j - t) * .36));
                    c.Rect(x + j * (1 - i * 2), y, 1, 2, (j - t & 7) == 0 ? White : ink);
                }
            }
            Stone(c, true);
        }

        private static void Stonemason(NesCanvas c, int t)
        {
            Sky(c, 2, t);
            Hills(c, 54, 0x01, 0x11, 5);
            for (int x = -7; x < 256; x += 32)
            {
                int y = 89 + Math.Abs(x % 19);
                c.Rect(x, y, 31, Ground - y, 0x2d);
                c.Rect(x, y, 31, 3, 0x10);
                c.Line(x, y + 26, x + 22, y, Black);
                c.Line(x, y + 27, x + 22, y + 1, 0x00);
            }
            Stone(c, false);
            c.Window(147, 80, 67, 63, 0x31, 0x11);
            c.Window(151, 84, 59, 55, 0x21, 0x31);
            c.Rect(142, 138, 77, 7, 0x21);
            c.Rect(142, 138, 77, 2, White);
            Tile(c, 176, 90, 0x01, 0x183c187e18181800);
            for (int j = 0; j < 4; j++) c.Rect(160, 102 + 7 * j, 39 - j * j, 2, 0x01);
            for (int j = 0; j < 21; j++) c.Rect(194 + j, 123 - j, 2 + j / 6, 1, 0x2d);
            c.Line(196, 123, 218, 103, White);
            int lift = Math.Abs(t % 12 - 6);
            for (int j = 0; j < 4; j++) c.Line(219, 93 + j - lift, 246, 121 + j - lift, j == 0 ? 0x27 : 0x17);
            for (int j = 0; j < 11; j++)
            {
                c.Line(206 + j, 97 - lift + j, 222 + j, 81 - lift + j, j == 0 ? White : Black);
                c.Line(207 + j, 97 - lift + j, 223 + j, 81 - lift + j, Black);
            }
            if (lift <= 2) Tile(c, 191, 120, White, 0x1092543810549200);
        }

        private static void Glasshouse(NesCanvas c, int t)
        {
            c.Clear(0x1c);
            Forest(c, 117, 0x0c, 0x2b, 1);
            for (int x = 4; x < 256; x += 36)
            {
                c.Rect(x, 0, 3, Ground, 0x0c);
                c.Line(x + 4, 88, x + 34, 58, 0x3c);
                c.Line(x + 5, 93, x + 35, 63, 0x2c);
            }
            c.Rect(0, 98, 256, 3, 0x0c);
            for (int x = 0; x < 270; x += 8)
            {
                int y = 85 - Math.Abs(x % 88 - 44) / 3;
                Disk(c, x, y, 8, 0x0a);
                Tile(c, x, y, 0x2a, 0x807c3c3e1e0e0200);
                Disk(c, x, 128 + x % 7, 14, 0x0a);
                Tile(c, x, 114 + x % 13, 0x1b, 0x011e3e3c7c787020);
            }
            Deck(c, 0);
            GraveBench(c, 137, 125, 110);
            // A tied purse opposite the luminous sprouting seed.
            Disk(c, 164, 114, 10, 0x27);
            c.Rect(158, 99, 12, 6, 0x27);
            c.Rect(159, 104, 10, 3, 0x17);
            Tile(c, 160, 111, 0x07, 0x103c507c14143c10);
            int ySeed = 112 + (int)(Math.Sin(t * .45) * 2);
            Disk(c, 216, ySeed, 8, 0x0a);
            Disk(c, 216, ySeed, 6, 0x2a);
            Disk(c, 214, ySeed - 2, 2, 0x39);
            Tile(c, 208, ySeed - 14, 0x39, 0x80fc7e7e3e1e0602);
            Tile(c, 216, ySeed - 14, 0x2b, 0x013f7e7e7c786040);
            for (int j = 0; j < 5; j++)
                Tile(c, 193 + j * 9, 114 - ((t + j * 13) & 31), White, 0x0010381000000000);
        }
    }
}
