using System;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RegisteredPose
    {
        // Coordinates are in the painted rest frame. Shared layout data is immutable.
        private enum Form { Rigid, Upright, Runner, Wing, Coil, Multiple }
        private Form form;
        private int pelvis, spine, neck, nearShoulder, farShoulder, mane;
        private float chestY, beltY, axisX, trunkWidth, frontX, hindX, yoke;
        private float chestRise, breadth, ribShift, pelvisMix, clothTrail, breath;
        private float stretchBack, rollBack, archBack, weightBack, waveBack, wavePhase;
        private float jointTurn, liftArm, relaxArm, strength;
        private bool fourFeet, braceForefeet, archer, opposite, plate, wolf;
        private bool seaSleeve, tunicSleeve, stitchElbow, stitchCollar, shortCap;
        private int IndexOfJoint(string name)
        {
            for (int i = 0; i < skeleton.joints.Length; ++i)
                if (skeleton.joints[i].id == name) return i;
            return -1;
        }

        private void BindDeformation()
        {
            pelvis = IndexOfJoint("hips");
            spine = IndexOfJoint("chest");
            if (spine < 0) spine = IndexOfJoint("torso");
            neck = IndexOfJoint("neck");
            if (neck < 0) neck = IndexOfJoint("head");
            nearShoulder = IndexOfJoint("upper_l");
            farShoulder = IndexOfJoint("upper_r");
            if (nearShoulder < 0) nearShoulder = IndexOfJoint("left_upper");
            if (farShoulder < 0) farShoulder = IndexOfJoint("right_upper");
            mane = IndexOfJoint("mane");
            if (!Directed || spine < 0 || pelvis < 0 || skeleton.joints[spine].parentIndex != pelvis) return;

            // Hard shells, wheels, carried coffins and clockwork chassis keep their silhouette.
            if (layout.template == "machine" || layout.id == "EnemyPallbearer" ||
                layout.id == "EnemySignalBeacon" || layout.id == "EnemyWeepingGargoyle" ||
                layout.id == "EnemyEpitaphGargoyle" || layout.id == "EnemyBogieHound" ||
                layout.id == "EnemyLuggageCrane" || layout.id == "EnemyWeldFirefly" ||
                layout.id == "EnemyPostmaster") return;

            plate = layout.template == "armor" || layout.template == "heavy" ||
                layout.template == "colossus" || layout.id == "IntelligenceOfficer";
            fourFeet = steps.Length == 4 && (layout.template == "beast" || layout.template == "rider");
            wolf = layout.id == "EnemyRedEyeWolf";
            seaSleeve = layout.id == "DeepSeaWhisper";
            tunicSleeve = layout.id == "Apocalypse";
            stitchElbow = seaSleeve || layout.id == "RadiantMixer";
            shortCap = tunicSleeve || layout.id == "EnemyDeckSailor";
            stitchCollar = shortCap || layout.id == "AbyssKeeper" || layout.id == "RadiantMixer";
            bool shoulders = nearShoulder >= 0 && farShoulder >= 0;
            if (fourFeet) form = Form.Runner;
            else if (shoulders) form = Form.Upright;
            else if (layout.template == "serpent") form = Form.Coil;
            else if (layout.template == "wing") form = Form.Wing;
            else if (layout.template == "spider") form = Form.Multiple;
            else form = Form.Upright;
            archer = shoulders && Armed && !Bow.mechanical && layout.template == "bow" && neck >= 0;
            opposite = archer && skeleton.joints[skeleton.joints[Bow.drawIndex].parentIndex].parentIndex == farShoulder;
            axisX = Pivot(spine).X;
            beltY = Pivot(spine).Y;
            float headY = neck >= 0 ? Pivot(neck).Y : beltY - height * .31f;
            if (shoulders)
            {
                var left = Pivot(nearShoulder);
                var right = Pivot(farShoulder);
                chestY = .5f * (left.Y + right.Y);
                yoke = Math.Max(left.Y, right.Y);
                trunkWidth = Math.Max(.11f * height, Math.Abs(right.X - left.X));
            }
            else
            {
                chestY = headY + .072f * height;
                trunkWidth = .30f * height;
            }
            // Some tall enemies have their pivot at the base of a long overcoat.
            beltY = Math.Max(chestY + height * .135f, Math.Min(beltY, Pivot(pelvis).Y + height * .025f));
            frontX = axisX + .22f * d * height;
            hindX = axisX - .30f * d * height;
            if (fourFeet)
            {
                float l = float.MaxValue, r = float.MinValue;
                foreach (var f in skeleton.feet) { l = Math.Min(l, f.hx); r = Math.Max(r, f.hx); }
                if (r - l > height * .12f) { frontX = d < 0 ? l : r; hindX = d < 0 ? r : l; }
            }
            if (form == Form.Coil)
            {
                foreach (var layer in layout.layers)
                {
                    if (layer.jointIndex != spine || layer.role != RigRole.Body) continue;
                    frontX = layer.x + (d > 0 ? .85f : .15f) * layer.w;
                    hindX = layer.x + (d > 0 ? .15f : .85f) * layer.w;
                }
            }
        }

        private void PrepareDeformation(RigSample s, ref V delta, ref float flexion)
        {
            braceForefeet = false;
            if (form == Form.Rigid) return;
            bool special = s.Action == RigAction.Special;
            bool active = s.Action == RigAction.Attack || special;
            bool down = s.Action == RigAction.Death;
            // All motion is sampled from the owner's time. No advancing spring or global clock.
            float envelope = down ? 1 - Ease(.055f, .21f, s.Phase) : 1;
            float gait = walking ? S(wave) : 0;
            float strideBeat = walking ? S(2 * wave) : 0;
            breath = s.Action == RigAction.Idle ? .5f * (1 - C(wave)) : 0;
            float windup = active ? concentration : 0;
            float extension = active ? thrust : 0;
            float anticipation = active ? compress : 0;
            float hurt = s.Action == RigAction.Hit ? impact : 0;
            float follow = active ? secondaryWind : 0;
            float intensity = U(.61f * windup + extension + .42f * anticipation + Math.Abs(hurt));
            float pulse = Acting.breath * breath;
            float live = active ? Window(.02f, .385f, 1.60f, 1.98f, strikeTime) : 0;
            liftArm = archer && active ? Window(.22f, .82f, 1.04f, 1.76f, strikeTime) : 0;
            relaxArm = archer && active ? Window(1f, 1.14f, 1.17f, 1.52f, strikeTime) : 0;
            jointTurn = archer && active ? Window(.37f, .65f, 1.54f, 1.86f, strikeTime) : 0;
            strength = envelope * (plate ? .53f : 1f);
            // A breathing chest expands just above the belt. Lower clothing follows the
            // pelvis, so a long robe cannot become a lever attached to the neck.
            chestRise = height * strength * (-.52f * pulse + .0018f * strideBeat
                + .0075f * anticipation - .007f * extension + .006f * hurt - .0085f * liftArm);
            breadth = strength * (.0065f * breath + .024f * anticipation - .018f * extension +
                .036f * hurt + .005f * gait + .044f * liftArm);
            ribShift = height * d * strength * (.0032f * gait - .005f * windup + .006f * extension
                - .009f * hurt + .0022f * follow - .009f * liftArm);
            pelvisMix = strength * (.27f + .44f * intensity + (walking ? .22f : 0) + .17f * live);
            clothTrail = height * d * strength * (.008f * gait + .010f * windup - .013f * extension +
                .008f * hurt + .003f * follow);
            // Staggered paws share the ground. A howl uncoils the upper spine while
            // all four contacts keep their original depths.
            if (fourFeet)
            {
                braceForefeet = wolf && special;
                float reach = wolf ? .56f : .70f;
                if (active)
                {
                    delta.X *= braceForefeet ? .115f : reach;
                    delta.Y *= braceForefeet ? .40f : .67f;
                    flexion *= braceForefeet ? .43f : .67f;
                }
                else if (hurt != 0) { delta.X *= .73f; flexion *= .79f; }
            }
            float waveSize = form == Form.Coil ? .012f : .0038f;
            float load = extension - .61f * anticipation;
            stretchBack = height * d * strength * ((braceForefeet ? .006f : .028f) * load - .009f * hurt);
            rollBack = height * strength * ((braceForefeet ? -.038f : -.009f) * load +
                .0042f * gait + .009f * hurt - .66f * pulse);
            archBack = height * strength * (.013f * anticipation - .0072f * extension - .0022f * strideBeat - .004f * breath);
            waveBack = height * waveSize * strength * (walking ? 1 : .34f * breath + .65f * intensity);
            wavePhase = active ? strikeTime * 4.1f : walking ? wave : 3.4f * (breath + hurt);
            weightBack = envelope * (.15f + .78f * live + (walking ? .26f : 0) + .48f * Math.Abs(hurt));
        }

        private V Socket(int joint, V p)
        {
            if (form == Form.Rigid) return frames[joint].Apply(p);
            if (joint == spine) return DeformTrunk(p);
            if (joint == mane && fourFeet) return ManePoint(p, frames[joint].Apply(p));
            return frames[joint].Apply(p);
        }

        private V DeformTrunk(V p)
        {
            V q = frames[spine].Apply(p);
            if (form != Form.Upright) return LongAxis(p, q);
            float t = (p.Y - chestY) / (beltY - chestY);
            float upper = 1 - Ease(.10f, 1f, t);
            float ribs = Ease(-.37f, .17f, t) * (1 - Ease(.30f, .98f, t));
            float x = Math.Max(-.75f, Math.Min(.75f, (p.X - axisX) / trunkWidth));
            float hem = Ease(.01f * height, .43f * height, p.Y - beltY);
            float twist = d * liftArm * height;
            float dx = upper * ribShift + ribs * (breadth * x * trunkWidth + .004f * twist)
                + clothTrail * hem;
            float dy = chestRise * (.56f * upper + .65f * ribs) + x * ribs * (.32f * ribShift + .009f * twist);
            // Blend transforms in model coordinates, before stage projection and falling.
            float tether = pelvisMix * Ease(.20f, 1.12f, t);
            V result = V.Lerp(q, frames[pelvis].Apply(p), tether) + new V(dx, dy);
            // The two-hand reach solver assumes a rigid shoulder line. Keep both
            // sockets in the same frame and take the twist below that line.
            if (skeleton.pairedIndex >= 0)
                result = V.Lerp(q, result, Ease(0, .062f * height, p.Y - yoke));
            return result;
        }

        private V LongAxis(V p, V q)
        {
            float part = U((p.X - frontX) / (hindX - frontX));
            float hind = Ease(0, 1, part);
            float high = 1 - Ease(-.14f * height, .19f * height, p.Y - Pivot(pelvis).Y);
            float centre = 4f * part * (1 - part);
            float dx = stretchBack * (1 - 1.55f * hind);
            float dy = (1 - hind) * rollBack + centre * archBack * (high * 1.64f - .62f)
                + centre * waveBack * S(wavePhase - part * 4.4f);
            float restraint = weightBack * hind * .84f;
            if (form == Form.Multiple || form == Form.Wing)
            {
                dx *= .36f;
                dy *= .53f;
                restraint *= .35f;
            }
            return V.Lerp(q, frames[pelvis].Apply(p), restraint) + new V(dx, dy);
        }

        private V ManePoint(V p, V q)
        {
            // Keep the fringe dynamic. Its root belongs to the back rather than the skull.
            float along = U((p.X - frontX) / (hindX - frontX));
            return V.Lerp(q, DeformTrunk(p), (.14f + .83f * Ease(0, .83f, along)) * weightBack);
        }

        // The wolf was painted with a rounded, hidden continuation of the chest.
        // Raising the head uncovers it at the mouth. Constrain ONLY this drawing,
        // in the moving neck frame. The skull, jaw, antlers, paws, anchors and
        // shoulder origins must keep their solved positions.
        private V TuckChest(V q)
        {
            Frame headFrame = frames[neck];
            V hinge = headFrame.Apply(Pivot(neck));
            V inward = -d * headFrame.X;
            float beyond = -V.Dot(q - hinge, inward) - .0012f * height;
            if (beyond <= 0) return q;
            V slide = V.Lerp(-d * frames[spine].X, inward, .47f);
            float gain = .82f / Math.Max(.5f, V.Dot(slide, inward));
            return q + slide * (beyond * gain);
        }

        private V AttachLeg(int n, V p, V q)
        {
            if (form == Form.Rigid || form == Form.Upright) return q;
            var spec = skeleton.feet[n];
            if (spec.arched || spec.ky <= spec.hy + .045f * height) return q;
            float lane = Math.Min(spec.ky + height * .045f, spec.ay - height * .04f);
            if (p.Y >= lane) return q;
            float w = 1 - Ease(spec.hy + .012f * height, lane, p.Y);
            return V.Lerp(q, DeformTrunk(p), w * weightBack);
        }
    }
}
