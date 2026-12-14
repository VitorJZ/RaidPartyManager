using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Resource names like "14" identify both a recruiter and a patient. Always
    // qualify a track by its stage role, never by the texture name alone.
    internal enum SceneRole : byte { Town, Teller, Counter, Seated, Recruit, Patient, Audience, Flower, Event }

    internal sealed class SceneMotion
    {
        private const int Roles = 9;
        private static Dictionary<string, SceneMotion>[] sets;
        internal readonly SceneRole Role;
        internal readonly string Name;
        internal readonly int Columns, Rows, SheetX, SheetY, TileW, TileH, Count, Blink;
        internal readonly float Duration;
        internal int Length => (Columns + 1) * (Rows + 1);
        internal int Cells => SheetX * SheetY;
        private readonly byte[] data;
        private readonly int start;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => sets = null;

        private SceneMotion(BinaryReader r, byte[] bytes)
        {
            Role = (SceneRole)r.ReadByte();
            int nameSize = r.ReadByte();
            Columns = r.ReadByte();
            Rows = r.ReadByte();
            SheetX = r.ReadByte();
            SheetY = r.ReadByte();
            Count = r.ReadByte();
            Blink = r.ReadByte();
            TileW = r.ReadUInt16();
            TileH = r.ReadUInt16();
            Duration = r.ReadSingle();
            if ((int)Role >= Roles || Columns < 2 || Rows < 2 || Columns > 64 || Rows > 64 ||
                (Count != 16 && Count != 64) || (Cells != 1 && Cells != Count) ||
                (Blink != 255 && Blink >= 16) || !(Duration > 0 && Duration < 30) ||
                nameSize == 0 || TileW == 0 || TileH == 0)
                throw new InvalidDataException("Invalid scene actor header.");
            Name = Encoding.ASCII.GetString(r.ReadBytes(nameSize));
            start = checked((int)r.BaseStream.Position);
            data = bytes;
            r.BaseStream.Position = start + Count * Length * 4;
            if (r.BaseStream.Position > data.Length - 32) throw new EndOfStreamException();
        }

        private static Dictionary<string, SceneMotion>[] Empty()
        {
            var result = new Dictionary<string, SceneMotion>[Roles];
            for (int i = 0; i < result.Length; ++i)
                result[i] = new Dictionary<string, SceneMotion>(StringComparer.Ordinal);
            return result;
        }

        private static void Load()
        {
            var asset = Resources.Load<TextAsset>("Rig2D/SceneMotions");
            sets = Empty();
            if (asset == null) return;
            try
            {
                var bytes = asset.bytes;
                if (bytes.Length < 40) throw new InvalidDataException("Empty scene tracks.");
                using var sha = SHA256.Create();
                var hash = sha.ComputeHash(bytes, 0, bytes.Length - 32);
                for (int i = 0; i < 32; i++)
                    if (hash[i] != bytes[bytes.Length - 32 + i])
                        throw new InvalidDataException("Scene track checksum failed.");
                using var input = new BinaryReader(new MemoryStream(bytes, false));
                if (input.ReadUInt32() != 0x32524353 || input.ReadUInt16() != 2)
                    throw new InvalidDataException("Unsupported scene track format.");
                int count = input.ReadUInt16();
                for (int i = 0; i < count; i++)
                {
                    var record = new SceneMotion(input, bytes);
                    sets[(int)record.Role].Add(record.Name, record);
                }
                if (input.BaseStream.Position != bytes.Length - 32)
                    throw new InvalidDataException("Trailing scene track data.");
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException ||
                                      e is OverflowException || e is CryptographicException)
            {
                sets = Empty();
                Debug.LogWarning("Scene animation unavailable. " + e.Message);
            }
        }

        internal static SceneMotion Find(SceneRole role, string name)
        {
            if (string.IsNullOrEmpty(name) || (int)role >= Roles) return null;
            if (sets == null) Load();
            return sets[(int)role].TryGetValue(name, out var track) ? track : null;
        }

        internal bool Matches(Texture tex) => tex != null && tex.width == TileW * SheetX && tex.height == TileH * SheetY;

        internal Vector2 Offset(int pose, int vertex)
        {
            int i = start + ((pose * Length + vertex) << 2);
            return new Vector2(unchecked((short)(data[i] | data[i + 1] << 8)) * (1f / 32768),
                unchecked((short)(data[i + 2] | data[i + 3] << 8)) * (1f / 32768));
        }

        // The painted source and the geometry are registered in the same space.
        // Sample the source key's actual UVs so its displacement is applied only
        // once. Between two drawings only the joints move, never a double image.
        internal readonly struct Pose
        {
            internal readonly int From, To, Source;
            internal readonly float Weight;
            internal Pose(int from, int to, int source, float weight)
            {
                From = from;
                To = to;
                Source = source;
                Weight = weight;
            }
        }

        internal Pose Sample(int frame, double seconds)
        {
            frame = Mathf.Clamp(frame, 0, Cells - 1);
            int n = 16;
            double period = Duration;
            if (Role == SceneRole.Flower)
            {
                // A pluck has a beginning and end. Never wrap the last drawing
                // back to the standing pose or interpolate across the grip change.
                float t = Mathf.Clamp01((float)(seconds / period)) * 16f;
                int next = Math.Min(15, frame + 1);
                return new Pose(frame, next, frame, Mathf.Clamp01(t - frame));
            }
            if (Role == SceneRole.Audience)
            {
                // The four aisle contacts use different hand-painted silhouettes.
                if (frame >= 12) return new Pose(frame, frame, frame, 0);
                n = 4;
                period = frame >= 8 ? .89 : frame >= 4 ? 1.53 : 2.81;
            }
            int first = frame / n * n;
            double p = seconds / period;
            float phase = (float)((p - Math.Floor(p)) * n);
            int index = Math.Min(n - 1, (int)phase);
            // Event props carry the authored action in their cel. Only their
            // secondary movement (ears, wings, a head turn) is applied here.
            return new Pose(first + index, first + (index + 1) % n,
                Role == SceneRole.Event ? 0 : frame, phase - index);
        }
    }

    // One working surface per visible actor. Motion samples and texture data are
    // immutable and shared across all copies of the same person.
    internal sealed class SceneSurface
    {
        internal SceneMotion Track { get; private set; }
        internal readonly Vector3[] Points;
        internal readonly Vector2[] UV;
        internal readonly ushort[] Indices;
        private readonly Vector2[] rest;
        private int lastSource = -1;
        private float lastCrop;

        internal bool Rebind(SceneMotion track)
        {
            if (Track.Columns != track.Columns || Track.Rows != track.Rows) return false;
            lastSource = -1;
            Track = track;
            return true;
        }

        internal SceneSurface(SceneMotion track)
        {
            Track = track;
            Points = new Vector3[track.Length];
            UV = new Vector2[track.Length];
            rest = new Vector2[track.Length];
            Indices = new ushort[track.Columns * track.Rows * 6];
            int p = 0, stride = track.Columns + 1;
            for (int y = 0; y <= track.Rows; ++y)
                for (int x = 0; x <= track.Columns; ++x)
                {
                    int i = y * stride + x;
                    rest[i] = new Vector2((float)x / track.Columns, (float)y / track.Rows);
                    if (x == track.Columns || y == track.Rows) continue;
                    Indices[p++] = (ushort)i;
                    Indices[p++] = (ushort)(i + 1);
                    Indices[p++] = (ushort)(i + stride);
                    Indices[p++] = (ushort)(i + stride);
                    Indices[p++] = (ushort)(i + 1);
                    Indices[p++] = (ushort)(i + stride + 1);
                }
        }

        private Vector2 Offset(int frame, int i, float crop)
        {
            if (crop >= .99999f) return Track.Offset(frame, i);
            // The shop shows only the top 330 rows of the merchant's 512-row cel.
            int stride = Track.Columns + 1;
            float y = i / stride * crop;
            int row = Mathf.Min((int)y, Track.Rows - 1);
            int j = row * stride + i % stride;
            Vector2 delta = Vector2.LerpUnclamped(Track.Offset(frame, j), Track.Offset(frame, j + stride), y - row);
            delta.y /= crop;
            return delta;
        }

        internal bool Sample(int frame, double seconds, float top, float crop = 1f)
        {
            var pose = Track.Sample(frame, seconds);
            bool changed = lastSource != pose.Source || lastCrop != crop;
            for (int i = 0; i < Points.Length; ++i)
            {
                Vector2 a = Offset(pose.From, i, crop), b = Offset(pose.To, i, crop);
                var p = rest[i] + Vector2.LerpUnclamped(a, b, pose.Weight);
                Points[i] = new Vector3(p.x - .5f, top - p.y, 0);
                if (!changed) continue;
                var tex = rest[i] + Offset(pose.Source, i, crop);
                UV[i] = new Vector2(tex.x, 1f - tex.y);
            }
            lastCrop = crop;
            lastSource = pose.Source;
            return changed;
        }
    }

    internal sealed class SceneMesh : IDisposable
    {
        internal readonly Mesh Mesh;
        private SceneSurface surface;
        internal SceneMotion Track => surface?.Track;

        internal SceneMesh()
        {
            Mesh = new Mesh { name = "Scene Rig2D performer" };
            Mesh.MarkDynamic();
        }

        internal void Draw(SceneMotion track, int cel, double seconds, float top, float crop = 1f)
        {
            bool resize = false;
            if (Track != track)
            {
                if (surface == null || !surface.Rebind(track))
                {
                    surface = new SceneSurface(track);
                    Mesh.Clear();
                    resize = true;
                }
            }
            bool uvChanged = surface.Sample(cel, seconds, top, crop);
            Mesh.vertices = surface.Points;
            if (uvChanged) Mesh.uv = surface.UV;
            if (resize)
            {
                Mesh.SetIndices(surface.Indices, MeshTopology.Triangles, 0, false);
                Mesh.bounds = new Bounds(new Vector3(0, top - .5f, 0), new Vector3(1, 1, .001f));
            }
        }

        public void Dispose()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(Mesh);
            else UnityEngine.Object.DestroyImmediate(Mesh);
        }
    }
}
