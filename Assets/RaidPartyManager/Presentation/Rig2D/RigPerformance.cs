using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // Authored in native drawing units. Body excursions below are fractions of the
    // painted span, not screen pixels or offsets to the actual combat position.
    [Serializable]
    internal sealed class MotionProfile
    {
        public int version = 0;
        public float load = 0, drive = 0, sink = 0, lean = 0, shock = 0, recoil = 0;
        public float snap = 0, flutter = 0, breath = 0;
        public bool predator = false, chant = false;
        public string jaw = "";
        public float closed = 0, open = 0, earX = 0, earY = 0, earRadius = 0;
        [NonSerialized] internal int jawIndex = -1;
    }

    [Serializable]
    internal sealed class BowSpec
    {
        public string draw = "";
        public float upperX = 0, upperY = 0, lowerX = 0, lowerY = 0;
        public float pinchX = 0, pinchY = 0, anchor = 0, raiseY = 0, drawAngle = 0;
        public float tipX = 0, tipY = 0, nockX = 0, nockY = 0;
        public float cant = 0, reach = 0, tension = 0, stringWidth = 0, shoulderTurn = 0;
        public bool mechanical = false, reverseElbow = false;
        [NonSerialized] internal int drawIndex = -1;
        internal V Upper => new V(upperX, upperY);
        internal V Lower => new V(lowerX, lowerY);
        internal V Pinch => new V(pinchX, pinchY);
        internal V Tail => new V(nockX, nockY);
        internal V Tip => new V(tipX, tipY);
    }

    [Flags]
    internal enum FacePose { Rest = 1, Blink = 2, Focus = 4, Voice = 8, Flinch = 16, Fallen = 32 }

    internal sealed partial class RegisteredPose
    {
        private MotionProfile Acting => skeleton.acting;
        private BowSpec Bow => skeleton.bow;
        private bool Directed => Acting != null && Acting.version == 1;
        private bool Armed => Bow != null && !string.IsNullOrEmpty(Bow.draw);
        private float compress, impulse, impact, strikeTime, secondaryWind, jaw, ambient, bounce;
        private float pull, mount, loose, tremor, recoil;
        private V top, bottom, midpoint, sight;
        internal FacePose Expression { get; private set; }
        internal float JawOpen => jaw;
        internal V Top => collapse.Apply(top);
        internal V Bottom => collapse.Apply(bottom);
        internal V Nock => collapse.Apply(midpoint);
        internal float Tension => pull;
        internal float Ring => tremor;

        private static bool BindPerformance(RigLayout data, Dictionary<string,int> names)
        {
            var sk = data.skeleton;
            var a = sk.acting;
            if (a != null && a.version != 0)
            {
                if (a.version != 1 || !(a.snap >= .48f && a.snap <= .94f && a.load >= 0 && a.load <= .18f &&
                    a.drive >= 0 && a.drive < .27f && a.sink >= 0 && a.sink <= .15f &&
                    Math.Abs(a.lean) <= .25f && a.shock >= 0 && a.shock < .15f &&
                    Math.Abs(a.recoil) <= .12f && a.breath >= 0 && a.breath <= .025f &&
                    a.flutter >= 0 && a.flutter <= 2 && Math.Abs(a.closed) <= 1.6f && Math.Abs(a.open) <= 1.6f))
                    return false;
                a.jawIndex = -1;
                if (!string.IsNullOrEmpty(a.jaw) && !names.TryGetValue(a.jaw, out a.jawIndex)) return false;
            }
            int limbs = 0, cords = 0, masks = 0;
            foreach (var b in data.layers)
            {
                if (b.faces < 0 || b.faces > 63 || b.bowPart < 0 || b.bowPart > 3) return false;
                masks |= b.faces;
                if (b.bowPart == 1) limbs++;
                if (b.bowPart == 2)
                {
                    if ((b.rows & 1) != 0 || b.cols < 2) return false;
                    cords++;
                }
                if ((b.bowPart == 1 || b.bowPart == 2) && b.jointIndex != sk.propIndex) return false;
            }
            if (masks != 0 && (masks != 63 || a == null || a.version == 0)) return false;
            var bow = sk.bow;
            if (bow == null || string.IsNullOrEmpty(bow.draw)) return limbs == 0 && cords == 0;
            if (a == null || a.version == 0 || limbs != 1 || cords != 1 || sk.propIndex < 0 ||
                !names.TryGetValue(bow.draw, out bow.drawIndex) || bow.drawIndex == sk.propIndex ||
                !(V.Distance(bow.Upper, bow.Lower) >= data.span * .05f &&
                  Math.Abs(bow.upperX) <= data.width && Math.Abs(bow.lowerX) <= data.width &&
                  Math.Abs(bow.upperY) <= data.height && Math.Abs(bow.lowerY) <= data.height &&
                  bow.stringWidth > 0 && bow.stringWidth < .02f && bow.tension >= 0 && bow.tension < .12f)) return false;
            if (bow.mechanical) return sk.pairedIndex == bow.drawIndex;
            bool HasArm(int i)
            {
                int e = sk.joints[i].parentIndex;
                return e >= 0 && sk.joints[e].parentIndex >= 0;
            }
            return sk.pairedIndex < 0 && HasArm(sk.propIndex) && HasArm(bow.drawIndex) &&
                bow.anchor > .08f && bow.anchor < .52f && bow.reach > .5f && bow.reach <= 1 &&
                Math.Abs(bow.shoulderTurn) <= .14f && Math.Abs(bow.cant) < .9f && Math.Abs(bow.drawAngle) < Tau && Math.Abs(bow.raiseY) < .4f &&
                V.DistanceSquared(bow.Tip, bow.Tail) > 10;
        }

        private static float Window(float a, float b, float c, float d, float t) =>
            Ease(a, b, t) * (1 - Ease(c, d, t));

        // The impact key is always u=1. Combat already owns hit stop; no extra
        // elapsed-time state here. Holding or seeking a sample also holds the fabric.
        private void Direct(RigSample s, float u, bool cast, bool special, bool hit, bool down,
            ref float snap, ref float recovery, ref float pain)
        {
            var p = Acting;
            float t = s.Phase;
            float start = p.snap + (special ? .023f : 0);
            strikeTime = cast ? u : 0;
            float fire = cast ? Ease(start, 1, u) : 0;
            float overshoot = cast ? Window(1, 1.115f, 1.115f, 1.32f, u) : 0;
            float recoilBeat = cast ? Window(1.13f, 1.38f, 1.38f, 1.78f, u) : 0;
            float anticipation = cast ? Ease(.01f, start - .07f, u) : 0;
            concentration = anticipation * (1 - fire);
            thrust = fire * (1 - Ease(1.11f, 1.97f, u)) * (1 + .065f * overshoot - .145f * recoilBeat);
            snap = cast ? Window(start + .028f, 1, 1.045f, 1.295f, u) - .34f * recoilBeat : 0;
            recovery = cast ? Window(1.12f, 1.36f, 1.48f, 1.985f, u) : 0;
            pain = hit ? Window(0, .095f, .235f, .72f, t) - .15f * Window(.48f, .735f, .77f, .985f, t) : 0;
            lag = hit ? Window(.035f, .23f, .32f, .89f, t) - .085f * Window(.68f, .88f, .89f, 1, t) : 0;
            impact = pain;
            balance = special ? 1.13f : 1;
            bounce = p.predator && cast ? Window(1.07f, 1.32f, 1.32f, 1.68f, u) : 0;
            compress = cast ? Window(.04f, start, start, 1.02f, u) + (p.predator ? .78f * bounce : .31f * recoilBeat) : 0;
            impulse = thrust + .092f * overshoot - .29f * recoilBeat;
            secondaryWind = cast ? Window(start + .04f, 1.13f, 1.14f, 1.41f, u) -
                .44f * Window(1.29f, 1.56f, 1.57f, 1.97f, u) : hit ? -lag : 0;
            ambient = 1 - (cast ? Window(0, .42f, 1.61f, 2, u) : hit ? Window(0, .1f, .6f, 1, t) : 0);
            if (cast || hit) Blink = 0;
            Expression = Blink >= .5f ? FacePose.Blink : FacePose.Rest;
            if (down && t >= .10f) Expression = FacePose.Fallen;
            else if (hit && t < .78f) Expression = FacePose.Flinch;
            else if (cast && u >= .082f && u < 1.84f)
            {
                float from = p.chant ? (special ? .27f : .45f) : p.predator ? .52f : start + .012f;
                bool call = u >= from && u < (p.chant ? 1.51f : 1.32f);
                if (Armed && !special && !Bow.mechanical) call = false;
                Expression = call ? FacePose.Voice : FacePose.Focus;
            }
            float growl = .105f + .052f * S(seconds * 3.35f);
            jaw = down ? growl * (1 - Ease(.04f, .34f, t)) : hit ? L(growl, .81f, Math.Max(0, pain)) :
                cast ? L(growl, 1, Window(.32f, special ? .73f : .905f, .975f, 1.18f, u)) +
                    .19f * Window(1.19f, 1.33f, 1.39f, 1.75f, u) : growl;
            if (cast && u >= 1 && u < 1.19f) jaw = L(.10f, 1, 1 - Ease(.975f, 1.18f, u));
            if (Armed)
            {
                mount = cast ? Window(.015f, .505f, 1.22f, 1.98f, u) : 0;
                loose = cast ? Ease(.942f, 1, u) : 0;
                pull = cast ? Ease(.355f, .846f, u) * (1 - loose) : 0;
                recoil = cast ? Window(.952f, 1.075f, 1.095f, 1.47f, u) - .22f * Window(1.27f, 1.48f, 1.51f, 1.85f, u) : 0;
                float q = U((u - 1f) / .59f);
                tremor = cast && u > 1 ? S(Tau * 2.62f * q) * (float)Math.Exp(-3.3f * q) * (1 - Ease(.78f, 1, q)) : 0;
            }
        }
        private float balance;

        private V Weight(bool death, bool cast, bool hit)
        {
            var p = Acting;
            float push = (p.drive * impulse - p.load * concentration) * balance -
                p.shock * impact - (Armed ? p.recoil * recoil : 0);
            float lower = p.sink * compress * balance + .011f * Math.Max(0, lag)
                - p.sink * (p.predator ? .33f : .055f) * thrust;
            if (!walking && !death && !cast && !hit)
                lower += p.breath * (.5f - .5f * C(wave));
            return new V(d * push, lower) * height;
        }

        private float ActJoint(JointSpec j, int i)
        {
            if (i == Acting.jawIndex || j.opposedJaw)
                return (j.opposedJaw ? -d : d) * L(Acting.closed, Acting.open, U(jaw));
            if (j.id == "chest" || j.id == "torso")
                return Acting.lean * (impulse - .66f * concentration) * balance - .026f * impact;
            if (j.id == "neck" || j.id == "head")
                return -.37f * Acting.lean * impulse + .024f * compress;
            if (j.id == "mantle" || j.id == "shawl" || j.id == "cloak" || j.id == "pin" || j.id == "mane")
                return (j.id == "mane" ? .012f : .044f) * Acting.flutter * secondaryWind * physics;
            return 0;
        }

        private V Ear(V p)
        {
            var a = Acting;
            if (a.earRadius <= 0) return p;
            V delta = p - new V(a.earX, a.earY);
            float w = Ease(0, .62f, -delta.Y / a.earRadius) * (1 - Ease(.6f, 1.24f, Math.Abs(delta.X) / a.earRadius));
            float time = seconds % 3.1f;
            float flick = Window(.64f, .725f, .74f, .893f, time) - .45f * Window(.78f, .89f, .89f, 1.04f, time);
            float angle = w * (.12f * flick * ambient + .14f * concentration - .15f * thrust + .19f * lag) * rest;
            return p + new V(-delta.Y, delta.X) * angle;
        }

        private static float Turn(V v) => (float)Math.Atan2(v.Y, v.X);
        private static V Rotate(V v, float a) => new V(v.X * C(a) - v.Y * S(a), v.X * S(a) + v.Y * C(a));
        private static V Unit(V v) => v / Math.Max(.0001f, v.Length());
        private static float AngleLerp(float a, float b, float t) => a + Turn(new V(C(b - a), S(b - a))) * t;
        private V Pivot(int index) => new V(skeleton.joints[index].x, skeleton.joints[index].y);

        // Rotate each of the two illustrated arm segments at its socket. Blending
        // the angles keeps their lengths intact even on the first and last frames.
        private void Reach(int hand, V goal, float turn, float side)
        {
            int elbow = skeleton.joints[hand].parentIndex, upper = skeleton.joints[elbow].parentIndex;
            V root = Pivot(upper), joint = Pivot(elbow), wrist = Pivot(hand);
            V start = frames[upper].Apply(root), to = goal - start, axis = Unit(to);
            V arm = joint - root, fore = wrist - joint;
            float a = arm.Length(), b = fore.Length();
            float span = Math.Max(Math.Abs(a - b) + .1f, Math.Min(a + b - .1f, to.Length()));
            float length = Math.Max(-a, Math.Min(a, (span * span + a * a - b * b) / (2 * span)));
            V bend = axis * length + new V(-axis.Y, axis.X) * (side * (float)Math.Sqrt(Math.Max(0, a * a - length * length)));
            float first = AngleLerp(frames[upper].Angle, Turn(bend) - Turn(arm), mount);
            float next = AngleLerp(frames[elbow].Angle, Turn(axis * span - bend) - Turn(fore), mount);
            V at = start + Rotate(arm, first), end = at + Rotate(fore, next);
            frames[upper] = Frame.Around(root, start, first);
            frames[elbow] = Frame.Around(joint, at, next);
            frames[hand] = Frame.Around(wrist, end, AngleLerp(frames[hand].Angle, turn, mount));
        }

        private V Bend(V p)
        {
            var spec = Bow;
            V grip = new V(skeleton.gripX, skeleton.gripY);
            V axis = Unit(spec.Lower - spec.Upper);
            V normal = new V(axis.Y, -axis.X);
            if (spec.mechanical && V.Dot(normal, new V(skeleton.emitterX, skeleton.emitterY) - grip) < 0) normal = -normal;
            if (spec.mechanical)
            {
                V arm = V.DistanceSquared(p, spec.Upper) < V.DistanceSquared(p, spec.Lower) ? spec.Upper : spec.Lower;
                float weight = 1 - Ease(.02f, .09f, V.Distance(arm, p) / height);
                return p - normal * (weight * spec.tension * height * (pull - .13f * tremor));
            }
            float along = V.Dot(p - grip, axis);
            float extent = Math.Max(1, Math.Abs(V.Dot((along < 0 ? spec.Upper : spec.Lower) - grip, axis)));
            float factor = Ease(.21f, 1, Math.Abs(along) / extent);
            return p - (normal + Math.Sign(along) * .72f * axis) *
                (factor * spec.tension * height * (pull - .18f * tremor));
        }

        private void Aim(RigSample s)
        {
            var spec = Bow;
            if (spec.mechanical || mount <= 0) return;
            int bow = skeleton.propIndex, draw = spec.drawIndex;
            int lower = skeleton.joints[bow].parentIndex, shoulder = skeleton.joints[lower].parentIndex;
            V origin = frames[shoulder].Apply(Pivot(shoulder));
            float length = V.Distance(Pivot(shoulder), Pivot(lower)) + V.Distance(Pivot(lower), Pivot(bow));
            float load = Ease(.375f, .855f, strikeTime);
            float cant = spec.cant + .058f * (1 - load) - .081f * recoil - (s.Action == RigAction.Special ? .085f : 0);
            float rotation = .25f * Tau - Turn(spec.Lower - spec.Upper) + cant;
            V forward = Rotate(new V(1, 0), cant), down = new V(-forward.Y, forward.X);
            V wrist = origin + forward * (length * (spec.reach - .13f * (1 - load) - .048f * recoil)) +
                down * (height * (spec.raiseY + .048f * (1 - load)));
            Reach(bow, wrist, rotation, 1);
            V grip = frames[bow].Apply(new V(skeleton.gripX, skeleton.gripY));
            V restCord = frames[bow].Apply((spec.Upper + spec.Lower) * .5f);
            float brace = V.Dot(grip - restCord, forward);
            float extension = L(brace, spec.anchor * height, load);
            float handAngle = spec.drawAngle + cant - .12f * recoil;
            V target = grip - forward * (extension + height * .025f * recoil) -
                down * (height * (.021f - .005f * recoil));
            V fingertip = Rotate(spec.Pinch - Pivot(draw), handAngle);
            // On a reversed stance the chest turns away from the camera. Shift
            // the farther shoulder within the torso as the two shoulders overlap.
            if (spec.shoulderTurn != 0)
            {
                int upper = skeleton.joints[skeleton.joints[draw].parentIndex].parentIndex;
                frames[upper].Offset.X += d * height * spec.shoulderTurn * mount;
            }
            Reach(draw, target - fingertip, handAngle, spec.reverseElbow ? -1 : 1);
            // Loose silk follows the solved elbow's position, not the rigid
            // swing angle of the forearm. Gravity keeps its hem pointing down.
            for (int i = 0; i < frames.Length; ++i)
            {
                var socket = skeleton.joints[i];
                if (!socket.followReach || socket.parentIndex < 0) continue;
                V pin = Pivot(i);
                frames[i] = Frame.Around(pin, frames[socket.parentIndex].Apply(pin), frames[i].Angle);
            }
        }

        private void StringPose()
        {
            var spec = Bow;
            Frame bow = frames[skeleton.propIndex];
            top = bow.Apply(Bend(spec.Upper));
            bottom = bow.Apply(Bend(spec.Lower));
            V axis = Unit(bottom - top), forward = new V(axis.Y, -axis.X);
            V grip = bow.Apply(new V(skeleton.gripX, skeleton.gripY));
            sight = grip - axis * (.021f * height);
            V centre = V.Lerp(top, bottom, U(V.Dot(sight - top, axis) / Math.Max(.01f, V.Distance(top, bottom))));
            if (spec.mechanical)
            {
                V latch = bow.Apply(spec.Pinch);
                forward = Unit(bow.Apply(new V(skeleton.emitterX, skeleton.emitterY)) - grip);
                centre = (top + bottom) * .5f;
                midpoint = V.Lerp(centre, latch, pull);
            }
            else
            {
                V pinch = frames[spec.drawIndex].Apply(spec.Pinch);
                float catchThread = Ease(.377f, .51f, strikeTime) * (1 - loose);
                midpoint = V.Lerp(centre, pinch, catchThread);
            }
            midpoint += forward * (tremor * height * (spec.mechanical ? .012f : .021f));
        }

        private V Silk(RigLayer b, V p)
        {
            V normal = Unit(new V(bottom.Y - top.Y, top.X - bottom.X));
            float v = U((p.Y - b.y) / b.h);
            V centre = v < .5f ? V.Lerp(top, midpoint, 2 * v) : V.Lerp(midpoint, bottom, 2 * v - 1);
            return centre + normal * (height * Bow.stringWidth * ((p.X - b.x) / b.w - .5f));
        }

        private V Arrow(RigLayer b, V p)
        {
            var spec = Bow;
            if (spec.mechanical)
            {
                V tip = frames[skeleton.propIndex].Apply(spec.Tip);
                V baseLine = spec.Tip - spec.Tail;
                V q = p - spec.Tail;
                float u = U(V.Dot(q, baseLine) / baseLine.LengthSquared());
                return V.Lerp(midpoint, tip, u) + Rotate(q - baseLine * u, Turn(tip - midpoint) - Turn(baseLine));
            }
            Frame hand = frames[spec.drawIndex];
            // Slide the grasp from the shaft to its nock before lifting the arrow
            // onto the string. The hand and string coincide until the release.
            float place = Ease(.19f, .51f, strikeTime);
            V pinch = hand.Apply(spec.Pinch);
            V holding = V.Lerp(spec.Pinch, spec.Tail, place);
            V nock = strikeTime < .51f ? pinch : midpoint;
            V source = spec.Tip - spec.Tail;
            V aim = sight - nock;
            float face = AngleLerp(hand.Angle, Turn(aim) - Turn(source), place);
            float reach = Math.Max(1, (aim.Length() + .056f * height) / source.Length());
            V extension = Unit(source);
            V local = p - holding;
            local += extension * (V.Dot(local, extension) * place * (Math.Min(1.29f, reach) - 1));
            return nock + Rotate(local, face);
        }
    }
}
