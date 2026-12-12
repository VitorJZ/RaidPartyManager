using System;
using RaidPartyManager.Run;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroScenery
    {
        // Keep the working parts below the dialogue (y=76) and to the right of the party.
        private static bool CapitalEvent(NesCanvas c, AdventureEventKind kind, int t)
        {
            switch (kind)
            {
                case AdventureEventKind.FareGate: Station(c, t); break;
                case AdventureEventKind.DeadMail: PneumaticPost(c, t); break;
                case AdventureEventKind.TimeOffice: TimeOffice(c, t); break;
                case AdventureEventKind.WaterCharter: WaterTower(c, t); break;
                case AdventureEventKind.ClinicQueue: Clinic(c, t); break;
                case AdventureEventKind.WrongSwitch: Junction(c, t); break;
                case AdventureEventKind.ElectionPress: BallotPress(c, t); break;
                case AdventureEventKind.BoilerUnion: Boiler(c, t); break;
                case AdventureEventKind.SeedArchive: Greenhouse(c, t); break;
                case AdventureEventKind.SpareHands: Workshop(c, t); break;
                case AdventureEventKind.GoldStandard: Mint(c, t); break;
                case AdventureEventKind.LastMeridian: Observatory(c, t); break;
                default: return false;
            }
            return true;
        }

        private static void CapitalPanel(NesCanvas c, int x, int y, int w, int h, int body, int rim)
        {
            c.Rect(x, y, w, h, Black);
            c.Rect(x + 1, y + 1, w - 2, h - 2, body);
            c.Rect(x + 1, y + 1, w - 2, 1, rim);
            c.Rect(x + 2, y + 2, 1, h - 4, rim);
        }

        private static void CapitalRim(NesCanvas c, int x, int y, int r, int face, int rim = 0x27)
        {
            Disk(c, x, y, r, Black);
            Disk(c, x, y, r - 1, rim);
            Disk(c, x, y, r - 3, face);
        }

        private static void PipeStack(NesCanvas c, int x, int bottom)
        {
            CapitalPanel(c, x, 0, 13, bottom, 0x07, 0x17);
            c.Rect(x + 4, 0, 4, bottom, 0x17);
            c.Rect(x + 4, 0, 1, bottom, 0x27);
            for (int y = bottom - 6; y > 0; y -= 30)
                CapitalPanel(c, x - 2, y, 17, 6, 0x17, 0x27);
        }

        private static void Station(NesCanvas c, int t)
        {
            // Carriages roll past the last closed ticket gate.
            c.Clear(0x0c);
            for (int x = 0; x < 256; x += 32)
            {
                c.Line(x, 18, x + 32, 67, Black);
                c.Line(x + 32, 18, x, 67, Black);
                c.Rect(x, 18, 2, 52, Black);
            }
            CapitalPanel(c, -1, 69, 259, 58, 0x01, 0x21);
            c.Rect(0, 80, 256, 31, 0x0c);
            c.Rect(0, 112, 256, 3, 0x27);
            for (int x = -32 + (t & 31); x < 256; x += 32)
            {
                CapitalPanel(c, x, 84, 26, 22, 0x27, 0x17);
                c.Rect(x + 3, 87, 20, 15, 0x37);
                c.Rect(x + 12, 86, 2, 18, 0x17);
                c.Rect(x + 1, 91, 24, 1, 0x17);
                Disk(c, x + 4, 125, 6, Black);
            }
            c.Rect(0, 130, 256, 15, 0x2d);
            for (int x = 12; x < 256; x += 108) PipeStack(c, x, 137);
            CapitalPanel(c, 144, 110, 16, 35, 0x00, 0x10);
            CapitalPanel(c, 150, 113, 80, 9, 0x37, White);
            for (int x = 154; x < 222; x += 12)
                for (int j = 0; j < 6; j++) c.Rect(x + j, 115 + j, 5, 1, 0x16);
            CapitalPanel(c, 211, 98, 29, 47, 0x0c, 0x2c);
            CapitalPanel(c, 207, 100, 36, 7, 0x17, 0x27);
            CapitalRim(c, 225, 89, 11, 0x16);
            c.Rect(219, 88, 13, 3, (t & 7) < 6 ? White : 0x26);
            c.Rect(217, 112, 18, 5, Black);
            c.Rect(220, 115, 12, 11, 0x37);
            c.Rect(222, 118, 7, 2, 0x16);
            Stone(c, false);
        }

        private static void PneumaticPost(NesCanvas c, int t)
        {
            Interior(c, true);
            for (int x = 0; x < 130; x += 26)
            {
                PipeStack(c, x, 144);
                int y = 81 + x / 2 % 22;
                CapitalRim(c, x + 6, y, 10, 0x0c, 0x17);
                Tile(c, x + 3, y - 4, 0x37, 0xff81c3a5998181ff);
            }
            for (int i = 0; i < 2; i++)
            {
                int x = 165 + 55 * i, glass = i == 0 ? 0x1c : 0x15;
                PipeStack(c, x - 6, 144);
                CapitalPanel(c, x - 19, 59, 39, 74, i == 0 ? 0x0c : 0x05, glass);
                c.Rect(x - 15, 65, 3, 62, glass);
                c.Rect(x + 13, 65, 2, 62, glass);
                for (int y = 65; y <= 128; y += 63)
                    CapitalPanel(c, x - 23, y, 47, 9, 0x17, 0x27);
                for (int j = 0; j < 3; j++)
                    Tile(c, x - 4, 80 + 6 * j, (t / 2 + j) % 3 == 0 ? White : glass, 0x183c66c300000000);
                int mail = 101 + Math.Abs((t + i * 8) % 16 - 8);
                CapitalPanel(c, x - 12, mail, 25, 16, 0x37, White);
                c.Line(x - 11, mail + 1, x, mail + 9, 0x17);
                c.Line(x + 11, mail + 1, x, mail + 9, 0x17);
                Disk(c, x, mail + 9, 3, i == 0 ? 0x16 : 0x1a);
            }
        }

        private static void TimeOffice(NesCanvas c, int t)
        {
            Interior(c, false);
            for (int x = 1; x < 147; x += 23)
                for (int y = 20; y <= 130; y += 18)
                {
                    CapitalPanel(c, x, y, 22, 18, 0x07, 0x17);
                    if ((x + y / 2) % 5 == 0) continue;
                    c.Rect(x + 4, y + 3, 14, 10, 0x37);
                    c.Rect(x + 6, y + 5, 7, 2, 0x17);
                    for (int j = 0; j < 3; j++) c.Rect(x + 6 + j * 4, y + 9, 2, 2, 0x07);
                    c.Rect(x + 2, y + 12, 18, 2, 0x17);
                }
            CapitalPanel(c, 152, 63, 87, 82, 0x07, 0x27);
            CapitalPanel(c, 157, 83, 77, 60, 0x0c, 0x17);
            for (int side = -1; side <= 1; side += 2)
                CapitalPanel(c, 189 + side * 31, 75, 12, 65, 0x17, 0x27);
            int bob = 195 + Math.Abs(t % 32 - 16) - 8;
            c.Line(195, 111, bob, 133, 0x27);
            CapitalRim(c, bob, 133, 6, 0x38);
            CapitalRim(c, 195, 99, 24, 0x37);
            for (int j = 0; j < 12; j++)
            {
                double a = j * Math.PI / 6;
                c.Rect(194 + (int)(18 * Math.Cos(a)), 98 + (int)(18 * Math.Sin(a)), 2, 2, 0x07);
            }
            double minute = t / 4 % 60 * Math.PI / 30;
            c.Line(195, 99, 185, 94, Black);
            c.Line(195, 99, 195 + (int)(15 * Math.Sin(minute)), 99 - (int)(15 * Math.Cos(minute)), Black);
            Disk(c, 195, 99, 2, 0x16);
        }

        private static void WaterTower(NesCanvas c, int t)
        {
            Sky(c, 1, t);
            Hills(c, 64, 0x1c, 0x3c, 14);
            Water(c, 105, t, false);
            for (int x = 11; x < 256; x += 32)
            {
                c.Line(x, 97, x + 32, 114, 0x0c);
                c.Line(x + 32, 97, x, 114, 0x0c);
                c.Rect(x, 95, 3, 30, 0x0c);
            }
            CapitalPanel(c, -1, 90, 181, 9, 0x0c, 0x10);
            CapitalPanel(c, 135, 90, 19, 20, 0x0c, 0x10);
            c.Rect(137, 110, 15, 28, 0x2c);
            for (int i = 0; i < 9; i++)
            {
                c.Rect(137 + i * 5 % 15, 110 + (t * 2 + i * 7) % 24, 2, 4, 0x3c);
                Disk(c, 132 + i * 3, 138 - ((t + i) & 3), 3, White);
            }
            for (int x = 174; x <= 222; x += 48) CapitalPanel(c, x, 96, 10, 48, 0x00, 0x10);
            c.Line(179, 109, 227, 140, Black);
            c.Line(227, 109, 179, 140, Black);
            CapitalPanel(c, 166, 52, 73, 63, 0x0c, 0x10);
            c.Rect(171, 68, 63, 39, 0x11);
            for (int x = 171; x < 234; x++)
                c.Rect(x, 85 + Math.Abs((t + x) % 12 - 6) / 2, 1, 17, 0x2c);
            for (int x = 177; x <= 229; x += 6) c.Rect(x, 76, 2, 30, 0x3c);
            for (int y = 70; y <= 107; y += 37) CapitalPanel(c, 162, y, 81, 7, 0x00, 0x10);
            CapitalRim(c, 202, 117, 15, 0x0c, 0x16);
            for (int j = 0; j < 3; j++)
            {
                double a = j * Math.PI / 3;
                int dx = (int)(13 * Math.Cos(a)), dy = (int)(13 * Math.Sin(a));
                c.Line(202 + dx, 117 + dy, 202 - dx, 117 - dy, 0x26);
            }
            Disk(c, 202, 117, 4, 0x16);
            Deck(c, 0);
        }

        private static void Clinic(NesCanvas c, int t)
        {
            c.Clear(0x1c);
            for (int y = 16; y < 112; y += 16)
                for (int x = 0; x < 256; x += 16)
                    c.Rect(x, y, 15, 15, 0x3c);
            c.Rect(0, 111, 256, 5, 0x0c);
            CapitalPanel(c, 16, 69, 95, 45, 0x0c, 0x1c);
            c.Rect(23, 80, 80, 28, Black);
            for (int x = 25; x <= 80; x += 25)
            {
                c.Rect(x, 95, 8, 1, 0x2a);
                c.Line(x + 7, 95, x + 10, 86, 0x2a);
                c.Line(x + 10, 86, x + 13, 103, 0x2a);
                c.Line(x + 13, 103, x + 16, 95, 0x2a);
                c.Rect(x + 16, 95, 9, 1, 0x2a);
            }
            c.Rect(23 + t * 3 % 75, 81, 4, 26, Black);
            CapitalRim(c, 186, 93, 16, White, 0x1c);
            c.Rect(183, 83, 7, 21, 0x16);
            c.Rect(176, 90, 21, 7, 0x16);
            c.Rect(239, 74, 3, 70, 0x00);
            CapitalPanel(c, 220, 77, 17, 21, White, 0x10);
            c.Rect(223, 79, 11, 11, 0x23);
            c.Rect(228, 98, 1, 20, White);
            c.Rect(228, 98 + t % 16, 1, 3, 0x13);
            for (int x = 147; x < 234; x += 83)
            {
                CapitalPanel(c, x, 111, 7, 32, 0x10, White);
                Disk(c, x + 3, 141, 3, Black);
            }
            CapitalPanel(c, 153, 118, 77, 15, 0x21, White);
            CapitalPanel(c, 209, 112, 20, 9, White, 0x31);
            c.Rect(155, 129, 73, 2, 0x11);
            Stone(c, false);
        }

        private static void Junction(NesCanvas c, int t)
        {
            Sky(c, 3, t);
            Hills(c, 54, 0x17, 0x37, 7);
            c.Rect(0, 108, 256, 37, 0x07);
            for (int side = -1; side <= 1; side += 2)
            {
                int x = 111 + side * 70;
                CapitalRim(c, x, 96, 23, Black, 0x00);
                c.Rect(x - 23, 96, 47, 24, 0x00);
                c.Rect(x - 20, 96, 41, 24, Black);
                c.Rect(x - 25, 111, 51, 9, 0x07);
                for (int j = -2; j <= 2; j++) c.Rect(x + j * 8 - 1, 81 + j * j * 2, 2, 2, 0x10);
                c.Rect(x - 2, 87, 5, 5, side == -1 ? 0x2a : 0x26);
                for (int j = 0; j < 9; j++)
                    c.Rect(x - side * 8 * j - 11 - j * 2, 105 + j * 4, 23 + j * 4, 2, 0x17);
                for (int rail = -1; rail <= 1; rail += 2)
                {
                    int end = 111 + rail * 17;
                    c.Line(x + rail * 6, 104, end, 140, 0x10);
                    c.Line(x + rail * 6, 105, end, 141, 0x37);
                    c.Line(end, 140, end, 144, 0x37);
                }
            }
            CapitalPanel(c, 206, 130, 45, 15, 0x17, 0x27);
            for (int i = -3; i <= 3; i++) c.Line(225 + i, 133, 238 + i, 93, i == -1 ? 0x10 : Black);
            CapitalRim(c, 238, 93, 10, 0x16, 0x26);
            c.Rect(234, 89, 5, 2, (t & 15) < 4 ? White : 0x26);
            CapitalRim(c, 225, 133, 8, 0x17);
            Stone(c, false);
        }

        private static void BallotPress(NesCanvas c, int t)
        {
            c.Clear(0x01);
            for (int x = 17; x < 256; x += 60)
            {
                c.Rect(x, 16, 37, 79, 0x16);
                for (int i = 0; i < 19; i++) c.Rect(x + i, 95 + i, 37 - 2 * i, 1, 0x16);
                for (int i = -8; i <= 8; i++) c.Rect(x + 10 + Math.Abs(i), 90 + i, 17 - 2 * Math.Abs(i), 1, 0x37);
                c.Rect(x + 2, 16, 1, 78, 0x27);
                c.Rect(x + 34, 16, 1, 78, 0x27);
            }
            c.Rect(0, 125, 256, 20, 0x07);
            CapitalPanel(c, 133, 120, 120, 25, 0x17, 0x27);
            for (int x = 151; x < 246; x += 76)
            {
                CapitalPanel(c, x, 75, 11, 60, 0x0c, 0x10);
                CapitalRim(c, x + 5, 104, 11, 0x17);
            }
            CapitalPanel(c, 161, 80, 66, 39, 0x07, 0x27);
            CapitalPanel(c, 187, 73, 14, 25, 0x10, 0x37);
            CapitalPanel(c, 172, 86 + Math.Abs(t % 16 - 8), 44, 9, 0x16, 0x26);
            CapitalPanel(c, 155, 103, 78, 14, 0x00, 0x10);
            int y = 116 + t % 16;
            c.Rect(173, 116, 43, y - 104, 0x37);
            c.Rect(179, y + 2, 15, 2, 0x17);
            c.Rect(179, y + 6, 21, 2, 0x17);
            Disk(c, 208, y + 6, 4, 0x16);
            Deck(c, 0);
        }

        private static void Boiler(NesCanvas c, int t)
        {
            Interior(c, false);
            for (int x = 7; x < 135; x += 30)
            {
                PipeStack(c, x, 145);
                CapitalRim(c, x + 6, 108 - x % 21, 12, 0x07, 0x16);
                c.Rect(x - 4, 107 - x % 21, 21, 3, 0x16);
            }
            CapitalPanel(c, 139, 63, 103, 82, 0x06, 0x17);
            for (int x = 146; x < 240; x += 88)
                for (int y = 82; y <= 140; y += 10) Disk(c, x, y, 2, 0x27);
            CapitalPanel(c, 156, 118, 69, 27, Black, 0x17);
            for (int x = 172; x <= 211; x += 18) Fire(c, x, 141, t + x);
            for (int x = 161; x < 224; x += 8) c.Rect(x, 119, 3, 25, Black);
            CapitalRim(c, 190, 99, 19, 0x37);
            for (int i = -5; i <= 5; i++)
            {
                double a = i * Math.PI / 10;
                c.Rect(189 + (int)(12 * Math.Sin(a)), 98 - (int)(12 * Math.Cos(a)), 2, 2, i >= 3 ? 0x16 : Black);
            }
            c.Line(190, 99, 201, 92 + (t & 3), 0x16);
            Disk(c, 190, 99, 2, Black);
            Smoke(c, 221, 104, t, 0x10);
            Deck(c, 0);
        }

        private static void Greenhouse(NesCanvas c, int t)
        {
            c.Clear(0x3b);
            Forest(c, 49, 0x1b, 0x2b, 1);
            for (int x = -24; x < 256; x += 36)
            {
                c.Rect(x, 12, 4, 125, 0x0b);
                c.Line(x, 79, x + 36, 100, 0x0b);
                c.Line(x + 36, 79, x, 100, 0x0b);
            }
            c.Rect(0, 99, 256, 46, 0x0b);
            for (int x = 0; x < 125; x += 26)
                for (int y = 103; y < 141; y += 14)
                {
                    CapitalPanel(c, x, y, 26, 14, 0x17, 0x27);
                    c.Rect(x + 9, y + 5, 8, 3, 0x37);
                }
            CapitalPanel(c, 133, 126, 117, 19, 0x07, 0x27);
            for (int x = 151; x < 249; x += 40)
            {
                int y = x == 191 ? 94 : 107;
                CapitalRim(c, x, y, 18, 0x0c, 0x3b);
                c.Rect(x - 17, y, 35, 126 - y, 0x3b);
                c.Rect(x - 15, y, 31, 126 - y, 0x0c);
                c.Rect(x - 12, y - 3, 2, 13, 0x2c);
                c.Rect(x, y, 2, 123 - y, 0x2a);
                for (int j = y + 3; j <= 118; j += 9)
                {
                    Tile(c, x - 7, j, 0x2a, 0x80f8fc7c3e0e0200);
                    Tile(c, x + 1, j - 3, 0x29, 0x011f3f3e7c704000);
                }
                Disk(c, x, y - 2, 5, 0x27);
                Disk(c, x - 1, y - 4, 2, 0x38);
                c.Rect(x + 10, 118 - (t + x) % 25, 2, 2, 0x3b);
                CapitalPanel(c, x - 18, 122, 37, 7, 0x17, 0x27);
            }
            Deck(c, 0);
        }

        private static void Workshop(NesCanvas c, int t)
        {
            c.Clear(0x0c);
            for (int x = 0; x < 256; x += 12) c.Rect(x, 16, 1, 128, 0x1c);
            for (int y = 16; y < 145; y += 12) c.Rect(0, y, 256, 1, 0x1c);
            for (int x = 12; x < 96; x += 27)
            {
                c.Rect(x, 94, 4, 20, Black);
                Disk(c, x + 1, 90, 7, Black);
                Disk(c, x + 1, 87, 4, 0x0c);
            }
            CapitalPanel(c, -1, 133, 258, 12, 0x00, 0x10);
            CapitalPanel(c, 178, 124, 19, 10, 0x17, 0x27);
            CapitalPanel(c, 167, 118, 41, 9, 0x00, 0x10);
            for (int side = -1; side <= 1; side += 2)
            {
                int x = 187 + side * 46;
                int tip = 187 + side * (10 + Math.Abs(t % 16 - 8));
                for (int i = -5; i <= 5; i++)
                {
                    int color = Math.Abs(i) == 5 ? Black : i < -1 ? 0x27 : 0x17;
                    c.Line(x + i, 131, x + side * 6 + i, 91, color);
                    c.Line(x + side * 6, 91 + i, tip, 106 + i, color);
                }
                CapitalRim(c, x, 131, 8, 0x00);
                CapitalRim(c, x + side * 6, 91, 11, 0x00);
                Disk(c, x + side * 6, 91, 4, 0x10);
                CapitalRim(c, tip, 106, 7, 0x00);
                c.Line(tip, 106, tip - side * 8, 114, White);
            }
            if (Math.Abs(t % 16 - 8) < 3)
                Tile(c, 184, 109, 0x38, 0x10105438fe385410);
            Stone(c, false);
        }

        private static void Mint(NesCanvas c, int t)
        {
            c.Clear(0x07);
            for (int x = 0; x < 256; x += 62)
            {
                CapitalPanel(c, x, 16, 20, 127, 0x17, 0x27);
                CapitalPanel(c, x - 5, 131, 30, 14, 0x17, 0x27);
                c.Rect(x + 6, 16, 4, 115, 0x07);
            }
            CapitalRim(c, 70, 99, 38, 0x00, 0x10);
            CapitalRim(c, 70, 99, 28, 0x0c, 0x2d);
            for (int j = 0; j < 6; j++)
            {
                double a = j * Math.PI / 3;
                c.Line(70, 99, 70 + (int)(23 * Math.Cos(a)), 99 + (int)(23 * Math.Sin(a)), 0x10);
            }
            CapitalRim(c, 70, 99, 8, 0x07);
            CapitalPanel(c, 126, 137, 132, 8, 0x17, 0x37);
            CapitalPanel(c, 188, 84, 9, 54, 0x27, 0x38);
            CapitalPanel(c, 173, 131, 39, 8, 0x27, 0x38);
            int dy = Math.Abs(t % 24 - 12) / 3 - 2;
            for (int side = -1; side <= 1; side += 2)
            {
                int x = 192 + side * 36, y = 90 + side * (dy + 3);
                for (int j = 0; j < 4; j++) c.Line(192, 89 + j, x, y + j, j == 0 ? 0x38 : 0x27);
                c.Line(x, y, x - 17, y + 29, 0x38);
                c.Line(x, y, x + 17, y + 29, 0x38);
                for (int j = 0; j < 6; j++) c.Rect(x - 18 + j * 2, y + 29 + j, 37 - j * 4, 1, j == 0 ? 0x38 : 0x27);
                for (int j = 0; j < 3 + side; j++)
                    CapitalPanel(c, x - 7, y + 25 - 4 * j, 15, 5, 0x27, 0x38);
            }
            CapitalRim(c, 192, 89, 8, 0x16);
            Stone(c, false);
        }

        private static void Observatory(NesCanvas c, int t)
        {
            c.Clear(0x03);
            Disk(c, 124, 164, 139, 0x23);
            Disk(c, 124, 164, 135, Black);
            Disk(c, 124, 164, 130, 0x02);
            for (int i = 0; i < 102; i++)
            {
                int x = (i * 53) & 255, y = 34 + (i * i * 7 + i * 5) % 101;
                if ((x - 124) * (x - 124) + (y - 164) * (y - 164) > 128 * 128) continue;
                if ((t + i) % 22 < 2) Tile(c, x - 3, y - 3, White, 0x0010107c10100000);
                else c.Pixel(x, y, 0x32);
            }
            CapitalRim(c, 68, 99, 15, 0x23, 0x33);
            for (int i = -28; i <= 28; i++)
            {
                int dy = (int)Math.Sqrt(784 - i * i) / 5;
                c.Pixel(68 + i, 99 + dy - i / 3, 0x37);
                c.Pixel(68 + i, 99 - dy - i / 3, 0x37);
            }
            for (int x = 0; x < 256; x += 15) c.Rect(x, 130, 3, 15, Black);
            c.Rect(0, 130, 256, 3, Black);
            for (int i = -2; i <= 2; i++)
                for (int x = 163; x <= 219; x += 28) c.Line(191 + i, 109, x + i, 144, i == 0 ? 0x27 : Black);
            for (int i = 0; i <= 72; i++)
            {
                int x = 151 + i, y = 125 - i / 2;
                int r = i < 20 ? 5 : i < 46 ? 8 : 11;
                c.Rect(x, y - r, 1, r * 2 + 1, Black);
                c.Rect(x, y - r + 1, 1, r * 2 - 2, i % 22 < 5 ? 0x27 : 0x17);
                c.Rect(x, y - r + 3, 1, 2, 0x37);
            }
            CapitalRim(c, 223, 89, 12, 0x11);
            Disk(c, 220, 86, 3, 0x3c);
            CapitalRim(c, 191, 111, 8, 0x07);
            Stone(c, true);
        }
    }
}
