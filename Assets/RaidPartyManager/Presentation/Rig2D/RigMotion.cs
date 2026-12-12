using System;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // The menu scrolls a road in panel pixels. Keep planted feet at that speed
    // even when the layout scales down a long company on a narrow screen.
    internal struct RigWalkClock
    {
        internal const float MaxStrideFraction = .32f;
        private double last, cycle;
        private bool started;

        internal RigSample Sample(RigLayout data, double now, float pixelsPerUnit, float roadPixelsPerSecond)
        {
            float speed = pixelsPerUnit > 0 ? Math.Max(0, roadPixelsPerSecond) / pixelsPerUnit : 0;
            float limit = MaxStrideFraction * data.span;
            double period = data.walkPeriod;
            if (data.skeleton?.feet?.Length > 0 && speed * period > limit) period = limit / speed;
            // Integrate phase so a resize retains the current foot and support.
            if (!started || now < last)
                cycle = now / period;
            else
                cycle += (now - last) / period;
            cycle -= Math.Floor(cycle);
            last = now;
            started = true;
            return new RigSample(RigAction.Walk, (float)cycle, (float)(now % 3794.7),
                stride: (float)(speed * period));
        }
    }

    // A pure, stateless-in-time evaluator. The offline inspector and both renderers
    // skin the same grid. All distance coefficients are relative to the actor's span.
    internal sealed class RigMotion
    {
        private const float Tau = (float)Math.PI * 2;
        private static float Sin(float a) => (float)Math.Sin(a);
        private static float Cos(float a) => (float)Math.Cos(a);
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
        private static float E(float a, float b, float s)
        {
            float u = Math.Max(0, Math.Min(1, (s - a) / (b - a)));
            return u * u * (3 - 2 * u);
        }
        private static float BlinkAt(float t) => E(0, .037f, t) * (1 - E(.083f, .157f, t));
        internal static bool Supports(string family) => family switch
        {
            "guard" or "heavy" or "spear" or "armor" or "bow" or "staff" or "caster" or
            "dual" or "support" or "float" or "serpent" or "beast" or "wing" or "spider" or
            "machine" or "colossus" or "rider" or "twin" or "gunner" or "wraith" => true,
            _ => false
        };

        private struct Bone
        {
            public float Angle;
            private V pivot, origin, axisX, axisY;
            public static Bone At(V rest, V posed, float angle, float sx = 1, float sy = 1)
            {
                float c = Cos(angle), s = Sin(angle);
                return new Bone { pivot = rest, origin = posed, Angle = angle,
                    axisX = new V(c * sx, s * sx), axisY = new V(-s * sy, c * sy) };
            }
            public static Bone Segment(V a, V b, V start, V end)
            {
                V r = b - a, p = end - start;
                float divisor = Math.Max(1e-5f, r.LengthSquared());
                float c = V.Dot(r, p) / divisor, s = (r.X * p.Y - r.Y * p.X) / divisor;
                return new Bone { pivot = a, origin = start, axisX = new V(c, s), axisY = new V(-s, c) };
            }
            public V Apply(V p) => origin + axisX * (p.X - pivot.X) + axisY * (p.Y - pivot.Y);
        }

        private struct Leg
        {
            private Bone thigh, shin, boot;
            private float knee, ankle, softness;
            public void Place(RigLayer b, V hip, float direction, float span, float phase,
                float stride, float walk, float crouch, float fall, float ground)
            {
                V pivot = new V(b.px, b.py), k = new V(b.kx, b.ky), a = new V(b.ax, b.ay), sole = new V(b.fx, b.fy);
                knee = k.Y; ankle = a.Y; softness = Math.Min(span * .035f, (a.Y - k.Y) * .3f);
                const float stance = .56f;
                float travel = stride * stance, dx, clearance = 0, roll;
                if (phase < stance)
                {
                    dx = stride * (.5f * stance - phase);
                    roll = -.108f * (1 - E(0, .14f, phase)) + .20f * E(.38f, stance, phase);
                }
                else
                {
                    float t = (phase - stance) / (1 - stance);
                    dx = travel * (E(0, 1, t) - .5f) - stride * (1 - stance) * t * (1 - t) * (1 - 2 * t);
                    float swing = Sin(t * Tau * .5f);
                    clearance = Math.Min(span * .041f, (b.fy - b.py) * .135f) * swing * swing;
                    roll = .20f - .308f * E(.12f, .90f, t) + .061f * swing;
                }
                bool near = b.role == RigRole.NearLeg;
                float angle = b.roll * walk + direction * (roll * walk + (near ? .21f : .08f) * fall);
                float bottom = 0;
                var local = Bone.At(sole, V.Zero, angle);
                if (b.sole != null)
                {
                    for (int i = 0; i + 1 < b.sole.Length; i += 2)
                        bottom = Math.Max(bottom, local.Apply(new V(b.sole[i], b.sole[i + 1])).Y);
                }
                float rest = b.stepX > 0 ? b.stepX : b.fx;
                float x = Mix(b.fx, rest + direction * dx, walk) + direction * span * (.027f * crouch - (near ? .045f : .056f) * fall);
                if (b.landX > 0) x = Mix(x, b.landX, fall);
                float y = Mix(b.fy, ground - (near ? 0 : span * .008f), walk) - clearance * walk - bottom - (near ? 0 : span * .047f * fall);
                var support = new V(x, y);
                boot = Bone.At(sole, support, angle);
                V foot = boot.Apply(a), delta = foot - hip;
                float distance = Math.Max(1, delta.Length());
                V dir = delta / distance;
                float upper = (k - pivot).Length(), lower = (a - k).Length();
                float along = (distance * distance + upper * upper - lower * lower) / (2 * distance);
                float forward = (float)Math.Sqrt(Math.Max(0, upper * upper - along * along));
                V hinge = hip + dir * along + new V(dir.Y, -dir.X) * (forward * direction);
                // Preserve the painted bent knee at rest. Transition into the IK solve
                // during a stride or when giving way; never lengthen a detached boot.
                V painted = Bone.Segment(pivot, a, hip, foot).Apply(k);
                hinge = V.Lerp(painted, hinge, Math.Min(1, walk + crouch + .58f * fall));
                thigh = Bone.Segment(pivot, k, hip, hinge);
                shin = Bone.Segment(k, a, hinge, foot);
            }
            public V Apply(V p)
            {
                var calf = V.Lerp(thigh.Apply(p), shin.Apply(p), E(knee - softness, knee + softness, p.Y));
                return V.Lerp(calf, boot.Apply(p), E(ankle - softness * 1.15f, ankle + softness * .62f, p.Y));
            }
        }

        private readonly RigLayout layout;
        private readonly Bone[] bones;
        private readonly Leg[] legs;
        private readonly Bone[] landed, lowerArm;
        private readonly bool[] linked;
        private readonly float[] liftHand;
        private readonly V[] handAnchor;
        private readonly float span, d;
        private readonly bool heavy, floating, quadruped, mechanical, longBody;
        private float beat, air, walk, breath, coil, strike, impact, special, flinch, lag, fall, drop, crouch, flutter;
        private float arm, off, implement, rootAngle, settle;
        private Bone root, collapse;
        internal RegisteredPose Complete { get; }
        public float Blink { get; private set; }
        public RigMotion(RigLayout data)
        {
            layout = data;
            if (data.schema == 2)
            {
                Complete = new RegisteredPose(data);
                return;
            }
            bones = new Bone[data.layers.Length];
            legs = new Leg[data.layers.Length];
            landed = new Bone[data.layers.Length];
            lowerArm = new Bone[data.layers.Length];
            linked = new bool[data.layers.Length];
            liftHand = new float[data.layers.Length];
            handAnchor = new V[data.layers.Length];
            foreach (var part in data.layers)
                if (part.parentIndex >= 0) linked[part.parentIndex] = true;
            span = data.span; d = data.facing;
            heavy = data.template == "heavy" || data.template == "armor" || data.template == "colossus";
            floating = data.template == "float" || data.template == "wraith" || data.template == "wing" || data.template == "serpent";
            quadruped = data.template == "beast" || data.template == "rider" || data.template == "spider";
            mechanical = data.template == "machine" || data.template == "colossus";
            longBody = quadruped || mechanical || data.template == "serpent";
        }

        public void Set(RigSample sample)
        {
            if (Complete != null)
            {
                Complete.Set(sample);
                Blink = Complete.Blink;
                return;
            }
            float t = sample.Phase, seconds = sample.Seconds;
            bool death = sample.Action == RigAction.Death, hit = sample.Action == RigAction.Hit;
            bool active = sample.Action == RigAction.Attack || sample.Action == RigAction.Special;
            special = sample.Action == RigAction.Special ? 1 : 0;
            walk = sample.Action == RigAction.Walk ? 1 : 0;
            if (death) seconds = t;
            air = (seconds % 3.9f) * (Tau / 3.9f);
            beat = walk > 0 ? t * Tau : seconds * (Tau / 3.2f);
            breath = Sin(2 * beat);
            float u = t < sample.Contact ? t / sample.Contact : 1 + (t - sample.Contact) / (1 - sample.Contact);
            coil = active ? E(0, .59f, u) * (1 - E(.62f, 1, u)) : 0;
            strike = active ? E(.59f, 1, u) * (1 - E(1.19f, 2, u)) : 0;
            impact = active ? E(.80f, 1, u) * (1 - E(1, 1.57f, u)) : 0;
            flinch = hit ? E(0, .10f, t) * (1 - E(.23f, .7f, t)) - .105f * E(.47f, .74f, t) * (1 - E(.74f, 1, t)) : 0;
            lag = hit ? E(0, .21f, t) * (1 - E(.33f, .84f, t)) : 0;
            crouch = death ? E(0, .25f, t) * (1 - E(.35f, .84f, t)) : 0;
            drop = death ? E(.08f, .61f, t) : 0;
            settle = death ? .041f * E(.6f, .735f, t) * (1 - E(.735f, .9f, t)) : 0;
            fall = death ? E(.17f, .61f, t) - settle : 0;
            flutter = (.55f + .45f * walk) * (death ? 1 - E(.27f, .86f, t) : 1);
            float blinkClock = seconds % 9.73f;
            Blink = Math.Max(BlinkAt(blinkClock - 1.76f), Math.Max(BlinkAt(blinkClock - 5.82f), BlinkAt(blinkClock - 6.12f)));
            if (hit) Blink = Math.Max(Blink, E(0, .07f, t) * (1 - E(.34f, .65f, t)));
            if (death) Blink = Math.Max(Blink, E(.07f, .19f, t));

            float power = 1 + special * .23f;
            float rock = heavy ? .74f : 1;
            float run = quadruped ? 1.48f : 1;
            float x = (walk > 0 ? .0033f * Sin(beat) : .0016f * Sin(air)) * (1 - drop);
            float y = (walk > 0 ? .006f * Cos(2 * beat - .2f) - .0059f : -.0026f * (1 + breath)) * (1 - drop);
            if (floating) y += (.018f * Sin(air) - .02f) * (1 - drop);
            bool ranged = layout.template == "bow" || layout.template == "gunner";
            x += -.024f * coil + (ranged ? -.012f : .038f) * strike * power - .045f * flinch - .038f * crouch;
            y += .021f * coil - .010f * impact + .024f * lag + (longBody ? .034f : .081f) * crouch;
            rootAngle = d * rock * ((.006f * Sin(air - .4f) + .012f * Sin(beat - .3f) * walk) * (1 - drop)
                - .087f * coil + (ranged ? -.042f : .096f) * strike * power - .157f * flinch + .134f * crouch);
            V waist = new V(layout.pivotX, layout.pivotY);
            root = Bone.At(waist, waist + span * new V(x * d * run, y * rock), rootAngle, 1,
                1 + (mechanical ? .001f : .0055f) * Sin(air) * (1 - drop));
            V pivot = new V(layout.rootX, layout.ground - span * .34f);
            float fallAngle = longBody ? (mechanical ? -.28f : -.47f) : -1.60f;
            float sink = longBody ? .115f : .218f;
            collapse = Bone.At(pivot, pivot + new V(d * (longBody ? -.06f : .156f) * span * fall,
                span * (sink * fall - .035f * Sin(fall * (float)Math.PI))), d * fallAngle * fall, 1, 1 - (longBody ? .26f : 0) * fall);

            Gesture(power);
            float stride = sample.Stride > 0 ? sample.Stride : span * (heavy ? .117f : .162f);
            stride = Math.Min(stride, span * .25f);
            Array.Clear(liftHand, 0, liftHand.Length);
            foreach (int i in layout.solveOrder)
            {
                var b = layout.layers[i];
                var parent = b.parentIndex < 0 ? root : bones[b.parentIndex];
                V joint = new V(b.px, b.py), origin = parent.Apply(joint);
                if (b.parentIndex >= 0 && layout.layers[b.parentIndex].bend != 0)
                    origin = ArmPoint(b.parentIndex, joint);
                float local = Joint(b);
                float actionRotation = b.wind * coil + b.sweep * strike + b.thrust * impact;
                float turn = parent.Angle + b.angle + d * (local * b.strength + b.restTurn * drop +
                    actionRotation * (1 + .09f * special));
                if (b.role == RigRole.Weapon || b.role == RigRole.Shield || b.role == RigRole.Bow)
                {
                    // The wrist can counter-rotate a long prop while maintaining the exact grip.
                    float counter = b.lockGrip > 0 ? b.lockGrip : b.role == RigRole.Shield ? .32f : .84f;
                    turn -= counter * (parent.Angle - root.Angle);
                }
                if (b.role == RigRole.Orb) origin.Y += span * .007f * Sin(air + b.delay) * (1 - drop);
                if (b.role == RigRole.Body || b.role == RigRole.Skirt)
                    bones[i] = Bone.At(joint, origin, turn, b.scaleX, b.scaleY * (1 + .004f * breath * (1 - drop)));
                else
                    bones[i] = Bone.At(joint, origin, turn, b.scaleX, b.scaleY);
                if (b.bend != 0)
                {
                    V elbow = new V(b.ex, b.ey);
                    float flex = b.bend * (strike * (1 + .10f * special) + .32f * coil) +
                        .041f * walk * Cos(beat - b.delay - .7f) + .079f * lag;
                    lowerArm[i] = Bone.At(elbow, bones[i].Apply(elbow), turn + d * flex);
                }
                if (IsRigid(b.role))
                    landed[i] = GroundProp(b, joint, origin, turn);
                if (b.IsLeg)
                {
                    float phase = t + (b.role == RigRole.FarLeg ? .5f : 0);
                    legs[i].Place(b, origin, d, span, phase - (float)Math.Floor(phase), stride * b.strength,
                        walk, crouch, fall, layout.ground);
                }
            }
        }

        // Feather the elbow fold across the registered sleeve. Child pivots use
        // exactly this interpolation, so the hand and its prop share a contact.
        private V ArmPoint(int i, V p)
        {
            var b = layout.layers[i];
            V elbow = new V(b.ex, b.ey), axis = elbow - new V(b.px, b.py);
            float t = V.Dot(p - elbow, axis) / Math.Max(1, axis.LengthSquared());
            return V.Lerp(bones[i].Apply(p), lowerArm[i].Apply(p), E(-.18f, .21f, t));
        }

        private static bool IsRigid(RigRole role) =>
            role == RigRole.Weapon || role == RigRole.Shield || role == RigRole.Bow;

        private Bone GroundProp(RigLayer b, V pivot, V at, float turn)
        {
            var grip = fall > 0 ? RestOnFloor(collapse.Apply(at)) : at;
            float angle = turn + collapse.Angle;
            var hull = b.contactHull;
            if (hull != null && hull.Length >= 4)
            {
                // Check the painted convex hull, not the transparent rectangle.
                // Rotate around the wrist before asking the arm to lift the grip.
                float Penetration(float r, out float tangent)
                {
                    float s = Sin(r), c = Cos(r), depth = 0;
                    tangent = 0;
                    for (int j = 0; j < hull.Length; j += 2)
                    {
                        float x = hull[j] - pivot.X, y = hull[j + 1] - pivot.Y;
                        float excess = grip.Y + x * s + y * c - layout.ground;
                        if (excess <= depth) continue;
                        depth = excess;
                        tangent = x * c - y * s;
                    }
                    return depth;
                }
                float correction = 0;
                for (int n = 0; n < 5; ++n)
                {
                    float depth = Penetration(angle + correction, out float tangent);
                    if (depth < 1 || Math.Abs(tangent) < span * .046f) break;
                    float step = Math.Min(.225f, Math.Max(-.225f, depth / tangent));
                    if (Penetration(angle + correction - step, out _) >= depth) break;
                    correction -= step;
                }
                float limit = .09f + .77f * E(0, .25f, fall);
                angle += Math.Min(limit, Math.Max(-limit, correction));
                float rise = Penetration(angle, out _);
                if (rise > 0 && b.parentIndex >= 0)
                {
                    int armIndex = b.parentIndex;
                    var parent = layout.layers[armIndex];
                    if (parent.role == RigRole.Arm || parent.role == RigRole.OffArm || parent.role == RigRole.Forearm)
                    {
                        rise = Math.Min(.165f * span, rise);
                        grip.Y -= rise;
                        liftHand[armIndex] = rise;
                        handAnchor[armIndex] = pivot;
                    }
                }
            }
            return Bone.At(pivot, grip, angle, b.scaleX, b.scaleY);
        }

        private void Gesture(float power)
        {
            float charge = coil * power, release = strike * power;
            switch (layout.template)
            {
                case "heavy":
                case "armor":
                    arm = .27f * charge - .37f * release; off = -.22f * release;
                    implement = -.32f * charge + .51f * release; break;
                case "guard":
                case "dual":
                case "twin":
                    arm = .26f * charge - .43f * release; off = .16f * charge - .25f * strike;
                    implement = -.31f * charge + .41f * release; break;
                case "spear":
                    arm = .23f * charge - .45f * release; off = .09f * charge - .21f * release;
                    implement = -.08f * charge + .57f * release; break;
                case "bow":
                case "gunner":
                    arm = .28f * charge - .13f * release; off = -.23f * charge - .27f * release;
                    implement = -.055f * charge + .064f * impact; break;
                case "staff":
                case "support":
                    arm = -.31f * charge - .34f * release; off = -.17f * charge - .62f * release;
                    implement = -.095f * charge + .31f * release; break;
                case "beast":
                case "rider":
                case "spider":
                    arm = -.25f * charge + .31f * release; off = -.21f * charge + .23f * strike;
                    implement = .27f * release; break;
                case "machine":
                case "colossus":
                    arm = -.14f * charge + .23f * release; off = -.21f * strike;
                    implement = .13f * charge - .32f * release; break;
                default:
                    arm = .09f * charge - .49f * release; off = -.25f * charge - .42f * release;
                    implement = -.18f * charge + .25f * release; break;
            }
        }

        private float Joint(RigLayer b)
        {
            float wave = Cos(beat - b.delay), idle = Sin(air - b.delay) * (1 - drop);
            switch (b.role)
            {
                case RigRole.Head:
                    return .011f * idle + .016f * Sin(2 * beat - .64f) * flutter + .098f * coil
                        - .113f * strike - .1f * lag + .19f * crouch + .124f * drop;
                case RigRole.Arm:
                    return .021f * idle + .108f * walk * wave + arm + .193f * lag - .19f * drop;
                case RigRole.OffArm:
                    return -.027f * idle - .082f * walk * wave + off + .195f * lag + .37f * drop;
                case RigRole.Forearm:
                    return -.045f * walk * wave - .15f * coil - .10f * strike + .055f * lag;
                case RigRole.Shield:
                    return .012f * idle + .027f * walk * wave - .083f * coil + .072f * impact;
                case RigRole.Weapon:
                case RigRole.Bow:
                    return .017f * idle + .027f * walk * wave + implement - .076f * lag + .134f * drop;
                case RigRole.Trinket:
                case RigRole.Chain:
                    return .026f * idle + walk * (.09f * wave + .031f * Sin(beat * 2 - .9f))
                        + .11f * coil - .16f * strike - .16f * lag - .26f * drop;
                case RigRole.Wing:
                    return .11f * wave * flutter + .13f * coil - .16f * strike + .29f * drop;
                case RigRole.Leg:
                    return .23f * walk * wave + .046f * flinch - .10f * coil + .085f * strike + .18f * drop;
                case RigRole.Claw:
                    return .044f * idle + .21f * walk * wave - .21f * coil + .39f * strike + .18f * lag + .20f * drop;
                case RigRole.Jaw:
                    return .024f * idle + .31f * coil - .04f * impact + .11f * flinch;
                case RigRole.Tail:
                case RigRole.Fin:
                    return .058f * idle + .087f * wave * flutter + .09f * lag - .17f * strike;
                case RigRole.Rotor:
                    return .08f * idle + .16f * walk * wave + .76f * strike + .20f * flinch;
                case RigRole.Wheel:
                    return walk * beat;
                case RigRole.Core:
                case RigRole.Orb:
                    return .037f * idle - .07f * coil + .15f * strike;
                case RigRole.Crown: return .02f * idle + .06f * lag;
                default: return 0;
            }
        }

        private V Flow(V pt, float weight, float delay, float amplitude, float lift, float drag)
        {
            float phase = beat - delay - 1.61f * weight;
            float trail = coil - strike + 1.5f * lag - .7f * crouch;
            pt.X += d * span * weight * (amplitude * (flutter * (.76f * Sin(phase) + .24f * Sin(air - weight)) + .67f * trail) - walk * drag);
            pt.Y += span * weight * (lift * (flutter * (.68f * Cos(phase) + .32f * Sin(phase * 2 - .4f)) - .31f * trail) - walk * drag * .4f);
            return pt;
        }

        public V Skin(int i, V rest)
        {
            if (Complete != null) return Complete.Skin(i, rest);
            RigLayer b = layout.layers[i];
            if (b.role == RigRole.Lids && Blink < .46f)
                return new V(layout.rootX, layout.ground); // zero-area triangles
            V p = b.IsLeg ? legs[i].Apply(rest) : b.bend != 0 ? ArmPoint(i, rest) : bones[i].Apply(rest);
            if ((b.role == RigRole.Arm || b.role == RigRole.OffArm) && b.parentIndex >= 0)
            {
                float strength = E(-.02f, .061f, (rest.Y - b.py) / span);
                if (b.pin > 0) p = V.Lerp(p, bones[b.parentIndex].Apply(rest), b.pin * (1 - strength));
            }
            float rel = (rest.Y - b.py) / Math.Max(1, b.y + b.h - b.py);
            float w = E(.05f, .96f, rel) * b.strength;
            switch (b.role)
            {
                case RigRole.Ribbon:
                    p = Flow(p, w, b.delay, .027f, .026f, .048f); break;
                case RigRole.Hair:
                    p = Flow(p, w, b.delay, .017f, .014f, .025f); break;
                case RigRole.Cape:
                    p = Flow(p, w, b.delay, .019f, .013f, .022f); break;
                case RigRole.Head:
                    p = Flow(p, E(.025f, .21f, (rest.Y - b.py) / span) * b.strength, .62f, .008f, .002f, 0); break;
                case RigRole.Arm:
                case RigRole.OffArm:
                    if (!linked[i] || rel > .82f) p = Flow(p, E(.23f, .36f, (rest.Y - b.py) / span) * b.strength, b.delay, .008f, .004f, 0); break;
                case RigRole.Collar:
                    p = Flow(p, w, .36f, .0025f, .0022f, 0); break;
                case RigRole.Skirt:
                    float h = E(.035f, .42f, (rest.Y - layout.pivotY) / span) * b.strength;
                    float lateral = d * (rest.X - layout.rootX) / (.24f * span);
                    p.X += d * h * span * ((.012f * Sin(beat - .81f) + .006f * lateral * Cos(2 * beat - .75f)) * flutter
                                            + .018f * (coil - strike + lag) - .011f * walk);
                    p.Y += h * span * ((.006f * lateral * Cos(beat - .27f) - .007f * Sin(2 * beat - 1.4f + lateral)) * flutter - .017f * crouch);
                    break;
                case RigRole.Wing:
                case RigRole.Fin:
                case RigRole.Tail:
                    float dist = (rest - new V(b.px, b.py)).Length() / Math.Max(b.w, b.h);
                    p = Flow(p, E(.08f, .94f, dist) * b.strength, b.delay, .018f, .035f, .01f);
                    break;
            }
            if (IsRigid(b.role)) return landed[i].Apply(rest);
            if (fall > 0) p = RestOnFloor(collapse.Apply(p));
            if (liftHand[i] > 0)
            {
                V shoulder = new V(b.px, b.py);
                V axis = handAnchor[i] - shoulder;
                float k = V.Dot(rest - shoulder, axis) / Math.Max(1, axis.LengthSquared());
                p.Y -= liftHand[i] * E(.10f, .90f, k);
            }
            return p;
        }

        private V RestOnFloor(V p)
        {
            float edge = layout.ground - .054f * span;
            if (p.Y <= edge) return p;
            float excess = (p.Y - edge) / (.054f * span);
            p.X -= d * span * .008f * fall * Math.Max(0, excess - 1);
            p.Y = Mix(p.Y, edge + span * .054f * (1 - (float)Math.Exp(-excess)), E(0, .23f, fall));
            return p;
        }
    }
}