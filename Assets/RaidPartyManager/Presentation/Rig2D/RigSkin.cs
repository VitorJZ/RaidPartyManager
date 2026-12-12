using System;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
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

        private void BindSkin()
        {
            if (!Directed) return;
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
                if (limb == 0 && b.hingeIndex < 0 && b.role != RigRole.Chain && b.wristTab <= 0) continue;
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
