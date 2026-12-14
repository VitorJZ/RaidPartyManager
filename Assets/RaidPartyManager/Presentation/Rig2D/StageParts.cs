using System;
using System.Collections.Generic;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // One texture per costume or spectator. The visible actors own the strong
    // references, so changing scenes does not retain the entire cast in memory.
    internal sealed class StageParts
    {
        [Serializable] private sealed class Index
        {
            public int version = 0;
            public Entry[] entries = null;
        }

        [Serializable] private sealed class Entry
        {
            public int role = -1;
            public string name = null, group = null;
        }

        [Serializable] internal sealed class SpriteRect
        {
            public string name = null;
            public int x = 0, y = 0, w = 0, h = 0;
        }

        [Serializable] internal sealed class Part
        {
            public int slot = -1, image = -1, bend = 0;
            public float x = 0, y = 0, ax = 0, ay = 0, w = 0, h = 0, rot = 0;
        }

        [Serializable] internal sealed class Frame
        {
            public Part[] parts = null;
        }

        [Serializable] internal sealed class Clip
        {
            public string name = null;
            public int role = -1, tileW = 0, tileH = 0, columns = 0, rows = 0;
            public float seconds = 0;
            public string[] slots = null;
            public Frame[] frames = null;

            internal bool Matches(SceneMotion track)
            {
                return name == track.Name && role == (int)track.Role &&
                    tileW == track.TileW && tileH == track.TileH && columns == track.SheetX && rows == track.SheetY &&
                    frames.Length == track.Count && Mathf.Abs(seconds - track.Duration) < .0001f;
            }
        }

        [Serializable] internal sealed class Board
        {
            public string group = null;
            public int width = 0, height = 0;
            public SpriteRect[] sprites = null;
            public Clip[] clips = null;
            [NonSerialized] internal Texture2D Texture;

            internal bool Valid()
            {
                if (Texture == null || width != Texture.width || height != Texture.height ||
                    sprites == null || clips == null) return false;
                foreach (var s in sprites)
                    if (s == null || s.w < 1 || s.h < 1 || s.x < 1 || s.y < 1 ||
                        s.w > width - s.x || s.h > height - s.y) return false;
                foreach (var clip in clips)
                {
                    if (clip?.frames == null || clip.slots == null || clip.frames.Length < 1 || clip.slots.Length > 32)
                        return false;
                    foreach (var f in clip.frames)
                    {
                        if (f?.parts == null || f.parts.Length < 1 || f.parts.Length > 32) return false;
                        uint slots = 0;
                        foreach (var p in f.parts)
                        {
                            if (p == null || (uint)p.slot >= (uint)clip.slots.Length || (uint)p.image >= (uint)sprites.Length ||
                                (slots & 1u << p.slot) != 0 || !(Mathf.Abs(p.w) > 0 && Mathf.Abs(p.w) < 3) ||
                                !(p.h > 0 && p.h < 3) || !float.IsFinite(p.x + p.y + p.ax + p.ay + p.rot)) return false;
                            slots |= 1u << p.slot;
                        }
                    }
                }
                return true;
            }
        }

        private const string Path = "Rig2D/StageParts/";
        private static Dictionary<(int, string), string> catalog;
        private static readonly Dictionary<string, WeakReference<Board>> loaded = new(StringComparer.Ordinal);
        internal readonly Board Art;
        internal readonly Clip Animation;

        private StageParts(Board board, Clip animation)
        {
            Art = board;
            Animation = animation;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            catalog = null;
            loaded.Clear();
        }

        internal static StageParts Find(SceneMotion track)
        {
            if (track == null || track.Role is SceneRole.Patient or SceneRole.Seated or SceneRole.Recruit or SceneRole.Flower)
                return null;
            try
            {
                if (catalog == null)
                {
                    var text = Resources.Load<TextAsset>(Path + "index");
                    var list = text == null ? null : JsonUtility.FromJson<Index>(text.text);
                    catalog = new Dictionary<(int, string), string>();
                    if (list != null && list.version == 1 && list.entries != null)
                        foreach (var e in list.entries)
                            catalog.Add((e.role, e.name), e.group);
                }
                if (!catalog.TryGetValue(((int)track.Role, track.Name), out string group)) return null;
                if (!loaded.TryGetValue(group, out var weak) || !weak.TryGetTarget(out var board) || board.Texture == null)
                {
                    var text = Resources.Load<TextAsset>(Path + group + "/play");
                    if (text == null) return null;
                    board = JsonUtility.FromJson<Board>(text.text);
                    if (board == null || board.group != group) return null;
                    board.Texture = Resources.Load<Texture2D>(Path + group + "/atlas");
                    if (!board.Valid()) return null;
                    loaded[group] = new WeakReference<Board>(board);
                }
                foreach (var clip in board.clips)
                    if (clip.Matches(track)) return new StageParts(board, clip);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is UnityException || ex is OverflowException)
            {
                Debug.LogWarning("Invalid actor parts for " + track.Name + ". " + ex.Message);
            }
            return null;
        }
    }
}
