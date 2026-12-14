using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Pixel primitives for short effects. No textures, per-frame random draws or
    // object pools. A paused frame and a frame replayed at double speed agree.
    internal static class RetroInk
    {
        // Unit circle, 32 steps, positive Y points down.
        private static readonly int[] Sines =
            { 0, 6, 12, 18, 23, 27, 30, 31, 32, 31, 30, 27, 23, 18, 12, 6,
              0,-6,-12,-18,-23,-27,-30,-31,-32,-31,-30,-27,-23,-18,-12,-6 };
        internal static int Cos(int a, int r) => Sines[(a + 8) & 31] * r / 32;
        internal static int Sin(int a, int r) => Sines[a & 31] * r / 32;
        internal static void Arc(NesCanvas c, int x, int y, int rx, int ry, int color, int start = 0, int length = 32)
        {
            int lastX = x + Cos(start, rx), lastY = y + Sin(start, ry);
            for (int i = 1; i <= length; i++)
            {
                int u = x + Cos(start + i, rx), v = y + Sin(start + i, ry);
                c.Line(lastX, lastY, u, v, color);
                lastX = u; lastY = v;
            }
        }

        internal static void Glint(NesCanvas c, int x, int y, int r, int edge, int core = 0x30)
        {
            if (r < 1) return;
            c.Rect(x - r, y, r * 2 + 1, 1, edge);
            c.Rect(x, y - r, 1, r * 2 + 1, edge);
            if (r > 2) c.Rect(x - 1, y - 1, 3, 3, edge);
            c.Pixel(x, y, core);
        }

        internal static void Drop(NesCanvas c, int x, int y, int r, int color)
        {
            for (int i = -r; i <= r; i++)
            {
                int w = (int)Math.Sqrt(r * r - i * i);
                c.Rect(x - w, y + i, 2 * w + 1, 1, color);
            }
        }

        internal static void Shards(NesCanvas c, int x, int y, int frame, int radius, int color, int count = 8)
        {
            if (frame < 0 || frame >= 8) return;
            for (int i = 0; i < count; i++)
            {
                int angle = i * 32 / count + 1;
                int dist = 2 + radius * (frame + 1) * (i % 2 + 3) / 32;
                int start = Math.Max(0, dist - (8 - frame));
                int endX = x + Cos(angle, dist), endY = y + Sin(angle, dist);
                c.Line(x + Cos(angle, start), y + Sin(angle, start), endX, endY, color);
                c.Pixel(endX, endY, (i & 1) == 0 ? 0x30 : 0x37);
            }
        }

        internal static void Bolt(NesCanvas c, int x1, int y1, int x2, int y2, int f, int color)
        {
            bool vertical = Math.Abs(y2 - y1) > Math.Abs(x2 - x1);
            int count = Mathf.Clamp(Math.Max(Math.Abs(y2 - y1), Math.Abs(x2 - x1)) / 5, 2, 16);
            int a = x1, b = y1;
            for (int i = 1; i <= count; i++)
            {
                int jolt = i == count ? 0 : (((i + f) & 1) * 2 - 1) * (2 + (i * 11 + f * 3 & 3));
                int u = x1 + (x2 - x1) * i / count + (vertical ? jolt : 0);
                int v = y1 + (y2 - y1) * i / count + (vertical ? 0 : jolt);
                c.Line(a + 1,b + 1,u + 1,v + 1,color);
                c.Line(a,b,u,v,0x30);
                a = u; b = v;
            }
        }

        internal static void Stamp(NesCanvas c, int x, int y, string rows, int a, int b, int light = 0x30)
        {
            int u = x;
            foreach (char pixel in rows)
            {
                if (pixel == '/') { u = x; y++; continue; }
                if (pixel != '.') c.Pixel(u, y, pixel switch { 'a' => a, 'b' => b, '+' => light, _ => 0x0f });
                u++;
            }
        }
    }
}
