using System;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RegisteredPose
    {
        // Camera-space arm acting. Radius changes only along the limb axis, keeping
        // the sleeve width and the wrist orientation authored for each character.
        private static Frame SleeveFrame(V shoulder, V elbow, V a, V b)
        {
            V from = Unit(elbow - shoulder), to = Unit(b - a);
            if (from.LengthSquared() < .99f || to.LengthSquared() < .99f)
                return Frame.Around(shoulder, a, 0);
            float ratio = V.Distance(a, b) / V.Distance(shoulder, elbow);
            V width = new V(-to.Y, to.X);
            V x = (from.X * ratio) * to - from.Y * width;
            V y = (from.Y * ratio) * to + from.X * width;
            return new Frame { X = x, Y = y, Offset = a - x * shoulder.X - y * shoulder.Y, Angle = Turn(to) - Turn(from) };
        }

        private static V Direction(float degrees)
        {
            float angle = degrees * (Tau / 360f);
            return new V(C(angle), S(angle));
        }

        // Precomputed tangents avoid a change in velocity at a key and do not
        // allocate during playback. Opposing slopes stop at the supplied extremum.
        private sealed class Track
        {
            private readonly float[] data, slope;
            internal Track(params float[] pairs)
            {
                data = pairs;
                slope = new float[pairs.Length / 2];
                for (int j = 2; j + 2 < pairs.Length; j += 2)
                {
                    float a = (data[j+1] - data[j-1]) / (data[j] - data[j-2]);
                    float b = (data[j+3] - data[j+1]) / (data[j+2] - data[j]);
                    if (a * b > 0) slope[j/2] = 2 * a * b / (a + b);
                }
            }
            internal float At(float time)
            {
                for (int i = 2; i < data.Length; i += 2)
                {
                    if (time > data[i]) continue;
                    float span = data[i] - data[i-2];
                    float t = U((time - data[i-2]) / span);
                    return L(data[i-1], data[i+1], t * t * (3 - 2 * t)) + span * t * (1 - t) *
                        ((1 - t) * slope[i/2-1] - t * slope[i/2]);
                }
                return data[data.Length-1];
            }
        }
        private static readonly Track UpperArc = new Track(
            0,104, .21f,91, .40f,68, .52f,96, .65f,160, .85f,190, 1,188, 1.16f,197, 1.38f,181, 1.62f,134, 1.95f,104);
        private static readonly Track UpperDepth = new Track(
            0,1, .32f,.94f, .46f,.75f, .60f,.53f, .79f,.73f, .94f,.74f, 1.15f,.90f, 1.4f,.88f, 1.75f,1);
        private static readonly Track LowArc = new Track(
            0,108, .18f,72, .33f,30, .47f,-11, .58f,-24, .72f,-8, .86f,0, 1.08f,2, 1.22f,4, 1.42f,9, 1.70f,47, 1.98f,108);
        private static readonly Track ShoulderTilt = new Track(
            0,78, .18f,64, .38f,38, .52f,18, .76f,-3, .94f,-7, 1.12f,-8, 1.36f,6, 1.53f,23, 1.75f,58, 2,78);
        private static readonly Track ForwardArc = new Track(
            0,53, .21f,35, .40f,5, .54f,-13, .78f,-12, 1,-12, 1.15f,-14, 1.46f,-9, 1.7f,10, 2,53);

        private V World(int i) => frames[i].Apply(Pivot(i));
        private static V ArcMix(V from, V to, float gain)
        {
            float radius = L(from.Length(), to.Length(), gain);
            float angle = AngleLerp(Turn(from), Turn(to), gain);
            return new V(C(angle), S(angle)) * radius;
        }

        private void PoseShoulders(RigSample s)
        {
            if (!archer || strikeTime <= 0 || mount <= 0) return;
            float t = strikeTime;
            float gain = opposite ? Window(.39f, .79f, 1.41f, 1.96f, t) : Window(.11f, .39f, 1.5f, 1.97f, t);
            if (gain <= 0) return;
            float accent = s.Action == RigAction.Special ? -3.6f * liftArm : 0;
            float up = UpperArc.At(t), low = LowArc.At(t), depth = UpperDepth.At(t);
            float carry = 1 - .087f * Window(.29f, .54f, .60f, .87f, t);
            float peak = Window(.50f, .80f, 1.005f, 1.36f, t);
            float drape = layout.id == "TianGong" ? .023f : 0;
            // Separate keys for broad capes, narrow shoulders and the mirrored sleeve.
            V chinOffset;
            switch (layout.id)
            {
                case "GreenRanger": chinOffset = new V(-.013f,.052f); break;
                case "ForestStalker": chinOffset = new V(-.019f,.039f); break;
                case "StarChaser": chinOffset = new V(-.026f,.052f); break;
                case "GloomWatcher": chinOffset = new V(-.001f,.034f); break;
                case "SilverArcher": chinOffset = new V(.008f,.029f); break;
                case "WhiteFeatherArcher": chinOffset = new V(.029f,.045f); break;
                case "TianGong": chinOffset = new V(.031f,.041f); break;
                default: chinOffset = new V(-.013f,.030f); break;
            }
            void Fit(int hand, bool near)
            {
                int e = skeleton.joints[hand].parentIndex;
                int u = skeleton.joints[e].parentIndex;
                V shoulder0 = Pivot(u), elbow0 = Pivot(e), wrist0 = Pivot(hand);
                float a = V.Distance(shoulder0, elbow0), b = V.Distance(elbow0, wrist0);
                if (a < .015f * height || b < .015f * height) return;
                V start = World(u), mid = World(e), end = World(hand);
                V shoulder = DeformTrunk(shoulder0);
                V baseShift = near ? new V(.003f, -.015f) : new V(.006f,-.005f);
                shoulder += height * liftArm * baseShift;
                V upper = near ? Direction(up) * (a * depth) : Direction(ShoulderTilt.At(t) + accent) * a;
                V lower = near ? Direction(low) * (b * carry) : Direction(ForwardArc.At(t) + accent) * b;
                V join = shoulder + upper;
                if (near)
                {
                    // The outline of an almost edge-on arm is determined by its projected
                    // length. Keep the bent sleeve on the visible side of the torso.
                    V target = World(neck) + height * chinOffset;
                    V aim = target - lower;
                    if (opposite)
                    {
                        shoulder.X -= .076f * height * jointTurn;
                        aim.X = Math.Max(aim.X, shoulder.X - .81f * a);
                    }
                    join = V.Lerp(join, aim, peak);
                    // The recoil is carried by the upper body first. Give the hand
                    // a different return arc so it clears the face at game speed.
                    join += new V(-.009f,.011f) * (height * relaxArm);
                    lower *= 1 - .116f * relaxArm;
                    lower.Y += .008f * height * relaxArm;
                }
                else
                {
                    float y = World(neck).Y + (.013f + drape + (s.Action == RigAction.Special ? -.014f : 0)) * height;
                    float correction = Math.Max(-.052f*height, Math.Min(.052f*height, y - join.Y - lower.Y));
                    join.Y += correction * .47f * peak;
                    lower.Y += correction * .53f * peak;
                    lower = Unit(lower) * b;
                }
                V arm = ArcMix(mid - start, join - shoulder, gain);
                V elbow = V.Lerp(start, shoulder, gain) + arm;
                V wrist = elbow + ArcMix(end - mid, lower, gain);
                V socket = shoulder0;
                if (near && !opposite)
                {
                    // Paint extends inside the armhole. Bind that region to the torso
                    // so turning the arm does not reveal the crescent underneath.
                    socket += new V(.15f, .22f) * a;
                    if (layout.id == "TianGong") socket = shoulder0 + new V(.06f,.10f)*a;
                }
                else if (!near) socket.Y += .11f * a;
                V legacy = SleeveFrame(shoulder0, elbow0, V.Lerp(start, shoulder, gain), elbow).Apply(socket);
                V at = DeformTrunk(socket);
                if (near && opposite) at = shoulder;
                float attach = near ? jointTurn * gain : gain;
                V pivot = V.Lerp(legacy, at, attach);
                // Lock the seam inside the socket and vary the projected reach. The
                // hand can come toward camera, but a sleeve cannot lengthen on screen.
                float source = V.Distance(socket, elbow0);
                V reach = elbow - pivot;
                float amount = reach.Length();
                if (source > .001f && amount > .001f)
                {
                    float length = Math.Min(1.037f * source, Math.Max((opposite ? .39f : .42f) * source, amount));
                    elbow = pivot + reach * (length / amount);
                    V fore = wrist - elbow;
                    float f = fore.Length();
                    if (f > .001f) wrist = elbow + fore * (Math.Min(1.022f * b, Math.Max(.63f * b, f)) / f);
                }
                frames[u] = SleeveFrame(socket, elbow0, pivot, elbow);
                frames[e] = SleeveFrame(elbow0, wrist0, elbow, wrist);
                float settle = near ? relaxArm * .085f : 0;
                frames[hand] = Frame.Around(wrist0, wrist, frames[hand].Angle + settle);
            }
            Fit(Bow.drawIndex, true);
            Fit(skeleton.propIndex, false);
            // Reattach the independently hanging sleeve strips to their solved joint.
            for (int i=0; i<frames.Length; i++)
            {
                var j = skeleton.joints[i];
                if (!j.followReach || j.parentIndex < 0) continue;
                V p = Pivot(i);
                frames[i] = Frame.Around(p, frames[j.parentIndex].Apply(p), frames[i].Angle);
            }
        }

        private V ShapeSleeve(RigLayer l, V p, V own, float mix, JointSpec elbow)
        {
            var upper = frames[elbow.parentIndex];
            var lower = frames[l.hingeIndex];
            if (!Directed) return V.Lerp(upper.Apply(p), lower.Apply(p), mix);
            // Limit the shared band at tight bends. A whole opposite sleeve must not
            // be pulled through the elbow by a single shared affine transform.
            float aligned = U(.5f + .5f * V.Dot(upper.X, lower.X));
            float carry = .33f + .65f * aligned;
            if (archer) carry *= 1 - .95f * jointTurn;
            if (stitchElbow) carry = 1;
            V soft = V.Lerp(upper.Apply(p), lower.Apply(p), mix);
            return V.Lerp(own, soft, carry);
        }

        private V ShapeTrim(RigLayer b, V p, V q)
        {
            if (wolf && neck >= 0 && b.jointIndex == spine && b.file == "body") return TuckChest(q);
            // Secondary arm silhouettes painted onto the chest need to tuck
            // underneath the independently moving sleeve on an inward turn.
            if ((seaSleeve || tunicSleeve) &&
                b.jointIndex == spine && nearShoulder >= 0 && b.file == "torso")
            {
                V offset = p - Pivot(nearShoulder);
                float margin = (seaSleeve ? .039f : .012f) * height;
                float excess = Math.Max(0, margin - offset.X);
                if (excess <= 0) return q;
                float excursion = V.Distance(frames[nearShoulder].X, frames[spine].X);
                float gate = Ease(.055f, .55f, excursion) *
                    Ease(-.025f * height, .030f * height, offset.Y) *
                    (1 - Ease(.10f * height, .165f * height, offset.Y));
                V tucked = DeformTrunk(p + V.UnitX * (.825f * excess * gate));
                if (!seaSleeve) return tucked;
                V axis = frames[spine].X, sleeve = frames[nearShoulder].X;
                float inward = axis.Y * sleeve.X - axis.X * sleeve.Y;
                float link = (1 - Ease(-.049f * height, .012f * height, offset.X)) *
                    (1 - Ease(.086f * height, .17f * height, offset.Y));
                V joined = V.Lerp(q, frames[nearShoulder].Apply(p), link);
                return V.Lerp(joined, tucked, Ease(.08f, .54f, inward));
            }
            // These sleeve caps include some collarbone or repeat trim on the
            // chest. Release its influence progressively, well before the elbow.
            if (stitchCollar && b.hingeIndex >= 0 && form == Form.Upright)
            {
                int root = skeleton.joints[b.hingeIndex].parentIndex;
                float offset = p.Y - Pivot(root).Y;
                float length = Math.Min((shortCap ? .071f : .112f) * height,
                    .75f * V.Distance(Pivot(root), Pivot(b.hingeIndex)));
                if (offset < length)
                    q = V.Lerp(DeformTrunk(p), q, Ease((shortCap ? -.028f : .002f) * height, length, offset));
            }
            if (wrists != null) q = FitWrist(b, p, q);
            if (!archer || jointTurn <= 0 || b.hingeIndex < 0) return q;
            int drawElbow = skeleton.joints[Bow.drawIndex].parentIndex;
            V target = Pivot(b.hingeIndex);
            V centre = frames[b.hingeIndex].Apply(target);
            bool upper = b.jointIndex != b.hingeIndex;
            if (drawElbow == b.hingeIndex)
            {
                float overhang = upper ? p.Y - target.Y : target.Y - p.Y;
                float w = Ease(0, .049f * height, overhang) * jointTurn;
                q = V.Lerp(q, centre, (upper ? .25f : .29f) * w);
                if (layout.id == "EclipseArcher" && upper)
                {
                    V s = Pivot(b.jointIndex);
                    float trim = Ease(0, .035f * height, p.X - s.X) *
                        Window(-.012f,.016f,.045f,.08f,(p.Y - s.Y)/height);
                    q.Y -= .007f * height * trim * jointTurn;
                }
            }
            else if (upper && !opposite)
            {
                V s = Pivot(b.jointIndex);
                float profile = (1 - Ease(.01f, .072f, (p.Y - s.Y) / height)) * liftArm;
                q += new V(-.012f * height, -.22f * (p.X - s.X) + .002f * height) * profile;
            }
            return q;
        }
    }
}
