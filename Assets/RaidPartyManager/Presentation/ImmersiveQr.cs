using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Use the smallest supported QR symbol for the invitation, with error correction level L.
    internal static class ImmersiveQr
    {
        internal static Texture2D Draw(string url)
        {
            byte[] payload = Encoding.ASCII.GetBytes(url);
            var (size, dataBytes, parityPerBlock, blocks) = payload.Length switch
            {
                <= 78 => (33, 80, 20, 1),
                <= 106 => (37, 108, 26, 1),
                <= 134 => (41, 136, 18, 2),
                _ => throw new ArgumentException("配对地址太长")
            };
            var bits = new List<bool>();
            void Append(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--)
                    bits.Add(((value >> i) & 1) != 0);
            }
            Append(4, 4);
            Append(payload.Length, 8);
            foreach (byte b in payload)
                Append(b, 8);
            Append(0, 4);
            var data = new byte[dataBytes];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i])
                    data[i / 8] |= (byte)(128 >> (i % 8));
            int used = bits.Count / 8;
            for (int i = used; i < dataBytes; i++)
                data[i] = (byte)((i - used) % 2 == 0 ? 236 : 17);

            var generator = new byte[parityPerBlock];
            generator[parityPerBlock - 1] = 1;
            byte root = 1;
            for (int i = 0; i < parityPerBlock; i++)
            {
                for (int j = 0; j < parityPerBlock; j++)
                    generator[j] = (byte)(Multiply(generator[j], root) ^ (j + 1 < parityPerBlock ? generator[j + 1] : 0));
                root = Multiply(root, 2);
            }

            // Version 6-L splits the data into two equal blocks and alternates their codewords.
            var words = new byte[dataBytes + parityPerBlock * blocks];
            int blockLength = dataBytes / blocks;
            for (int block = 0; block < blocks; block++)
            {
                var parity = new byte[parityPerBlock];
                for (int i = 0; i < blockLength; i++)
                {
                    byte value = data[block * blockLength + i];
                    words[i * blocks + block] = value;
                    byte lead = (byte)(value ^ parity[0]);
                    for (int j = 0; j < parityPerBlock; j++)
                        parity[j] = (byte)((j + 1 < parityPerBlock ? parity[j + 1] : 0) ^ Multiply(lead, generator[j]));
                }
                for (int j = 0; j < parityPerBlock; j++)
                    words[dataBytes + j * blocks + block] = parity[j];
            }

            var grid = new bool[size, size];
            var reserved = new bool[size, size];
            void Mark(int x, int y, bool dark)
            {
                if (x < 0 || y < 0 || x >= size || y >= size)
                    return;
                reserved[x, y] = true;
                grid[x, y] = dark;
            }
            for (int i = 0; i < size; i++)
            {
                Mark(6, i, i % 2 == 0);
                Mark(i, 6, i % 2 == 0);
            }
            void Finder(int x, int y)
            {
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        Mark(x + dx, y + dy, d != 2 && d != 4);
                    }
            }
            Finder(3, 3);
            Finder(size - 4, 3);
            Finder(3, size - 4);
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    Mark(size - 7 + x, size - 7 + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
            // BCH-encoded format word for error correction L and mask 0.
            bool Format(int bit) => ((0x77c4 >> bit) & 1) != 0;
            for (int i = 0; i < 6; i++)
                Mark(8, i, Format(i));
            Mark(8, 7, Format(6));
            Mark(8, 8, Format(7));
            Mark(7, 8, Format(8));
            for (int i = 9; i < 15; i++)
                Mark(14 - i, 8, Format(i));
            for (int i = 0; i < 8; i++)
                Mark(size - 1 - i, 8, Format(i));
            for (int i = 8; i < 15; i++)
                Mark(8, size - 15 + i, Format(i));
            Mark(8, size - 8, true);
            int index = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6)
                    right--;
                for (int row = 0; row < size; row++)
                    for (int col = 0; col < 2; col++)
                    {
                        int x = right - col, y = ((right + 1) & 2) == 0 ? size - 1 - row : row;
                        if (reserved[x, y])
                            continue;
                        bool bit = index < words.Length * 8 && (words[index / 8] & (128 >> (index % 8))) != 0;
                        grid[x, y] = bit ^ ((x + y) % 2 == 0);
                        index++;
                    }
            }
            int edge = size + 8;
            var pixels = new Color32[edge * edge];
            for (int y = 0; y < edge; y++)
                for (int x = 0; x < edge; x++)
                {
                    bool black = x >= 4 && y >= 4 && x < size + 4 && y < size + 4 && grid[x - 4, y - 4];
                    pixels[(edge - 1 - y) * edge + x] = black ? Color.black : Color.white;
                }
            var texture = new Texture2D(edge, edge, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        static byte Multiply(byte x, byte y)
        {
            int product = 0;
            for (int i = 7; i >= 0; i--)
                product = (product << 1) ^ ((product >> 7) * 0x11d) ^ (((y >> i) & 1) * x);
            return (byte)product;
        }
    }
}
