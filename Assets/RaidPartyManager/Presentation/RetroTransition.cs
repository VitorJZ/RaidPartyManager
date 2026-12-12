using System;
using static RaidPartyManager.Presentation.NesCanvas;

namespace RaidPartyManager.Presentation
{
    // Composite the last displayed frame over the live one, before palette lookup.
    // The scene loader and the battle clock never wait for this effect.
    internal sealed class RetroTransition
    {
        private enum Style { None, Fade, Scroll, Blinds, Checker, Iris }

        private const byte Black = 0x0f;
        private readonly byte[] previous = new byte[W * H];
        private Style style;
        private bool reverse;
        private float ticks;

        private static bool Facility(string scene) => scene is "DockShop" or "TalentMarket" or "Camp" or "Tavern";

        internal void Begin(NesCanvas canvas, string from, string to, bool newFloor, bool boss, StageTurn turn)
        {
            bool leaving = to == "Town" && Facility(from);
            reverse = leaving || turn == StageTurn.Reverse;
            if (newFloor || from == "MainMenu" || to == "MainMenu")
                style = Style.Fade;
            else if (to == "EventBattle" || AdventureFlow.IsBattleScene(to))
                style = boss || to == "BloodMoonHunt" ? Style.Iris : Style.Checker;
            else if (leaving || from == "Town" && Facility(to))
                style = Style.Blinds;
            else
                style = Style.Scroll;

            canvas.CopyTo(previous);
            ticks = 0;
        }

        internal void Finish() => style = Style.None;

        internal void Composite(byte[] pixels, float seconds)
        {
            if (style == Style.None) return;
            // A scene's first frame can include asset load time. Never let a single
            // render consume more than two 60 Hz steps, even on a cold load.
            int frame = (int)ticks;
            ticks += Math.Clamp(seconds * 60, 0, 2);
            int half = style == Style.Iris ? 10 : 8;
            if (frame >= 2 * half) { Finish(); return; }
            if (style == Style.Scroll)
            {
                Scroll(pixels, frame * (W / 16));
                return;
            }

            bool closing = frame < half;
            if (closing) previous.CopyTo(pixels, 0);
            if (frame == 0) return;
            int cover = closing ? frame : 2 * half - frame;
            switch (style)
            {
                case Style.Fade:
                    Darken(pixels, (cover + 1) / 2);
                    break;
                case Style.Blinds:
                    for (int y = 0; y < H; y += 16)
                        Array.Fill(pixels, Black, (y + (closing != reverse ? 0 : 16 - cover * 2)) * W, cover * 2 * W);
                    break;
                case Style.Checker:
                    Checker(pixels, cover, closing);
                    break;
                case Style.Iris:
                    // Upon entering, open over the enemy line first.
                    Iris(pixels, closing ? 128 : 168, 112, (half - cover) * (closing ? 19 : 22));
                    break;
            }
        }

        private void Scroll(byte[] pixels, int travel)
        {
            int remaining = W - travel;
            for (int y = 0; y < W * H; y += W)
            {
                Buffer.BlockCopy(pixels, y + (reverse ? remaining : 0), pixels, y + (reverse ? 0 : remaining), travel);
                Buffer.BlockCopy(previous, y + (reverse ? 0 : travel), pixels, y + (reverse ? travel : 0), remaining);
            }
        }

        private static void Darken(byte[] pixels, int steps)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                int index = pixels[i];
                if (index == 0x30) index = 0x20; // Shared white.
                if (index == 0x3d) index = 0x10; // Light grey has no darker hue column.
                int dim = index - steps * 16;
                pixels[i] = dim < 0 || (index & 15) >= 13 ? Black : (byte)dim;
            }
        }

        private static void Checker(byte[] pixels, int cover, bool closing)
        {
            // The second set of tiles fills the gaps after the first reaches 16x16.
            for (int y = 0; y < H; y += 16)
            for (int x = 0; x < W; x += 16)
            {
                bool first = ((x ^ y) & 16) == 0;
                int size = Math.Clamp(cover * 4 - (first == closing ? 0 : 16), 0, 16);
                int inset = (16 - size) / 2;
                for (int row = 0; row < size; row++)
                    Array.Fill(pixels, Black, (y + inset + row) * W + x + inset, size);
            }
        }

        private static void Iris(byte[] pixels, int cx, int cy, int radius)
        {
            for (int y = 0; y < H; y += 2)
            {
                int d = y + 1 - cy;
                int dx = (int)Math.Sqrt(Math.Max(0, radius * radius - d * d)) & ~1;
                int left = Math.Max(0, cx - dx), right = Math.Min(W, cx + dx);
                for (int i = y * W; i < (y + 2) * W; i += W)
                {
                    Array.Fill(pixels, Black, i, left);
                    Array.Fill(pixels, Black, i + right, W - right);
                }
            }
        }
    }
}
