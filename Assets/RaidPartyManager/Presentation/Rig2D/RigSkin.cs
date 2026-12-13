using System;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // Resolve a change of depth using the painted upper arms. The joint names
    // refer to positions in the drawing, not to anatomical left and right.
    internal static class RigDepth
    {
        internal static bool Falling(RigSample pose) =>
            pose.Action == RigAction.Death && pose.Phase >= .22f;

        internal static ushort[] Fallen(RigLayout layout, RigGrid grid)
        {
            var sk = layout.skeleton;
            if (layout.schema != 2 || sk == null || sk.pairedIndex >= 0) return grid.Indices;
            var art = layout.layers;
            int armA = -1, armB = -1, chest = -1;
            foreach (var part in art)
            {
                if (part.file == "upper_l") armA = part.order;
                if (part.file == "upper_r") armB = part.order;
                if (part.file == "torso") chest = part.order;
            }
            int rear = Math.Min(armA, armB);
            if (rear < 0 || rear >= chest || Math.Max(armA, armB) <= chest) return grid.Indices;
            int shoulder = art[rear].jointIndex;
            bool FarSide(int joint)
            {
                for (int j = joint; j >= 0; j = sk.joints[j].parentIndex)
                    if (j == shoulder) return true;
                return false;
            }

            // Keep palm, prop, cord, fingers and trailing sleeves in their own
            // internal order. They must travel together with the same forearm.
            // The cloak and hair remain behind the arm. The legs fall in front.
            int cut = chest;
            bool moved = false;
            foreach (var layer in art)
            {
                if (layer.file == "thigh_l" || layer.file == "thigh_r")
                    cut = Math.Min(cut, layer.order);
                if (layer.order > chest && FarSide(layer.jointIndex)) moved = true;
            }
            if (!moved) return grid.Indices;
            var sorted = new ushort[grid.Indices.Length];
            int write = 0;
            for (int pass = 0; pass < 3; ++pass)
            {
                int read = 0;
                foreach (var layer in art)
                {
                    int count = layer.rows * layer.cols * 6;
                    int band = FarSide(layer.jointIndex) ? 1 : layer.order < cut ? 0 : 2;
                    if (band == pass)
                    {
                        Array.Copy(grid.Indices, read, sorted, write, count);
                        write += count;
                    }
                    read += count;
                }
            }
            return sorted;
        }
    }

    internal sealed partial class RegisteredPose
    {
        // A complex silhouette can cross both sides of a bent joint. Limit local
        // compression in rest-grid order. The result only depends on this pose.
        private sealed class JointSurface
        {
            internal readonly RigLayer Tile;
            internal readonly int Layer;
            internal readonly float UnitX, UnitY, SafeArea;
            internal readonly int Columns;
            internal readonly V[] Points;
            private readonly V[] source, relaxed;
            private readonly float[] freedom;
            internal bool Ready;

            internal JointSurface(RigLayer layer, int index, float soleEdge)
            {
                Tile = layer;
                Layer = index;
                Columns = layer.cols + 1;
                UnitX = layer.cols / (float)layer.w;
                UnitY = layer.rows / (float)layer.h;
                SafeArea = .14f / (UnitX * UnitY);
                int count = Columns * (layer.rows + 1);
                Points = new V[count];
                source = new V[count];
                relaxed = new V[count];
                freedom = new float[count];
                for (int y = 0, i = 0; y <= layer.rows; ++y)
                for (int x = 0; x <= layer.cols; ++x, ++i)
                {
                    var p = new V(layer.x + (float)x / layer.cols * layer.w,
                        layer.y + (float)y / layer.rows * layer.h);
                    source[i] = p;
                    freedom[i] = p.Y >= soleEdge ? 0 : 1;
                    if (layer.wristTab > 0 && p.X >= layer.px) freedom[i] = 0;
                    if (layer.role == RigRole.Chain && V.DistanceSquared(p, new V(layer.tipX,layer.tipY)) < 400)
                        freedom[i] = 0;
                }
            }

            // Gradient of signed double-area at the three vertices. A projection
            // leaves surface coordinates, bones, contact positions and UVs alone.
            private bool Limit(int i, int j, int k)
            {
                V a = Points[i], b = Points[j], c = Points[k];
                V e = b - a, f = c - a;
                float area = e.X * f.Y - f.X * e.Y;
                if (area >= SafeArea * .998f) return false;
                V da = new V(b.Y - c.Y, c.X - b.X);
                V db = new V(f.Y, -f.X);
                V dc = new V(-e.Y, e.X);
                float u = freedom[i], v = freedom[j], w = freedom[k];
                float denominator = u * da.LengthSquared() + v * db.LengthSquared() + w * dc.LengthSquared();
                if (denominator < .0001f) return false;
                float gain = (SafeArea - area) / denominator;
                Points[i] = a + da * (gain * u);
                Points[j] = b + db * (gain * v);
                Points[k] = c + dc * (gain * w);
                return area < .85f * SafeArea;
            }

            private static float Cross(V a, V b) => a.X * b.Y - a.Y * b.X;

            private float MaxBlend(int i, int j, int k, float bound)
            {
                V u = relaxed[j] - relaxed[i], v = relaxed[k] - relaxed[i];
                V a = Points[j] - Points[i] - u, b = Points[k] - Points[i] - v;
                // The signed area of a triangle interpolated between two poses is
                // quadratic. Stop at the first inadmissible compression.
                float x = Cross(a, b);
                float y = Cross(u, b) + Cross(a, v);
                float z = Cross(u, v) - .48f * SafeArea;
                if (z <= 0) return 0;
                // Use a continuous bound even when two quadratic roots merge.
                // A binary switched fallback caused a one-frame fold/snap on wide limbs.
                if (x >= 0 && y >= 0) return bound;
                if (x <= 0 && (x * bound + y) * bound + z >= 0) return bound;
                float root = (float)Math.Sqrt(Math.Max(.01f * z*z, y*y - 4*x*z));
                return Math.Min(bound, 2*z / Math.Max(1e-8f, root - y));
            }

            private void Guard(RegisteredPose owner)
            {
                int joint = Tile.jointIndex;
                int leg = owner.legNumber[joint];
                if (leg < 0)
                {
                    // An orientation-preserving reference for a folded lower limb.
                    // Follow each row's centre line, leave the entire sole locked,
                    // and keep the rows ordered in the local frame of the foot.
                    Frame foot = owner.steps[-leg-1].Sole;
                    V right = owner.collapse.X * foot.X.X + owner.collapse.Y * foot.X.Y;
                    V down = new V(-right.Y, right.X);
                    V prior = default;
                    float gap = .22f / UnitY;
                    for (int y = Tile.rows; y >= 0; --y)
                    {
                        int first = y * Columns;
                        V centre = default;
                        for (int j=0; j<Columns; ++j) centre += Points[first+j];
                        centre /= Columns;
                        if (y < Tile.rows) centre -= Math.Max(0, gap - V.Dot(prior - centre, down)) * down;
                        prior = centre;
                        for (int j=0; j<Columns; ++j)
                            relaxed[first+j] = freedom[first+j] == 0 ? Points[first+j] :
                                centre + right * ((j - .5f * Tile.cols) / UnitX);
                    }
                }
                else
                {
                    Frame frame = owner.frames[joint];
                    for (int i=0; i<relaxed.Length; ++i)
                        relaxed[i] = owner.collapse.Apply(frame.Apply(source[i]));
                }
                float t = 1;
                for (int y=0; y<Tile.rows; ++y)
                    for (int i=y*Columns; i<(y+1)*Columns-1; ++i)
                    {
                        t = MaxBlend(i, i+1, i+Columns, t);
                        t = MaxBlend(i+1, i+Columns+1, i+Columns, t);
                    }
                if (t >= 1) return;
                for (int i=0; i<Points.Length; ++i)
                    if (freedom[i] != 0) Points[i] = V.Lerp(relaxed[i], Points[i], t);
            }

            internal void Sample(RegisteredPose pose)
            {
                for (int i = 0; i < Points.Length; ++i)
                    Points[i] = pose.PaintVertex(Layer, source[i]);
                Ready = true;
                if (Points[0] == Points[Points.Length-1]) return; // purposely hidden
                for (int turn = 0; turn < 5; ++turn)
                {
                    bool another = false;
                    for (int row = 1; row <= Tile.rows; ++row)
                    {
                        int start = (row-1) * Columns;
                        for (int at = start; at < start + Tile.cols; ++at)
                        {
                            int across = at + Columns;
                            another |= Limit(at, at+1, across);
                            another |= Limit(at+1, across+1, across);
                        }
                    }
                    if (!another) break;
                }
                if (Tile.role != RigRole.Chain) Guard(pose);
            }
        }

        private JointSurface[] surfaces;
        private float[] hemPress;
        private int[] looseLayers;
        private bool conditionSurface;
        private void FitHem()
        {
            if (looseLayers == null) return;
            foreach (int index in looseLayers)
            {
                hemPress[index] = 0;
                if (folded >= .18f) continue;
                var path = layout.layers[index].contactHull;
                float depth = 0;
                for (int p=0; p<path.Length; p+=2)
                {
                    var edge = PaintVertex(index, new V(path[p], path[p+1]));
                    depth = Math.Max(depth, edge.Y - layout.ground);
                }
                hemPress[index] = depth * (1 - Ease(0, .18f, folded));
            }
        }

        private V Drape(int layer, V point)
        {
            if (hemPress == null || hemPress[layer] <= 0) return point;
            float limit = height * .22f;
            float h = point.Y - (layout.ground - limit);
            if (h <= 0) return point;
            float u = h / (limit + hemPress[layer]);
            float shift = hemPress[layer] * (u < 1 ? u * u * (2-u) : u);
            // A smooth tangential slide avoids flattening the whole hem into one row.
            point.Y -= shift;
            point.X -= .36f * d * shift;
            return point;
        }

        // These artwork sets contain part of the same wrist on both cels. Use
        // one painted-space transition across the overlap, independent of facing.
        private sealed class WristOverlap
        {
            internal int Hand, Fore;
            internal V Pivot, Along;
            internal float Radius, PalmTail, CuffTip, Local;
        }

        private WristOverlap[] wrists;

        private void BindWrists()
        {
            // Select the painted overlaps, never the props on the same joints.
            // Wide hanging sleeves only need their palm extension tucked in.
            void Attach(string name, bool palmOnly = false, float palmTail = 1, float cuffTip = 1)
            {
                int h = IndexOfJoint(name);
                if (h < 0) return;
                int f = skeleton.joints[h].parentIndex;
                if (f < 0) return;
                V delta = Pivot(h) - Pivot(f);
                if (delta.LengthSquared() < 1) return;
                var join = new WristOverlap
                {
                    Hand = h, Fore = f, Pivot = Pivot(h), Along = Unit(delta),
                    Radius = Math.Min(.052f * height, .56f * delta.Length()),
                    PalmTail = palmTail, CuffTip = cuffTip
                };
                // The draped sleeve extends far below the wrist. Both drawings
                // include the short visible arm, with the elbow under the drape.
                if (layout.id == "AbyssKeeper")
                {
                    join.Along = Unit(new V(-.49f, .87f));
                    join.Radius = .035f * height;
                    join.Local = .067f * height;
                }
                wrists ??= new WristOverlap[layout.layers.Length];
                for (int i = 0; i < layout.layers.Length; i++)
                {
                    var layer = layout.layers[i];
                    if ((layer.jointIndex == h && layer.role == RigRole.Hand) ||
                        (!palmOnly && layer.jointIndex == f && layer.role == RigRole.Forearm) ||
                        (join.Local > 0 && layer.hingeIndex == f))
                        wrists[i] = join;
                }
            }
            switch (layout.id)
            {
                case "ArcaneApprentice": case "EnemyForkFisher":
                case "EnemyWreckScavenger": case "EnemyTideFollower": case "Apocalypse":
                    Attach("hand_l"); break;
                case "DivinePriest": case "RotBloomWitch":
                    Attach("hand_r", true); break;
                case "AbyssKeeper":
                    Attach("hand_l"); break;
                case "EnemyFuneralDrummer": case "EnemyVigilCrossbow":
                    Attach("hand_r"); break;
                case "GildedMerchant":
                    Attach("hand_l", false, .86f, .41f); break;
                case "GraveGardener":
                    Attach("hand_l", false, .54f, .28f);
                    Attach("hand_r", false, .6f, .55f); break;
                case "ForestStalker":
                    Attach("hand_l", false, .5f); Attach("hand_r", false, .51f); break;
                case "EnemyFogSignalGunner":
                    Attach("hand_l", false, .28f, .50f);
                    Attach("hand_r", false, .26f, .50f); break;
                case "EnemyTwinHunter": case "EnemyGraveDigger":
                    Attach("hand_l"); Attach("hand_r"); break;
            }
        }

        private V FitWrist(RigLayer layer, V p, V q)
        {
            var join = wrists?[layer.order];
            if (join == null) return q;
            V arm = p - join.Pivot;
            float along = V.Dot(arm, join.Along);
            float side = Math.Abs(arm.X * join.Along.Y - arm.Y * join.Along.X);
            float radius = Math.Max(join.Radius, side * 1.27f);
            if (join.Local > 0)
            {
                float local = 1 - Ease(.41f * join.Local, join.Local, arm.Length());
                V attached = V.Lerp(frames[join.Fore].Apply(p), frames[join.Hand].Apply(p),
                    Ease(-radius, .14f * radius, along));
                return V.Lerp(q, attached, local);
            }
            bool palm = layer.jointIndex == join.Hand;
            // Some source cuffs retain a second painted fist. Recess only the
            // redundant half into the seam; fingers and the held art stay rigid.
            float extent = palm ? -along : along;
            float length = palm ? join.PalmTail : join.CuffTip;
            if (length < 1 && extent > 0)
            {
                V axial = join.Along * along;
                float taper = 1 - .64f * (1 - length) * Ease(0, .8f * radius, extent);
                p = join.Pivot + axial * length + (arm - axial) * taper;
                q = frames[layer.jointIndex].Apply(p);
                along *= length;
            }
            float u = Ease(-radius, radius * .28f, along);
            if (palm)
                return u >= 1 ? q : V.Lerp(frames[join.Fore].Apply(p), q, u);
            return u <= 0 ? q : V.Lerp(q, frames[join.Hand].Apply(p), u);
        }

        private void BindSkin()
        {
            if (!Directed) return;
            BindWrists();
            surfaces = new JointSurface[layout.layers.Length];
            var loose = new System.Collections.Generic.List<int>();
            for (int i = 0; i < surfaces.Length; i++)
            {
                var b = layout.layers[i];
                int limb = legNumber[b.jointIndex];
                bool coat = b.jointIndex == spine && form != Form.Rigid && b.role == RigRole.Body &&
                    b.h > .47f * height;
                bool hanging = b.role == RigRole.Arm && b.hingeIndex < 0 &&
                    b.jointIndex != skeleton.propIndex && skeleton.joints[b.jointIndex].parentIndex == spine;
                if (limb == 0 && (b.flow != 0 || coat || hanging) && b.contactHull != null &&
                    b.y + b.h >= layout.ground - .20f*height && !skeleton.joints[b.jointIndex].planted)
                    loose.Add(i);
                bool overlap = (seaSleeve || tunicSleeve) && b.jointIndex == spine;
                if (limb == 0 && b.hingeIndex < 0 && b.role != RigRole.Chain && b.wristTab <= 0 &&
                    wrists?[i] == null && !overlap) continue;
                float bottom = float.MaxValue;
                if (limb < 0)
                {
                    ContactSpec f = skeleton.feet[-limb-1];
                    bottom = f.ay + .43f * Math.Min(.033f * height, (f.ay - f.ky) * .26f);
                }
                surfaces[i] = new JointSurface(b, i, bottom);
            }
            if (loose.Count != 0)
            {
                looseLayers = loose.ToArray();
                hemPress = new float[surfaces.Length];
            }
        }

        private void NextSkin(RigAction action)
        {
            conditionSurface = surfaces != null && action != RigAction.Idle;
            if (!conditionSurface) return;
            for (int i = 0; i < surfaces.Length; ++i)
                if (surfaces[i] != null) surfaces[i].Ready = false;
        }

        internal V Skin(int i, V p)
        {
            if (!conditionSurface || surfaces[i] == null) return PaintVertex(i, p);
            JointSurface surface = surfaces[i];
            float x = (p.X - surface.Tile.x) * surface.UnitX;
            float y = (p.Y - surface.Tile.y) * surface.UnitY;
            int col = (int)(x + .5f), row = (int)(y + .5f);
            // Out-of-grid attachment probes always get the exact analytical solve.
            if (Math.Abs(col - x) > .001f || Math.Abs(row - y) > .001f ||
                (uint)col >= surface.Columns || (uint)row > surface.Tile.rows)
                return PaintVertex(i, p);
            if (!surface.Ready) surface.Sample(this);
            return surface.Points[row * surface.Columns + col];
        }
    }
}
