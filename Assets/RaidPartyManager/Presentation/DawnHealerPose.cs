using System;
using System.Numerics;

namespace RaidPartyManager.Presentation
{
    // Registered art coordinates increase to the right and down. No transform feeds back
    // into the next frame, so pauses or a slow UI refresh cannot accumulate drift.
    internal sealed class DawnHealerPose
    {
        internal enum Part
        {
            Hair, HighRibbon, LowRibbon, FarRibbon, FarLeg, NearLeg, LotusArm,
            Dress, Lantern, Sleeve, Capelet, Head, Lids, Staff
        }

        internal const float Period = 1.36f;
        private const float Tau = 6.28318530718f;
        private const float Stance = .56f;

        private struct Bone
        {
            private Vector2 pivot, origin, axisX, axisY;

            public static Bone Pivot(Vector2 rest, Vector2 at, float radians, float stretch = 1f)
            {
                float c = Cos(radians), s = Sin(radians);
                return new Bone { pivot = rest, origin = at,
                    axisX = new Vector2(c, s), axisY = new Vector2(-s * stretch, c * stretch) };
            }

            public static Bone Segment(Vector2 a, Vector2 b, Vector2 start, Vector2 end)
            {
                var rest = b - a;
                var posed = end - start;
                float c = Vector2.Dot(rest, posed) / rest.LengthSquared();
                float s = (rest.X * posed.Y - rest.Y * posed.X) / rest.LengthSquared();
                return new Bone { pivot = a, origin = start, axisX = new Vector2(c, s), axisY = new Vector2(-s, c) };
            }

            public Vector2 At(Vector2 point)
            {
                var local = point - pivot;
                return origin + local.X * axisX + local.Y * axisY;
            }
        }

        private struct Leg
        {
            private Bone thigh, shin, shoe;
            private float kneeY, ankleY;

            // Points on the painted sole, from the heel to the toe. The lowest point
            // changes as the foot rolls. Keep that point on the road in stance.
            private static readonly Vector2[] NearSole =
            {
                new Vector2(621,2164), new Vector2(630,2175), new Vector2(666,2233),
                new Vector2(675,2242), new Vector2(702,2258), new Vector2(738,2269),
                new Vector2(756,2272), new Vector2(783,2266), new Vector2(792,2260)
            };
            private static readonly Vector2[] FarSole =
            {
                new Vector2(901,2215), new Vector2(928,2224), new Vector2(937,2225),
                new Vector2(991,2240), new Vector2(1009,2249), new Vector2(1045,2256),
                new Vector2(1072,2257), new Vector2(1099,2255), new Vector2(1117,2250)
            };

            public void Place(bool near, float phase, float roadSpeed, float ground, Bone torso)
            {
                var sole = near ? new Vector2(704,2259) : new Vector2(1004,2247);
                var hip = near ? new Vector2(854,1438) : new Vector2(982,1440);
                var knee = near ? new Vector2(852,1640) : new Vector2(984,1640);
                var ankle = near ? new Vector2(680,2106) : new Vector2(952,2108);
                kneeY = knee.Y;
                ankleY = ankle.Y;
                float length = Period * roadSpeed;
                float travel = length * Stance;
                float dx, clearance, roll;
                if (phase < Stance)
                {
                    // The planted boot travels left at the same speed as the promenade.
                    dx = length * (Stance * .5f - phase);
                    clearance = 0;
                    roll = -.11f * (1 - Ease(0, .14f, phase)) + .23f * Ease(.38f, Stance, phase);
                }
                else
                {
                    float t = (phase - Stance) / (1 - Stance);
                    dx = travel * (Ease(0, 1, t) - .5f) - length * (1 - Stance) * t * (1 - t) * (1 - 2*t);
                    float swing = Sin(t * Tau * .5f);
                    clearance = 81f * swing * swing;
                    roll = .23f - .34f * Ease(.12f, .90f, t) + .08f * swing;
                }
                float angle = (near ? -.37f : -.164f) + roll;
                var local = Bone.Pivot(sole, Vector2.Zero, angle);
                float bottom = float.MinValue;
                foreach (var contact in near ? NearSole : FarSole)
                    bottom = Math.Max(bottom, local.At(contact).Y);
                var at = new Vector2((near ? 851 : 922) + dx, ground - (near ? 0 : 17) - clearance - bottom);
                shoe = Bone.Pivot(sole, at, angle);

                // Two-link knee solve. Both knees bend toward the direction of travel.
                var top = torso.At(hip);
                var foot = shoe.At(ankle);
                var delta = foot - top;
                float distance = Math.Max(1f, delta.Length());
                var dir = delta / distance;
                float upper = (knee - hip).Length();
                float lower = (ankle - knee).Length();
                float along = (distance * distance + upper * upper - lower * lower) / (2 * distance);
                float forward = (float)Math.Sqrt(Math.Max(0, upper * upper - along * along));
                var hinge = top + dir * along + new Vector2(dir.Y, -dir.X) * forward;
                thigh = Bone.Segment(hip, knee, top, hinge);
                shin = Bone.Segment(knee, ankle, hinge, foot);
            }

            public Vector2 At(Vector2 p)
            {
                var calf = Vector2.Lerp(thigh.At(p), shin.At(p), Ease(kneeY - 72, kneeY + 72, p.Y));
                return Vector2.Lerp(calf, shoe.At(p), Ease(ankleY - 90, ankleY + 45, p.Y));
            }
        }

        private Bone body, head, sleeve, farArm, staff, lamp;
        private Leg nearLeg, farLeg;
        private float beat, air;
        public float Blink { get; private set; }

        public void Set(double seconds, float roadSpeed, float ground)
        {
            float cycle = (float)(seconds % Period / Period);
            beat = cycle * Tau;
            air = (float)(seconds % 3.9 / 3.9) * Tau;
            float bounce = 12 * Cos(beat * 2 - .20f) - 11;
            float lean = .012f * Sin(beat - .3f);
            Vector2 waist = new Vector2(914, 991);
            body = Bone.Pivot(waist, waist + new Vector2(7 * Sin(beat), bounce), lean, 1 + .0055f * Sin(air));
            nearLeg.Place(true, cycle, roadSpeed, ground, body);
            farLeg.Place(false, (cycle + .5f) % 1, roadSpeed, ground, body);

            Vector2 neck = new Vector2(925,439), shoulder = new Vector2(749,715);
            Vector2 wrist = new Vector2(940,975), elbow = new Vector2(1076,702), hook = new Vector2(853,955);
            head = Bone.Pivot(neck, body.At(neck), lean + .016f * Sin(2*beat - .64f) + .009f * Sin(air));
            sleeve = Bone.Pivot(shoulder, body.At(shoulder), lean + .107f * Cos(beat - .18f));
            farArm = Bone.Pivot(elbow, body.At(elbow), lean - .061f * Cos(beat - .14f) - .01f * Sin(air));
            staff = Bone.Pivot(wrist, sleeve.At(wrist), lean + .032f * Cos(beat - .86f));
            lamp = Bone.Pivot(hook, body.At(hook), lean + .088f * Cos(beat - 1.04f) + .036f * Sin(beat * 2 - .9f));
            float t = (float)(seconds % 9.73);
            Blink = Math.Max(BlinkAt(t-1.76f), Math.Max(BlinkAt(t-5.82f), BlinkAt(t-6.12f)));
        }

        private static float BlinkAt(float t) => Ease(0,.034f,t) * (1 - Ease(.082f,.15f,t));
        private static float Sin(float x) => (float)Math.Sin(x);
        private static float Cos(float x) => (float)Math.Cos(x);
        private static float Ease(float a, float b, float x)
        {
            float u = Math.Min(1, Math.Max(0, (x-a)/(b-a)));
            return u * u * (3-2*u);
        }

        // Weights are zero at the attachment. The travelling phase reaches the tips last.
        private Vector2 Trail(Vector2 p, float weight, float delay, float x, float y)
        {
            float phase = beat - delay - 1.6f * weight;
            p.X += weight * x * (.76f * Sin(phase) + .24f * Sin(air - weight));
            p.Y += weight * y * (.68f * Cos(phase) + .32f * Sin(2 * phase - .4f));
            return p;
        }

        public Vector2 Skin(Part part, Vector2 p)
        {
            switch (part)
            {
                case Part.NearLeg: return nearLeg.At(p);
                case Part.FarLeg: return farLeg.At(p);
                case Part.Head:
                case Part.Lids:
                    return Trail(head.At(p), Ease(447,783,p.Y), p.X > 985 ? .82f : .48f, 18, 5);
                case Part.Hair:
                    return Trail(head.At(p), Ease(328,1000,p.Y + .27f * (786 - p.X)), .68f, 38, 28);
                case Part.HighRibbon: return Trail(body.At(p), Ease(671,1420,p.Y), .65f, 52, 68);
                case Part.LowRibbon: return Trail(body.At(p), Ease(815,1670,p.Y), 1.42f, 66, 48);
                case Part.FarRibbon: return Trail(body.At(p), Ease(920,1690,p.Y), .28f, 52, 43);
                case Part.LotusArm: return Trail(farArm.At(p), Ease(916,1390,p.Y), .2f, 22, 12);
                case Part.Sleeve: return Trail(sleeve.At(p), Ease(1020,1390,p.Y), 1.26f, 26, 16);
                case Part.Staff: return staff.At(p);
                case Part.Lantern: return lamp.At(p);
                case Part.Dress:
                    var skirt = body.At(p);
                    float fall = Ease(1090,1910,p.Y);
                    float side = (p.X - 888) / 484;
                    skirt.X += fall * (27 * Sin(beat - .83f) + 15 * side * Cos(2*beat - .75f));
                    skirt.Y += fall * (14 * side * Cos(beat - .26f) - 15 * Sin(2*beat - 1.4f + side));
                    return skirt;
                default: return body.At(p);
            }
        }
    }
}
