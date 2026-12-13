using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // The only draw target in retro mode. Each pixel is an index, not RGBA.
    internal sealed class NesCanvas
    {
        internal const int W = 256, H = 240;
        // 2C02 palette. Black, white and the unused emphasis slots alias existing entries.
        internal static readonly Color32[] Palette = Array.ConvertAll(new[]
        {
            0x666666,0x002a88,0x1412a7,0x3b00a4,0x5c007e,0x6e0040,0x6c0600,0x561d00,
            0x333500,0x0b4800,0x005200,0x004f08,0x00404d,0,0,0,
            0xadadad,0x155fd9,0x4240ff,0x7527fe,0xa01acc,0xb71e7b,0xb53120,0x994e00,
            0x6b6d00,0x388700,0x0c9300,0x008f32,0x007c8d,0,0,0,
            0xfffeff,0x64b0ff,0x9290ff,0xc676ff,0xf36aff,0xfe6ecc,0xfe8170,0xea9e22,
            0xbcbe00,0x88d800,0x5ce430,0x45e082,0x48cdde,0x4f4f4f,0,0,
            0xfffeff,0xc0dfff,0xd3d2ff,0xe8c8ff,0xfbc2ff,0xfec4ea,0xfeccc5,0xf7d8a5,
            0xe4e594,0xcfef96,0xbdf4ab,0xb3f3cc,0xb5ebf2,0xb8b8b8,0,0
        }, rgb => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));

        private readonly byte[] pixels = new byte[W * H];
        private readonly Color32[] rgba = new Color32[W * H];
        // 12 bitmap rows per codepoint. Derived from Fusion Pixel 12px Mono zh_hans
        // under SIL OFL 1.1. Attribution and source in StreamingAssets/Licenses/RetroFont.txt.
        private readonly byte[] font = Resources.Load<TextAsset>("Harbour12").bytes;

        internal void CopyTo(byte[] frame) => pixels.CopyTo(frame, 0);

        internal void Apply(RetroTransition transition, float seconds) => transition.Composite(pixels, seconds);

        internal void Present(Texture2D output)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    rgba[(H - 1 - y) * W + x] = Palette[pixels[y * W + x]];
            output.SetPixels32(rgba);
            output.Apply(false, false);
        }

        internal void Clear(int color) => Array.Fill(pixels, (byte)(color & 63));
        internal void Pixel(int x, int y, int color)
        {
            if ((uint)x < W && (uint)y < H) pixels[y * W + x] = (byte)(color & 63);
        }

        internal void Rect(int x, int y, int w, int h, int color)
        {
            int left = Math.Max(x, 0), right = Math.Min(x + w, W), bottom = Math.Min(H, y + h);
            if (left >= right) return;
            for (int row = Math.Max(y, 0); row < bottom; row++)
                Array.Fill(pixels, (byte)(color & 63), row * W + left, right - left);
        }

        // Compress an already painted tile about its centre, sampling only palette indices.
        internal void SqueezeX(int x, int y, int width, int height, int to, int background)
        {
            if (to >= width || x < 0 || y < 0 || x + width > W || y + height > H) return;
            Span<byte> source = stackalloc byte[width];
            for (int row = y; row < y + height; row++)
            {
                var line = pixels.AsSpan(row * W + x, width);
                line.CopyTo(source);
                line.Fill((byte)background);
                for (int i = 0; i < to; i++)
                    line[(width - to) / 2 + i] = source[(2 * i + 1) * width / (2 * to)];
            }
        }

        internal void Line(int x, int y, int endX, int endY, int color)
        {
            int dx = Math.Abs(endX-x), sx = x < endX ? 1 : -1;
            int dy = -Math.Abs(endY-y), sy = y < endY ? 1 : -1, error = dx + dy;
            for (;;)
            {
                Pixel(x, y, color);
                if (x == endX && y == endY) break;
                int twice = 2 * error;
                if (twice >= dy) { error += dy; x += sx; }
                if (twice <= dx) { error += dx; y += sy; }
            }
        }

        internal void Window(int x, int y, int w, int h, int ink = 0x30, int fill = 0x0f)
        {
            Rect(x,y,w,h,0x0f);
            Rect(x+2,y+1,w-4,h-2,ink);
            Rect(x+1,y+2,w-2,h-4,ink);
            Rect(x+3,y+3,w-6,h-6,fill);
            for (int side = 0; side < 2; side++)
            {
                int corner = side == 0 ? x+2 : x+w-4;
                Rect(corner, y+2, 2,2,0x0f);
                Rect(corner, y+h-4, 2,2,0x0f);
            }
        }

        internal int Width(string text)
        {
            int n=0;
            if (text != null) foreach (char ch in text) n += ch < 128 ? 6 : 12;
            return n;
        }

        internal void Text(int x,int y,string text,int color, int scale = 1)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (char ch in text)
            {
                int offset = ch * 24;
                int w = ch < 128 ? 6 : 12;
                for (int row=0; row<12; row++)
                {
                    int i=offset+2*row, mask=font[i] | font[i+1]<<8;
                    for(int p=0; p<w; p++)
                        if ((mask & (0x8000 >> p)) != 0)
                        {
                            if (scale == 1) Pixel(x+p,y+row,color);
                            else Rect(x+p*scale,y+row*scale,scale,scale,color);
                        }
                }
                x += w*scale;
                if (x >= W) break;
            }
        }

        internal void Centre(int y, string text, int color, int scale=1) =>
            Text((W - Width(text)*scale)/2, y, text, color, scale);
    }
}
