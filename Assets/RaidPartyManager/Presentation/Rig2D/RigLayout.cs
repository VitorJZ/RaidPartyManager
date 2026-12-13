using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // File coordinates are pixels from the top left. Layer order and the joint tree
    // are independent: a cape can be attached to a shoulder drawn much later.
    [Serializable]
    internal sealed class RigLayout
    {
        public int schema = 0, width = 0, height = 0, facing = 1;
        public int atlasWidth = 0, atlasHeight = 0, cellWidth = 0, cellHeight = 0;
        public string id = "", template = "";
        public float rootX = 0, ground = 0, span = 0, pivotX = 0, pivotY = 0;
        public float unitsPerPixel = 0, footInset = 0, walkPeriod = 1.2f;
        public RigLayer[] layers = null;
        public RegisteredSkeleton skeleton = null;

        // Rig assets are only accepted as a whole. A bad parent, truncated atlas or
        // unsupported schema leaves the existing sprite playback completely intact.
        public bool Bind(string expectedId)
        {
            if ((schema != 1 && schema != 2) || id != expectedId || string.IsNullOrEmpty(id) ||
                width < 1 || height < 1 || Math.Abs(facing) != 1 || atlasWidth < 1 || atlasHeight < 1 ||
                atlasWidth > 4096 || atlasHeight > 4096 || cellWidth < 1 || cellHeight < 1 ||
                !(span > 0 && span <= height * 1.5f && unitsPerPixel > 0 && unitsPerPixel < 10 &&
                  rootX >= 0 && rootX <= width && ground > 0 && ground <= height && footInset >= 0 &&
                  footInset < cellHeight && walkPeriod > .15f && walkPeriod < 8 && pivotX >= 0 &&
                  pivotX <= width && pivotY >= 0 && pivotY <= height) ||
                !RigMotion.Supports(template) || layers == null || layers.Length < 2 || layers.Length > 64)
                return false;

            var names = new Dictionary<string, int>(StringComparer.Ordinal);
            int vertices = 0;
            for (int i = 0; i < layers.Length; ++i)
            {
                var b = layers[i];
                if (b == null || b.order != i || string.IsNullOrEmpty(b.file) || names.ContainsKey(b.file) ||
                    b.w <= 0 || b.h <= 0 || b.w > width * 2 || b.h > height * 2 ||
                    b.cols < 1 || b.rows < 1 || b.cols > 48 || b.rows > 48 ||
                    b.atlasX < 0 || b.atlasY < 0 || b.atlasW < 1 || b.atlasH < 1 ||
                    b.atlasX > atlasWidth - b.atlasW || b.atlasY > atlasHeight - b.atlasH ||
                    !(b.scaleX > 0 && b.scaleX <= 4 && b.scaleY > 0 && b.scaleY <= 4 &&
                      b.strength >= 0 && b.strength <= 4 && Math.Abs(b.px) <= width * 2 &&
                      Math.Abs(b.py) <= height * 2 && Math.Abs(b.delay) < 100 && Math.Abs(b.angle) < 7) ||
                    !Enum.TryParse(b.bone, out b.role) || !Enum.IsDefined(typeof(RigRole), b.role))
                    return false;
                vertices += (b.cols + 1) * (b.rows + 1);
                names.Add(b.file, i);
            }
            if (vertices > 60000) return false;
            foreach (var b in layers)
            {
                b.parentIndex = -1;
                if (!string.IsNullOrEmpty(b.parent) && !names.TryGetValue(b.parent, out b.parentIndex)) return false;
                if ((b.sole != null && (b.sole.Length > 128 || b.sole.Length % 2 != 0)) ||
                    (b.contactHull != null && (b.contactHull.Length > 128 || b.contactHull.Length % 2 != 0))) return false;
                if (b.IsLeg && !(b.ky > b.py && b.ay > b.ky && b.fy > b.ay)) return false;
            }
            var traversal = new List<int>();
            var visited = new byte[layers.Length];
            bool Visit(int i)
            {
                if (visited[i] == 2) return true;
                if (visited[i] == 1) return false;
                visited[i] = 1;
                int parent = layers[i].parentIndex;
                if (parent >= 0 && !Visit(parent)) return false;
                traversal.Add(i);
                visited[i] = 2;
                return true;
            }
            for (int i = 0; i < layers.Length; ++i)
                if (!Visit(i)) return false;
            solveOrder = traversal.ToArray();
            return schema == 1 || RegisteredPose.Bind(this);
        }

        [NonSerialized] internal int[] solveOrder;

        // Fit once per card layout. Using the current pose here would make the actor
        // shrink when a weapon swings out and grow again on the return stroke.
        internal (float scale, float captionOffset) BattleFrame(int slots, float cardWidth, float height, float bottom)
        {
            float radius = 0, above = span, below = 0;
            foreach (var layer in layers)
            {
                if (layer.visibility == 2 || layer.visibility == 4 || layer.drawnOnly || layer.bowPart == 2 ||
                    (layer.faces != 0 && (layer.faces & (int)FacePose.Rest) == 0)) continue;
                radius = Math.Max(radius, Math.Max(rootX - layer.x, layer.x + layer.w - rootX));
                above = Math.Max(above, ground - layer.y);
                below = Math.Max(below, layer.y + layer.h - ground);
            }
            float unit = height * unitsPerPixel / cellHeight;
            float inset = height * footInset / cellHeight;
            float foot = bottom - inset;
            // Allow for the idle sweep above a raised wing and sideways tail motion
            // on large rigs. Each card already has 4 points of margin on both sides.
            float gap = template == "wing" ? 12f : 5f;
            float halfWidth = cardWidth * .5f + (slots > 1 ? -5f : 1f);
            float scale = slots > 1 ? 1.12f : 1.24f;
            if (radius > 0) scale = Math.Min(scale, halfWidth / (radius * unit));
            scale = Math.Min(scale, (foot - gap) / (above * unit));
            if (below > 0) scale = Math.Min(scale, (inset + 3f) / (below * unit));
            scale = Math.Max(0, scale);
            return (scale, Math.Max(0, foot - above * unit * scale - gap));
        }
    }

    internal enum RigRole
    {
        Body, Head, Lids, Hair, Cape, Ribbon, Skirt, Collar, Belt, Trinket,
        NearLeg, FarLeg, Arm, OffArm, Forearm, Hand, Weapon, Shield, Bow, Orb,
        Wing, Tail, Claw, Leg, Jaw, Rotor, Wheel, Chain, Crown, Core, Mount, Fin, Static
    }

    [Serializable]
    internal sealed class RigLayer
    {
        public string file = "", parent = "", bone = "", joint = "";
        public float flow = 0, tipX = 0, tipY = 0, wristTab = 0;
        public int visibility = 0;
        public int faces = 0, bowPart = 0;
        public bool ears = false, drawnOnly = false, palate = false;
        public bool releaseOnContact = false;
        public float turns = 0, planeRatio = 1;
        // Both overlapping sleeve cels can use the same soft elbow band.
        public string hinge = "";
        public float hingeX = 0, hingeY = 0, hingeRadius = 0;
        [NonSerialized] internal int jointIndex, hingeIndex;
        public int order = 0, x = 0, y = 0, w = 0, h = 0;
        public int atlasX = 0, atlasY = 0, atlasW = 0, atlasH = 0;
        public int cols = 0, rows = 0;
        public float px = 0, py = 0, angle = 0, scaleX = 1, scaleY = 1, strength = 1, delay = 0;
        // Painted knee, ankle, sole, optional sole roll correction and stride centre.
        public float kx = 0, ky = 0, ax = 0, ay = 0, fx = 0, fy = 0, roll = 0, stepX = 0;
        public float landX = 0, restTurn = 0, ex = 0, ey = 0, bend = 0;
        public float wind = 0, sweep = 0, thrust = 0, lockGrip = 0, pin = 0;
        public float[] sole = null, contactHull = null;
        [NonSerialized] internal RigRole role;
        [NonSerialized] internal int parentIndex;
        internal bool IsLeg => role == RigRole.NearLeg || role == RigRole.FarLeg;
    }

    internal enum RigAction { Idle, Walk, Attack, Special, Hit, Death }

    // Time samples come from the owner of the action, never a second combat clock.
    internal readonly struct RigSample
    {
        public readonly RigAction Action;
        public readonly float Phase, Contact, Seconds, Stride;
        public RigSample(RigAction action, float phase, float seconds, float contact = .48f, float stride = 0)
        {
            Action = action;
            Phase = Math.Max(0, Math.Min(1, phase));
            Seconds = seconds;
            Contact = Math.Max(.08f, Math.Min(.92f, contact));
            Stride = stride;
        }
    }

    // Immutable rest geometry, shared by UI Toolkit and stage mesh instances.
    internal sealed class RigGrid
    {
        public readonly V[] Rest, UV;
        public readonly int[] Layer;
        public readonly ushort[] Indices;
        public RigGrid(RigLayout rig)
        {
            int vertices = 0, indices = 0;
            foreach (var b in rig.layers)
            {
                vertices += (b.cols + 1) * (b.rows + 1);
                indices += b.cols * b.rows * 6;
            }
            Rest = new V[vertices]; UV = new V[vertices];
            Layer = new int[vertices]; Indices = new ushort[indices];
            int i = 0, k = 0;
            foreach (var b in rig.layers)
            for (int row = 0; row <= b.rows; row++)
            for (int col = 0; col <= b.cols; col++, i++)
            {
                float u = (float)col / b.cols, v = (float)row / b.rows;
                Rest[i] = new V(b.x + u * b.w, b.y + v * b.h);
                UV[i] = new V((b.atlasX + u * b.atlasW) / rig.atlasWidth, 1 - (b.atlasY + v * b.atlasH) / rig.atlasHeight);
                Layer[i] = b.order;
                if (col == b.cols || row == b.rows) continue;
                int j = i + b.cols + 1;
                Indices[k++] = (ushort)i; Indices[k++] = (ushort)(i + 1); Indices[k++] = (ushort)j;
                Indices[k++] = (ushort)(i + 1); Indices[k++] = (ushort)(j + 1); Indices[k++] = (ushort)j;
            }
        }
    }
}
