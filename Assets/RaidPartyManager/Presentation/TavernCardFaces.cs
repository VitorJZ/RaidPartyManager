using System;
using System.Collections.Generic;
using RaidPartyManager.Run;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed class TavernCardFaces : IDisposable
    {
        private const int Width = 48, Height = 72;
        private static readonly Color32 Paper = new(244, 229, 197, 255);
        private static readonly Color32 Ink = new(48, 39, 39, 255);
        private static readonly Color32 Red = new(130, 35, 52, 255);
        private static readonly string[] Digits =
        {
            "7575757", "2622227", "7174777", "7171177", "5571111", "7471177", "7475577", "7112222",
            "7575577", "7571117", "2575555", "7771117", "7565557", "7575335"
        };
        private readonly Dictionary<int, Texture2D> cards = new();

        internal Texture2D Back => Texture(-1, default);
        internal Texture2D Face(PlayingCard card) => Texture(card.Rank * 4 + (int)card.Suit, card);

        private Texture2D Texture(int key, PlayingCard card)
        {
            if (cards.TryGetValue(key, out var loaded)) return loaded;
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Width * Height];
            bool back = key == -1;
            var ink = card.Suit is CardSuit.Hearts or CardSuit.Diamonds ? Red : Ink;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int edge = Math.Min(Math.Min(x, Width - 1 - x), Math.Min(y, Height - 1 - y));
                if (edge == 0 && (x < 2 || x >= Width - 2) && (y < 2 || y >= Height - 2)) continue;
                if (back)
                {
                    bool motif = (x + y) % 8 == 0 || (x - y) % 8 == 0;
                    pixels[y * Width + x] = edge < 3 || edge == 5 || edge > 7 && motif ? Paper : Red;
                }
                else pixels[y * Width + x] = edge == 2 ? new Color32(171, 134, 94, 255) : Paper;
            }
            if (!back)
            {
                int glyph = card.Rank switch { 14 => 10, 13 => 13, 12 => 12, 11 => 11, 10 => 1, _ => card.Rank };
                Corner(glyph, 5, 52, false);
                Corner(glyph, 5, 52, true);
                if (card.Rank == 10)
                {
                    Corner(0, 12, 52, false);
                    Corner(0, 12, 52, true);
                }
                for (int y = -12; y <= 12; y++)
                for (int x = -12; x <= 12; x++)
                    if (Suit(card.Suit, x, y)) pixels[(36 + y) * Width + 24 + x] = ink;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            cards[key] = texture;
            return texture;

            void Corner(int glyph, int left, int bottom, bool invert)
            {
                for (int y = 0; y < 14; y++)
                for (int x = 0; x < 6; x++)
                {
                    if (((Digits[glyph][6 - y / 2] - '0') & (4 >> (x / 2))) == 0) continue;
                    int px = left + x, py = bottom + y;
                    if (invert) (px, py) = (Width - 1 - px, Height - 1 - py);
                    pixels[py * Width + px] = ink;
                }
            }
        }

        private static bool Suit(CardSuit suit, int x, int y)
        {
            bool Lobe(int cx, int cy, int radius) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius;
            int half = Math.Abs(x);
            return suit switch
            {
                CardSuit.Diamonds => half * 12 + Math.Abs(y) * 10 < 120,
                CardSuit.Hearts => Lobe(-5, 4, 6) || Lobe(5, 4, 6) || y <= 3 && half * 3 < (y + 12) * 2,
                CardSuit.Spades => Lobe(-5, -3, 5) || Lobe(5, -3, 5) || y >= -4 && half * 3 < (13 - y) * 2 || y < 0 && half <= 2,
                _ => Lobe(0, 6, 5) || Lobe(-5, -1, 5) || Lobe(5, -1, 5) || y < 0 && half <= 2
            };
        }

        public void Dispose()
        {
            foreach (var texture in cards.Values) UnityEngine.Object.Destroy(texture);
        }
    }
}
