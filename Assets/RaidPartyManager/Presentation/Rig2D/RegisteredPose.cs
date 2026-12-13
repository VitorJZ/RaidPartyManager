using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // Full-coordinate layers can share one transform. A paint layer is not a joint.
    // In particular the palm, staff and fingers all use the same grasp matrix.
    [Serializable]
    internal sealed class RegisteredSkeleton
    {
        public JointSpec[] joints = null;
        public MotionProfile acting = null;
        public BowSpec bow = null;
        public ContactSpec[] feet = null;
        public float dropAngle = 0, dropX = 0, positionX = 0, positionY = 0;
        // Additional roll from first contact to the resting pose, in facing-local radians.
        public float landingRoll = 0;
        public float stride = 0;
        public string propJoint = "";
        public float gripX = 0, gripY = 0, emitterX = 0, emitterY = 0;
        public string pairedHand = "";
        public float hovering = 0;
        public bool coordinatedFall = false;
        public float settleTurn = 0, settleX = 0, settleY = 0;
        public GroundPatch[] groundPatches = null;
        [NonSerialized] internal int propIndex = -1, pairedIndex = -1;
    }

    [Serializable]
    internal sealed class GroundPatch
    {
        public float x = 0, y = 0, width = 0, height = 0, shade = 0;
        public bool persistent = false;
    }

    [Serializable]
    internal sealed class JointSpec
    {
        public string id = "", parent = "";
        public float x = 0, y = 0, inherit = 1, lead = 0, idle = 0, walk = 0;
        public float prepare = 0, cast = 0, flick = 0, stagger = 0, sink = 0, fall = 0;
        public float specialPrepare = 0, specialCast = 0, recover = 0, secondary = 0;
        public bool keepAboveFloor = false, planted = false, fixedMount = false, followReach = false, opposedJaw = false;
        [NonSerialized] internal int parentIndex;
    }

    [Serializable]
    internal sealed class ContactSpec
    {
        public string thigh = "", boot = "";
        public float hx = 0, hy = 0, kx = 0, ky = 0, ax = 0, ay = 0;
        public float heel = 0, toe = 0, floor = 0, centre = 0, phase = 0;
        public float heelY = 0, toeY = 0, stepHeel = 0, stepHeelY = 0, stepToe = 0, stepToeY = 0;
        public float shadowWidth = 0, shadowWalkWidth = 0, shadowDepth = 0, shade = 1;
        internal V Heel(bool walk) => walk && stepHeelY > 0 ? new V(stepHeel, stepHeelY) : new V(heel, heelY > 0 ? heelY : floor);
        internal V Ball(bool walk) => walk && stepToeY > 0 ? new V(stepToe, stepToeY) : new V(toe, toeY > 0 ? toeY : floor);
        public float collapseX = 0, collapseY = 0, bend = 1, travel = 1, rise = 1;
        public float raise = 0, reach = 0;
        public bool arched = false;
        public float[] support = null;
        [NonSerialized] internal int thighIndex, bootIndex;
    }

    // Independent of the Unity player. Every action is seekable on the caller's
    // timeline, including its impact hold. Standing never runs a step oscillator.
    internal sealed partial class RegisteredPose
    {
        private const float Tau = 6.28318530718f;
        private static float S(float a) => (float)Math.Sin(a);
        private static float C(float a) => (float)Math.Cos(a);
        private static float L(float x, float y, float t) => x + t * (y - x);
        private static float U(float x) => Math.Max(0, Math.Min(1, x));
        private static float Ease(float a, float b, float x)
        {
            float t = U((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }
        private static float BlinkAt(float t) => Ease(0, .033f, t) * (1 - Ease(.093f, .152f, t));
        internal struct Frame
        {
            internal V X, Y, Offset;
            internal float Angle;
            internal V Apply(V p) => Offset + X * p.X + Y * p.Y;
            internal static Frame Around(V pivot, V target, float angle)
            {
                V x = new V(C(angle), S(angle)), y = new V(-x.Y, x.X);
                return new Frame { Angle = angle, X = x, Y = y, Offset = target - x * pivot.X - y * pivot.Y };
            }
            internal static Frame Link(V p, V q, V a, V b)
            {
                V r = q - p, d = b - a;
                float k = 1 / Math.Max(.001f, r.LengthSquared());
                V y = new V((r.Y * d.X - r.X * d.Y) * k, V.Dot(r, d) * k);
                V x = new V(y.Y, -y.X) / Math.Max(.001f, y.Length());
                return new Frame { X = x, Y = y, Offset = a - x * p.X - y * p.Y, Angle = (float)Math.Atan2(x.Y, x.X) };
            }
        }
        private struct Step
        {
            internal Frame Upper, Lower, Sole;
            internal float AnkleY, KneeY, Joint;
            internal bool Arch;
            internal V Hinge, Across, Ankle;
            internal float KneeTurn, AnkleTurn;
            internal V UpperPoint(V p)
            {
                // The outside of a broad bend needs more room than the centre.
                float width = Math.Abs(p.X - Hinge.X);
                float zone = Math.Max(Joint, Math.Min(.56f * (AnkleY - KneeY), width * KneeTurn));
                float w = Arch ? Ease(-zone, zone * .7f, V.Dot(p - Hinge, Across)) :
                    Ease(KneeY - zone, KneeY + zone * .7f, p.Y);
                return V.Lerp(Upper.Apply(p), Lower.Apply(p), w);
            }
            internal V FootPoint(V p)
            {
                float edge = AnkleY + .43f * Joint;
                if (p.Y >= edge) return Sole.Apply(p);
                float zone = Math.Max(Joint, Math.Min(.58f * (AnkleY - KneeY), Math.Abs(p.X - Ankle.X) * AnkleTurn));
                return V.Lerp(UpperPoint(p), Sole.Apply(p), Ease(AnkleY - zone, edge, p.Y));
            }
        }

        private readonly RigLayout layout;
        private readonly RegisteredSkeleton skeleton;
        private readonly Frame[] frames;
        private readonly Step[] steps;
        private readonly int[] legNumber;
        private readonly float d, height;
        private Frame collapse;
        private float folded, wind, seconds, wave, concentration, thrust, lag, rest, physics;
        private bool walking, released;
        internal float Blink { get; private set; }
        internal float Fall => folded;
        internal int Supports => steps.Length;
        internal int ShadowCount => Supports + (skeleton.groundPatches?.Length ?? 0);

        internal static bool Bind(RigLayout data)
        {
            var r = data.skeleton;
            if (r == null || r.joints == null || r.joints.Length == 0 || r.joints.Length > 64 ||
                r.feet == null || r.feet.Length > 12 || !(Math.Abs(r.dropAngle) <= 3.15f &&
                Math.Abs(r.landingRoll) <= 1 && Math.Abs(r.dropAngle + r.landingRoll) <= 3.15f)) return false;
            r.propIndex = r.pairedIndex = -1;
            var names = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < r.joints.Length; i++)
            {
                JointSpec j = r.joints[i];
                if (j == null || string.IsNullOrWhiteSpace(j.id) || names.ContainsKey(j.id) ||
                    !(Math.Abs(j.x) < data.width * 2 && Math.Abs(j.y) < data.height * 2 &&
                      Math.Abs(j.inherit) <= 2 && Math.Abs(j.walk) <= Tau && Math.Abs(j.cast) <= Tau)) return false;
                j.parentIndex = -1;
                if (!string.IsNullOrEmpty(j.parent) && !names.TryGetValue(j.parent, out j.parentIndex)) return false;
                names.Add(j.id, i);
            }
            if (!string.IsNullOrEmpty(r.propJoint) && !names.TryGetValue(r.propJoint, out r.propIndex)) return false;
            if (!string.IsNullOrEmpty(r.pairedHand))
            {
                if (r.propIndex < 0 || !names.TryGetValue(r.pairedHand, out r.pairedIndex) ||
                    r.pairedIndex == r.propIndex) return false;
                foreach (var index in new[] {r.pairedIndex, r.propIndex})
                {
                    int elbow = r.joints[index].parentIndex;
                    if (elbow < 0 || r.joints[elbow].parentIndex < 0) return false;
                }
            }
            if (!(Math.Abs(r.hovering) <= .12f && Math.Abs(r.settleTurn) <= 1.6f &&
                  Math.Abs(r.settleX) < data.span && Math.Abs(r.settleY) < data.span)) return false;
            if (r.groundPatches != null)
            {
                if (r.groundPatches.Length > 16) return false;
                foreach (var patch in r.groundPatches)
                    if (patch == null || !(patch.x >= 0 && patch.x <= data.width && patch.y > 0 && patch.y <= data.height &&
                        patch.width > 0 && patch.width < 2 * data.width && patch.height > 0 && patch.height < data.height &&
                        patch.shade >= 0 && patch.shade <= 1)) return false;
            }
            var used = new HashSet<int>();
            foreach (var foot in r.feet)
            {
                if (foot == null || string.IsNullOrEmpty(foot.thigh) || string.IsNullOrEmpty(foot.boot) ||
                    !names.TryGetValue(foot.thigh, out foot.thighIndex) || !names.TryGetValue(foot.boot, out foot.bootIndex) ||
                    !used.Add(foot.thighIndex) || !used.Add(foot.bootIndex) ||
                    !((foot.hy < foot.ky || (foot.arched && foot.hy < foot.ay)) && foot.ky < foot.ay && foot.ay < foot.floor && foot.toe != foot.heel) ||
                    foot.support == null || foot.support.Length < 4 || foot.support.Length > 128 || foot.support.Length % 2 != 0)
                    return false;
            }
            foreach (var b in data.layers)
            {
                b.hingeIndex = -1;
                if (!string.IsNullOrEmpty(b.hinge) &&
                    (!names.TryGetValue(b.hinge, out b.hingeIndex) || r.joints[b.hingeIndex].parentIndex < 0 ||
                     !(b.hingeRadius > 0 && b.hingeRadius <= data.span &&
                       Math.Abs(b.hingeX) <= 1.01f && Math.Abs(b.hingeY) <= 1.01f))) return false;
                if (string.IsNullOrEmpty(b.joint) || !names.TryGetValue(b.joint, out b.jointIndex) ||
                    !(Math.Abs(b.flow) <= 2.0f && Math.Abs(b.tipX) <= data.width * 2 && Math.Abs(b.tipY) <= data.height * 2))
                    return false;
            }
            return BindPerformance(data, names);
        }

        internal RegisteredPose(RigLayout data)
        {
            layout = data; skeleton = data.skeleton;
            frames = new Frame[skeleton.joints.Length]; steps = new Step[skeleton.feet.Length];
            legNumber = new int[frames.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                legNumber[skeleton.feet[i].thighIndex] = i + 1;
                legNumber[skeleton.feet[i].bootIndex] = -i - 1;
            }
            d = data.facing; height = data.span;
            BindDeformation();
            BindSkin();
        }

        private void Foot(int i, float cycle, float stride, V pelvisDelta, float crouch)
        {
            ContactSpec f = skeleton.feet[i];
            V hip = new V(f.hx, f.hy), knee = new V(f.kx, f.ky), ankle = new V(f.ax, f.ay);
            V heel = f.Heel(walking), ball = f.Ball(walking);
            V baseFoot = (heel + ball) * .5f;
            V support = baseFoot;
            float angle = 0;
            if (walking)
            {
                const float stance = .58f;
                float p = (cycle + f.phase) % 1;
                float travel = stride * f.travel, dx, lift = 0;
                if (p < stance)
                {
                    dx = travel * (.5f * stance - p);
                    angle = -.078f * (1 - Ease(0, .095f, p)) + .135f * Ease(.43f, stance, p);
                }
                else
                {
                    float u = (p - stance) / (1 - stance), step = S(.5f * Tau * u);
                    dx = travel * (stance * (Ease(0, 1, u) - .5f) - (1 - stance) * u * (1 - u) * (1 - 2 * u));
                    lift = .042f * height * step * step * f.rise;
                    angle = .135f - .213f * Ease(.09f, .94f, u) + .044f * step;
                }
                angle *= d;
                // Contact errors are relative to each painted contact's own projected
                // floor. A heel behind a toe is not on the toe's screen scanline.
                V lever = ball - baseFoot;
                float rollHeight = Math.Abs(lever.X * S(angle) + lever.Y * (C(angle) - 1));
                support = new V(f.centre + d * dx, baseFoot.Y - lift - rollHeight);
            }
            else if (f.raise > 0 && concentration > 0 && !braceForefeet && !(wolf && f.phase == 0))
            {
                // Only an attack forelimb may leave its rest support during wind-up.
                support += new V(d * f.reach, -f.raise) * (concentration * height);
                angle -= d * .24f * concentration;
            }
            else if (folded > 0)
            {
                support += new V(f.collapseX, f.collapseY) * folded;
                angle = d * .18f * folded;
            }
            var boot = Frame.Around(baseFoot, support, angle);
            V foot = boot.Apply(ankle), start = hip + pelvisDelta;
            V joint = knee;
            if (Directed && f.arched)
            {
                // The crest of a spider or crab leg is *above* its root. A human
                // knee solver clamps it past the hip and switches branches as the
                // base folds. Transport the illustrated arch with both endpoints.
                V ankleDelta = foot - ankle;
                float flank = f.kx < layout.rootX ? -1 : 1;
                float crest = (hip.Y - knee.Y) / height;
                joint += .67f * pelvisDelta + .33f * ankleDelta;
                joint.X += flank * (.05f * height * folded + .14f * (pelvisDelta.Y - ankleDelta.Y));
                joint.Y += folded * height * (.046f + .23f * U(crest));
            }
            else if (walking || crouch > 0 || folded > 0 || f.raise * concentration > 0)
            {
                V delta = foot - start;
                float length = Math.Max(1, delta.Length());
                float upper = (knee - hip).Length(), lower = (ankle - knee).Length();
                V u = delta / length;
                float along = (length * length + upper * upper - lower * lower) / (2 * length);
                float side2 = Math.Max(0, upper * upper - along * along);
                float side = (float)Math.Sqrt(side2);
                if (Directed)
                {
                    // A square-root singularity at extension used to flick the
                    // knee sideways for a single sample. Smooth its last few degrees.
                    float band = .34f * Math.Min(upper, lower);
                    if (side < band && band > .0001f)
                    {
                        float t = side2 / (band * band);
                        side = band * t * (1.5f - .5f * t);
                    }
                }
                // Don't let a very short thigh invert under a floor-length coat.
                along = Math.Min(length * .84f, Math.Max(length * .15f, along));
                if (!f.arched) side = Math.Min(side, Math.Min(upper, lower) * .72f);
                V ik = start + along * u + new V(u.Y, -u.X) * (d * side * f.bend);
                joint = V.Lerp(knee, ik, walking ? 1 : Math.Min(1, crouch + folded + (f.raise > 0 ? concentration : 0)));
            }
            var leg = new Step { Upper = Frame.Link(hip, knee, start, joint), Lower = Frame.Link(knee, ankle, joint, foot), Sole = boot,
                AnkleY = ankle.Y, KneeY = knee.Y, Joint = Math.Min(.033f * height, (ankle.Y - knee.Y) * .26f) };
            leg.Hinge = knee;
            leg.Ankle = ankle;
            if (Directed)
            {
                if (f.arched)
                {
                    leg.Upper = SleeveFrame(hip, knee, start, joint);
                    leg.Lower = SleeveFrame(knee, ankle, joint, foot);
                }
                leg.KneeTurn = 1.68f * Math.Abs(S(.5f * (leg.Lower.Angle - leg.Upper.Angle)));
                leg.AnkleTurn = 2.15f * Math.Abs(S(.5f * (leg.Sole.Angle - leg.Lower.Angle)));
            }
            if (f.arched)
            {
                // The knee of an arthropod can lie above its hip. Blend across
                // the angular bisector of the two illustrated segments.
                V a = hip - knee, b = ankle - knee;
                V axis = b / Math.Max(1, b.Length()) - a / Math.Max(1, a.Length());
                leg.Arch = true;
                leg.Across = axis / Math.Max(.001f, axis.Length());
            }
            steps[i] = leg;
            frames[f.thighIndex] = leg.Upper;
            frames[f.bootIndex] = leg.Lower;
        }

        internal void Set(RigSample s, float spring = 1)
        {
            NextSkin(s.Action);
            physics = spring;
            float t = s.Phase;
            walking = s.Action == RigAction.Walk;
            bool cast = s.Action == RigAction.Attack || s.Action == RigAction.Special;
            // The projectile begins on the first contact sample, including impact hold.
            // Recompute on seek so idle and a subsequent wind-up restore the held cel.
            released = cast && t >= s.Contact;
            bool special = s.Action == RigAction.Special, hit = s.Action == RigAction.Hit, down = s.Action == RigAction.Death;
            seconds = down ? t : s.Seconds;
            float a = t < s.Contact ? t / s.Contact : 1 + (t - s.Contact) / (1 - s.Contact);
            concentration = cast ? Ease(.015f, .60f, a) * (1 - Ease(.60f, 1, a)) : 0;
            thrust = cast ? Ease(.60f, 1, a) * (1 - Ease(1.19f, 2, a)) : 0;
            float snap = cast ? Ease(.76f, 1, a) * (1 - Ease(1, 1.46f, a)) : 0;
            float recovery = cast ? Ease(1.08f, 1.38f, a) * (1 - Ease(1.40f, 1.97f, a)) : 0;
            float pain = hit ? Ease(0, .085f, t) * (1 - Ease(.23f, .81f, t)) -
                .092f * Ease(.48f, .78f, t) * (1 - Ease(.78f, 1, t)) : 0;
            lag = hit ? Ease(.01f, .185f, t) * (1 - Ease(.31f, .94f, t)) : 0;
            float crouch = down ? Ease(0, .29f, t) * (1 - Ease(.32f, .8f, t)) : 0;
            float collapseTime = Ease(.2f, .65f, t);
            folded = down ? collapseTime - .021f * Ease(.65f, .72f, t) * (1 - Ease(.72f, .87f, t)) : 0;
            float drop = down ? Ease(.085f, .70f, t) : 0;
            rest = 1 - drop;
            wave = (walking ? t : seconds / 3.1f) * Tau;
            wind = (walking ? 1 : 0) + .66f * thrust - .25f * concentration + lag * .42f + .45f * crouch;
            float blinkTime = seconds % 8.42f;
            Blink = Math.Max(BlinkAt(blinkTime - 1.02f), Math.Max(BlinkAt(blinkTime - 4.37f), BlinkAt(blinkTime - 4.65f)));
            if (hit) Blink = Math.Max(Blink, Ease(0, .067f, t) * (1 - Ease(.31f, .64f, t)));
            if (down) Blink = Math.Max(Blink, Ease(.09f, .27f, t));

            if (Directed)
                Direct(s, a, cast, special, hit, down, ref snap, ref recovery, ref pain);
            else
            {
                ambient = 1;
                Expression = Blink >= .5f ? FacePose.Blink : FacePose.Rest;
            }
            V pelvisDelta = new V(-d * .036f * height, .081f * height) * crouch;
            if (steps.Length == 0 && skeleton.hovering != 0)
                pelvisDelta.Y += height * skeleton.hovering * S((Directed && cast ? t * Tau : wave) - .41f) * rest;
            if (walking) pelvisDelta += new V(d * S(wave) * .004f, -.0065f * (.5f - .5f * C(2 * wave))) * height;
            float flexion = crouch;
            if (Directed)
            {
                pelvisDelta += Weight(down, cast, hit);
                flexion += U(compress + Math.Abs(impulse) * .76f + Math.Abs(impact) * .67f);
                wind = (walking ? 1 : 0) + .45f * crouch + physics * Acting.flutter *
                    (secondaryWind * .97f - .31f * concentration + .48f * impulse);
            }
            PrepareDeformation(s, ref pelvisDelta, ref flexion);
            float stride = s.Stride > 0 ? Math.Min(s.Stride, RigWalkClock.MaxStrideFraction * height) : skeleton.stride * height;
            for (int i = 0; i < steps.Length; i++) Foot(i, t, stride, pelvisDelta, flexion);
            for (int i = 0; i < frames.Length; i++)
            {
                if (legNumber[i] != 0) continue;
                var j = skeleton.joints[i];
                V joint = new V(j.x, j.y);
                if (j.fixedMount)
                {
                    frames[i] = Frame.Around(joint, joint, 0);
                    continue;
                }
                V at = j.parentIndex < 0 ? joint + pelvisDelta : Socket(j.parentIndex, joint);
                float parentAngle = j.parentIndex < 0 ? 0 : frames[j.parentIndex].Angle * j.inherit;
                float idle = ambient * j.idle * S(seconds * Tau / 3.1f - j.lead) * rest;
                float motion = idle + (walking ? j.walk * C(wave - j.lead) : 0);
                motion += j.prepare * concentration + j.cast * thrust + j.flick * snap + j.recover * recovery;
                if (special) motion += j.specialPrepare * concentration + j.specialCast * thrust;
                motion += j.stagger * L(pain, lag, j.secondary) + j.sink * crouch + j.fall * drop;
                if (Directed) motion += ActJoint(j, i);
                frames[i] = Frame.Around(joint, at, parentAngle + d * motion);
            }
            if (Armed) Aim(s);
            PoseShoulders(s);
            bool settleTogether = down && skeleton.coordinatedFall;
            if (skeleton.pairedIndex >= 0) PoseTwoHands(settleTogether);
            V origin = new V(skeleton.positionX, skeleton.positionY);
            float landing = down ? skeleton.landingRoll * Ease(.45f, .79f, t) : 0;
            collapse = Frame.Around(origin, origin + new V(skeleton.dropX,
                layout.ground - skeleton.positionY - height * .137f) * folded, d * (skeleton.dropAngle * folded + landing));
            // Several creatures use the head as their effect origin. It is still
            // solid anatomy, including during the crouch before a fall.
            bool headContact = down && skeleton.propIndex >= 0 && skeleton.joints[skeleton.propIndex].id == "head";
            if (folded > 0 || settleTogether || headContact)
            {
                // Rotate all solid pieces in the same frame before resolving contacts.
                // No screen-space scaling, skew or squashing of the actor.
                float deepest = float.MinValue;
                foreach (var b in layout.layers)
                {
                    if (b.contactHull == null || b.bowPart == 2 || b.drawnOnly || (b.faces != 0 && (b.faces & (int)Expression) == 0) || (b.flow != 0 && !(settleTogether && (b.role == RigRole.Tail || b.role == RigRole.Wing))) || b.role == RigRole.Lids || b.visibility == 4 || skeleton.joints[b.jointIndex].planted ||
                        (!settleTogether && skeleton.pairedIndex < 0 &&
                         ((b.jointIndex == skeleton.propIndex && b.role != RigRole.Head) ||
                          skeleton.joints[b.jointIndex].keepAboveFloor))) continue;
                    var h = b.contactHull;
                    for (int n = 0; n + 1 < h.Length; n += 2)
                    {
                        V world = Point(b.jointIndex, new V(h[n], h[n + 1]));
                        deepest = Math.Max(deepest, collapse.Apply(world).Y);
                    }
                }
                if (deepest > float.MinValue)
                {
                    float correction = layout.ground - deepest;
                    // A suspended body descends continuously. A held object or long tail
                    // can share the contact plane without snapping the torso up or down.
                    if (settleTogether || headContact)
                        correction *= correction > 0 ? Ease(0, .35f, folded) : Ease(0, .115f, t);
                    collapse.Offset.Y += correction;
                }
            }
            for (int i = 0; i < frames.Length; i++)
                if (!settleTogether && skeleton.joints[i].keepAboveFloor && skeleton.pairedIndex < 0) SettleProp(i);
            if (Armed) StringPose();
            FitHem();
        }

        private void PoseTwoHands(bool settleTogether)
        {
            int anchor = skeleton.propIndex;
            int other = skeleton.pairedIndex;
            int Shoulder(int i) => skeleton.joints[skeleton.joints[i].parentIndex].parentIndex;
            V Pivot(int i) => new V(skeleton.joints[i].x, skeleton.joints[i].y);
            int chest = skeleton.joints[Shoulder(anchor)].parentIndex;
            if (chest < 0) return;
            Frame restFrame = frames[chest], target = frames[anchor];
            if (settleTogether)
            {
                // Authored in the torso frame. The two grasp points remain fixed
                // relative to each other throughout the descent.
                V pivot = .5f * (Pivot(anchor) + Pivot(other));
                float u = 1 - rest;
                V shift = new V(skeleton.settleX, skeleton.settleY) * u;
                target = Frame.Around(pivot, restFrame.Apply(pivot + shift), restFrame.Angle + skeleton.settleTurn * u);
                frames[anchor] = target;
            }
            V middle = .5f * (Pivot(anchor) + Pivot(other));
            V goal = target.Apply(middle), home = restFrame.Apply(middle);
            float delta = target.Angle - restFrame.Angle;
            Frame Candidate(float factor) => Frame.Around(middle, V.Lerp(home, goal, factor), restFrame.Angle + delta * factor);
            bool InReach(Frame q, int h)
            {
                int u = Shoulder(h), e = skeleton.joints[h].parentIndex;
                float length = V.Distance(q.Apply(Pivot(h)), frames[u].Apply(Pivot(u)));
                float a = V.Distance(Pivot(h), Pivot(e)), b = V.Distance(Pivot(e), Pivot(u));
                return length <= a + b + .0001f && length >= Math.Abs(a - b) - .0001f;
            }
            // The chest carries both sockets. Reduce the flourish only as far as
            // necessary for a reachable pose, keeping the authored grip spacing.
            if (!InReach(target, anchor) || !InReach(target, other))
            {
                float lo = 0, hi = 1;
                for (int n = 0; n < 20; n++)
                {
                    float f = (lo + hi) * .5f;
                    var q = Candidate(f);
                    if (InReach(q, anchor) && InReach(q, other)) lo = f;
                    else hi = f;
                }
                frames[anchor] = Candidate(lo);
            }
            FollowProp(anchor);
            FollowProp(other);
        }

        // A second painted hand follows the same rigid graphic. Repose its two
        // sleeve segments from the shoulder, preserving the rest elbow's bend.
        private void FollowProp(int hand)
        {
            int fore = skeleton.joints[hand].parentIndex;
            int upper = skeleton.joints[fore].parentIndex;
            V Pivot(int i) => new V(skeleton.joints[i].x, skeleton.joints[i].y);
            var shoulder = Pivot(upper); var elbow = Pivot(fore); var wrist = Pivot(hand);
            V start = frames[upper].Apply(shoulder);
            V end = frames[skeleton.propIndex].Apply(wrist);
            float a = V.Distance(shoulder, elbow), b = V.Distance(elbow, wrist);
            float length = Math.Max(.01f, V.Distance(start, end));
            V unit = (end - start) / length;
            float reach = Math.Max(.01f, Math.Max(Math.Abs(a - b), Math.Min(a + b, length)));
            float along = (reach * reach + a * a - b * b) / (2 * reach);
            along = Math.Max(-a, Math.Min(a, along));
            float heightAtElbow = (float)Math.Sqrt(Math.Max(0, a * a - along * along));
            V restLine = wrist - shoulder, restArm = elbow - shoulder;
            float side = restLine.X * restArm.Y - restLine.Y * restArm.X >= 0 ? 1 : -1;
            V at = start + unit * along + new V(-unit.Y, unit.X) * (heightAtElbow * side);
            frames[upper] = Frame.Link(shoulder, elbow, start, at);
            frames[fore] = Frame.Link(elbow, wrist, at, end);
            frames[hand] = frames[skeleton.propIndex];
        }

        // A grounded pole and the gripping hand are one rigid transform, never
        // an independent tip clamp. Use the elbow if a rotation alone is insufficient.
        private void SettleProp(int index)
        {
            var wrist = skeleton.joints[index];
            V pivot = new V(wrist.x, wrist.y);
            var frame = frames[index];
            V at = frame.Apply(pivot);
            for (int pass = 0; pass < 2; pass++)
            {
                V centre = collapse.Apply(at);
                float angle = frame.Angle + collapse.Angle;
                float Depth(float change)
                {
                    float c = C(angle + change), s = S(angle + change), result = 0;
                    foreach (var layer in layout.layers)
                    {
                        if (layer.jointIndex != index || layer.contactHull == null || layer.bowPart == 2 || layer.drawnOnly ||
                            (released && layer.releaseOnContact) || (layer.faces != 0 && (layer.faces & (int)Expression) == 0)) continue;
                        var hull = layer.contactHull;
                        for (int j = 0; j < hull.Length; j += 2)
                            result = Math.Max(result, centre.Y + (hull[j] - pivot.X) * s +
                                (hull[j + 1] - pivot.Y) * c - layout.ground);
                    }
                    return result;
                }
                float best = Depth(0);
                if (Directed && layout.id == "EnemyCrucibleRegent" && wrist.parentIndex >= 0 && folded <= 0)
                {
                    // A long, almost vertical attachment has two equally close
                    // rotations at floor contact. Picking between the signs made
                    // the arm pop on either side of that pose. Distribute clearance
                    // continuously between wrist rotation and the elbow instead.
                    if (best > 0)
                    {
                        const float probe = .018f;
                        float gradient = (Depth(probe) - Depth(-probe)) / (2 * probe);
                        float jointScale = .138f * height;
                        float correction = -best * gradient / (gradient * gradient + jointScale * jointScale);
                        float lift = Depth(correction);
                        int parent = wrist.parentIndex;
                        V socket = Pivot(parent), root = frames[parent].Apply(socket);
                        V length = at - root;
                        float shift = length.X * length.Y / (length.X * length.X + .25f * length.LengthSquared() + 1);
                        at += new V(shift, -1) * lift;
                        frames[parent] = SleeveFrame(socket, pivot, root, at);
                        frame = Frame.Around(pivot, at, frame.Angle + correction);
                    }
                    break;
                }
                if (best < .5f) break;
                float delta = 0, limit = .16f + .95f * Ease(.08f, .65f, folded);
                for (int j = 1; j <= 20; j++)
                {
                    float offset = limit * j / 20;
                    float pos = Depth(offset), neg = Depth(-offset);
                    float value = Math.Min(pos, neg);
                    if (value >= best) continue;
                    best = value;
                    delta = pos < neg ? offset : -offset;
                    if (value < .5f) break;
                }
                if (delta != 0 && best < .5f)
                {
                    // Refine to subpixel accuracy, avoiding angular steps in slow playback.
                    float lo = 0, hi = delta;
                    for (int n = 0; n < 8; n++)
                    {
                        float mid = (lo + hi) * .5f;
                        if (Depth(mid) > .25f) lo = mid; else hi = mid;
                    }
                    delta = hi;
                }
                frame = Frame.Around(pivot, at, frame.Angle + delta);
                if (best < .5f || pass != 0 || wrist.parentIndex < 0) break;
                int fore = wrist.parentIndex;
                var elbow = skeleton.joints[fore];
                V ep = new V(elbow.x, elbow.y), worldElbow = frames[fore].Apply(ep);
                V arm = centre - collapse.Apply(worldElbow);
                float rotation = Math.Min(.73f, best / Math.Max(.04f * height, Math.Abs(arm.X)));
                if (arm.X > 0) rotation = -rotation;
                var raised = Frame.Around(ep, worldElbow, frames[fore].Angle + rotation);
                if (collapse.Apply(raised.Apply(pivot)).Y >= centre.Y) break;
                frames[fore] = raised;
                at = raised.Apply(pivot);
                frame = Frame.Around(pivot, at, frame.Angle);
            }
            frames[index] = frame;
        }

        private V Point(int i, V p)
        {
            int leg = legNumber[i];
            if (leg > 0) return AttachLeg(leg - 1, p, steps[leg - 1].UpperPoint(p));
            if (leg < 0) return AttachLeg(-leg - 1, p, steps[-leg - 1].FootPoint(p));
            return Socket(i, p);
        }
        internal V Joint(int i, V point) => skeleton.joints[i].planted ? point : collapse.Apply(Point(i, point));
        internal V Prop(V p) => skeleton.propIndex < 0 ? p : Joint(skeleton.propIndex, p);
        internal V Contact(int n, bool heel)
        {
            var f = skeleton.feet[n];
            return collapse.Apply(steps[n].Sole.Apply(heel ? f.Heel(walking) : f.Ball(walking)));
        }
        internal V Shadow(int n, out float width, out float depth, out float strength)
        {
            if (n >= Supports)
            {
                var patch = skeleton.groundPatches[n - Supports];
                width = patch.width;
                depth = patch.height;
                strength = patch.shade * (patch.persistent ? 1 : 1 - Ease(.05f, .62f, folded));
                return new V(patch.x, patch.y);
            }
            var f = skeleton.feet[n];
            V heel = Contact(n, true), ball = Contact(n, false);
            float liftH = Math.Max(0, f.Heel(walking).Y - heel.Y);
            float liftB = Math.Max(0, f.Ball(walking).Y - ball.Y);
            float lift = Math.Min(liftH, liftB);
            float p = U(.56f + (liftH - liftB) / (height * .058f));
            float air = U(lift / (height * .058f));
            V place = V.Lerp(heel, ball, p);
            place.Y = L(f.Heel(walking).Y, f.Ball(walking).Y, p);
            width = (walking && f.shadowWalkWidth > 0 ? f.shadowWalkWidth : f.shadowWidth) * (1 - .17f * air);
            depth = f.shadowDepth * (1 - .15f * air);
            strength = f.shade * (1 - .70f * air) * (1 - Ease(.18f, .68f, folded));
            return place;
        }
        private V PaintVertex(int i, V p)
        {
            var b = layout.layers[i];
            if ((released && b.releaseOnContact) || (b.faces != 0 && (b.faces & (int)Expression) == 0) ||
                (b.drawnOnly && (released || mount < .76f)) ||
                (b.visibility == 1 && Blink >= .5f) || (b.visibility == 2 && Blink < .5f) ||
                (b.visibility == 3 && walking) || (b.visibility == 4 && !walking))
                return new V(layout.rootX, layout.ground);
            if (Armed)
            {
                if (b.bowPart == 1) p = Bend(p);
                if (b.bowPart == 2) return collapse.Apply(Silk(b, p));
                if (b.bowPart == 3 && mount > 0) return collapse.Apply(Arrow(b, p));
            }
            if (Directed && b.ears) p = Ear(p);
            if (Directed && b.palate) p.Y = b.py + (p.Y - b.py) * (.20f + .80f * U(jaw));
            if (skeleton.joints[b.jointIndex].planted) return p;
            if (walking && b.turns != 0)
            {
                // Restore the projected ellipse after rotation in the wheel plane.
                float ratio = Math.Max(.15f, b.planeRatio);
                V hub = new V(b.px, b.py);
                V v = p - hub;
                float t = d * wave * b.turns, x = v.X / ratio;
                p = hub + new V((x * C(t) - v.Y * S(t)) * ratio, x * S(t) + v.Y * C(t));
            }
            V q = Point(b.jointIndex, p);
            if (b.hingeIndex >= 0)
            {
                // Use one continuous field across the independently painted overlap.
                // This keeps a large cuff or elbow guard from making a second arm.
                var elbow = skeleton.joints[b.hingeIndex];
                float along = (p.X - elbow.x) * b.hingeX + (p.Y - elbow.y) * b.hingeY;
                float mix = Ease(-b.hingeRadius, b.hingeRadius, along);
                q = ShapeSleeve(b, p, q, mix, elbow);
            }
            // The proximal tab is tucked into the sleeve. Only that hidden side
            // follows the forearm; the palm and fingers share the rigid prop frame.
            if (b.wristTab > 0)
            {
                var wrist = skeleton.joints[b.jointIndex];
                if (wrist.parentIndex >= 0)
                {
                    float intoCuff = d * (wrist.x - p.X);
                    float band = b.wristTab + (Directed ? Math.Abs(p.Y - wrist.y) * .8f : 0);
                    q = V.Lerp(q, Point(wrist.parentIndex, p), Ease(0, band, intoCuff));
                }
            }
            if (b.flow != 0)
            {
                V origin = new V(b.px, b.py), axis = new V(b.tipX, b.tipY) - origin;
                float u = U(V.Dot(p - origin, axis) / Math.Max(1, axis.LengthSquared()));
                float gain = b.flow * physics * rest;
                // Three serial bends with delayed response. The last segment
                // continues past the attachment's turnaround, then settles.
                for (int j = 0; j < 3; j++)
                {
                    float start = j * .295f;
                    if (u <= start) continue;
                    float phase = wave - b.delay - j * .64f;
                    float amplitude = walking ? .62f : .34f;
                    float response = wind;
                    if (Directed && strikeTime > 0)
                    {
                        float delayed = strikeTime - (.046f + .062f * j) * (.72f + .22f * b.delay);
                        response += Acting.flutter * (.82f * Window(Acting.snap, 1.056f, 1.07f, 1.35f, delayed) -
                            .38f * Window(1.24f, 1.44f, 1.48f, 1.73f, delayed));
                    }
                    float angle = d * gain * (ambient * (.018f * amplitude * S(phase) + .006f * S(seconds * 2.43f - j * .8f)) +
                        .033f * response * (1 + j * .16f)) * Ease(start, start + .31f, u);
                    V anchor = Point(b.jointIndex, origin + axis * start);
                    V v = q - anchor;
                    q = anchor + new V(v.X * C(angle) - v.Y * S(angle), v.X * S(angle) + v.Y * C(angle));
                }
            }
            q = collapse.Apply(ShapeTrim(b, p, q));
            if (b.role == RigRole.Chain && b.pin > 0)
            {
                // Transport the whole strip between its endpoints. Blending two
                // absolute poses here used to invert the links during a fall.
                V a = new V(b.px, b.py), z = new V(b.tipX, b.tipY);
                V attachment = collapse.Apply(Point(b.jointIndex, a));
                V axis = z - a;
                float t = U(V.Dot(p - a, axis) / Math.Max(1, axis.LengthSquared()));
                V link = z - attachment, across = Unit(new V(-link.Y, link.X));
                float slack = Math.Min(height * .065f, Math.Max(0, axis.Length() - link.Length()) * .21f);
                q = SleeveFrame(a, z, attachment, z).Apply(p) + across * (4 * t * (1 - t) * slack);
            }
            if (folded > 0 && b.flow != 0)
            {
                float edge = layout.ground - height * .056f;
                if (q.Y > edge)
                {
                    float k = (q.Y - edge) / (height * .056f);
                    // Preserve the value and first derivative at two band widths.
                    // A long cloak otherwise collapses several rows onto one
                    // floating-point coordinate late in a rolling landing.
                    float gap = k <= 2 ? (float)Math.Exp(-k) : .13533528f / (k - 1);
                    q.Y = L(q.Y, edge + height * .056f * (1 - gap), Ease(0, .16f, folded));
                    q.X -= d * height * .014f * Math.Max(0, k - 1) * folded;
                }
            }
            return Drape(i, q);
        }
    }
}
