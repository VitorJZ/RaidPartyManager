// Offline project audit. Compiles with the exact presentation solver and
// has no UnityEngine, UnityEditor, project package or network dependencies.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using RaidPartyManager.Presentation;

internal static class Rig2DCheck
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };

    private sealed class Entry
    {
        public string id { get; set; } = "";
        public string layout { get; set; } = "";
        public bool enemy { get; set; }
        public int profession { get; set; }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    // Mirrors the visual clock in BattleSpriteView. These samples do not advance a battle.
    private static IEnumerable<RigSample> Samples(Entry entry, RigLayout rig)
    {
        float duration = entry.profession switch { 0 => .78f, 1 => .85f, 2 => .83f, _ => .88f };
        float contact = entry.profession == 2 ? (entry.enemy ? .34f : .54f) : .42f;
        const float hold = .05f;
        foreach (RigAction action in Enum.GetValues<RigAction>())
        {
            bool strike = action == RigAction.Attack || action == RigAction.Special;
            int count = action == RigAction.Walk ? 240 : action == RigAction.Idle ? 187 : 100;
            for (int i = 0; i < count; i++)
            {
                float phase = (float)i / (action == RigAction.Walk ? count : count - 1);
                float time = action switch {
                    RigAction.Walk => phase * rig.walkPeriod,
                    RigAction.Hit => phase * .40f,
                    RigAction.Death => phase,
                    RigAction.Idle => phase * 3.10f,
                    _ => phase * duration * 1.65f
                };
                if (strike)
                {
                    float t = duration * phase;
                    if (t >= contact)
                    {
                        float rest = duration - contact;
                        t = contact + Math.Max(0, t - contact - hold) * rest / (rest - hold);
                    }
                    phase = t / duration;
                }
                yield return new RigSample(action, phase, time, contact / duration);
            }
            if (!strike) continue;
            // Contact and hit stop are inclusive. A subsequent seek must restore the held layer.
            foreach (float x in new[] { contact - .0001f, contact, contact, duration, 0 })
                yield return new RigSample(action, x / duration, x * 1.65f, contact / duration);
        }
    }

    // Check a repeated hold at two different clock readings, and seek backwards.
    // This catches accidental dependence on frame rate or on a previous play.
    private static void CheckPerformance(RigLayout rig, RigGrid grid, RigMotion motion)
    {
        var profile = rig.skeleton.acting;
        if (profile == null || profile.version == 0) return;
        var pose = motion.Complete;
        var spec = rig.skeleton.bow;
        var faces = rig.layers.Where(l => l.faces != 0).ToArray();
        var state = new HashSet<FacePose>();
        void At(RigAction action, float phase, float seconds = 0)
        {
            motion.Set(new RigSample(action, phase, seconds, .5f));
            state.Add(pose.Expression);
            foreach (var l in faces)
            {
                var a = motion.Skin(l.order, new Vector2(l.x, l.y));
                var b = motion.Skin(l.order, new Vector2(l.x + l.w, l.y + l.h));
                bool active = (l.faces & (int)pose.Expression) != 0;
                Check((Vector2.DistanceSquared(a, b) > .001f) == active, "face visibility " + l.file);
            }
        }
        Vector2[] Mesh()
        {
            var p = new Vector2[grid.Rest.Length];
            for (int i = 0; i < p.Length; i++) p[i] = motion.Skin(grid.Layer[i], grid.Rest[i]);
            return p;
        }
        At(RigAction.Idle, 0);
        float rest = pose.JawOpen;
        At(RigAction.Idle, .35f, 1.075f);
        Check(pose.Expression == FacePose.Blink, "idle blink");
        At(RigAction.Hit, .21f);
        Check(pose.Expression == FacePose.Flinch, "pain");
        At(RigAction.Death, 1, 3);
        Check(pose.Expression == FacePose.Fallen, "death");
        foreach (var act in new[] { RigAction.Attack, RigAction.Special })
        {
            At(act, .15f);
            At(act, .45f);
            if (!string.IsNullOrEmpty(profile.jaw))
                Check(pose.JawOpen > rest + .5f, "jaw did not open");
            At(act, .5f, .62f);
            var fixedPose = Mesh();
            At(act, .5f, .72f);
            var held = Mesh();
            for (int i = 0; i < held.Length; ++i)
                Check(Vector2.DistanceSquared(fixedPose[i], held[i]) < .000001f, "motion during held key");
            At(act, 1);
            At(act, .5f, .62f);
            Check(Mesh().SequenceEqual(fixedPose), "non-deterministic seek");
        }
        Check(state.Count == 6, "incomplete expression timeline");
        if (spec == null || string.IsNullOrEmpty(spec.draw)) return;
        var limb = rig.layers.Single(l => l.bowPart == 1);
        var thread = rig.layers.Single(l => l.bowPart == 2);
        var arrow = rig.layers.SingleOrDefault(l => l.bowPart == 3);
        float Depth()
        {
            Vector2 axis = Vector2.Normalize(pose.Bottom - pose.Top);
            return Math.Abs(Vector2.Dot(pose.Nock - pose.Top, new Vector2(axis.Y, -axis.X)));
        }
        int turns = 0, previous = 0;
        float maxDraw = 0;
        for (int i = 0; i <= 240; i++)
        {
            At(RigAction.Attack, i / 240f, i / 144f);
            Vector2 Silk(float t) => motion.Skin(thread.order,
                new Vector2(thread.x + thread.w * .5f, thread.y + thread.h * t));
            Check(Vector2.Distance(Silk(0), motion.Skin(limb.order, spec.Upper)) < .01f &&
                  Vector2.Distance(Silk(1), motion.Skin(limb.order, spec.Lower)) < .01f &&
                  Vector2.Distance(Silk(.5f), pose.Nock) < .01f, "cord endpoints");
            if (i == 0 || i == 240 || i == 120) Check(Depth() < .01f, "cord at rest");
            if (i >= 102 && i <= 112)
            {
                Check(Vector2.Distance(pose.Nock, pose.Joint(spec.drawIndex, spec.Pinch)) < .01f, "nock hand");
                if (arrow != null)
                    Check(Vector2.Distance(pose.Nock, motion.Skin(arrow.order, spec.Tail)) < .02f, "arrow registration");
                maxDraw = Math.Max(maxDraw, Depth());
            }
            if (i <= 120 || Math.Abs(pose.Ring) < .001f) continue;
            int sign = Math.Sign(pose.Ring);
            if (previous != 0 && sign != previous) turns++;
            previous = sign;
        }
        Check(turns >= 4 && turns <= 6 && maxDraw > rig.span * (spec.mechanical ? .012f : .055f),
            "insufficient draw or rebound");
    }

    private static void CheckLayerOrder(RigLayout rig, RigGrid grid)
    {
        // An alternate order may only permute intact layer ranges. In particular
        // two users of the same atlas can be standing and falling simultaneously.
        var initial = (ushort[])grid.Indices.Clone();
        var fallen = RigDepth.Fallen(rig, grid);
        Check(initial.SequenceEqual(grid.Indices), "fall order mutated the shared rest grid");
        Check(fallen.Length == initial.Length, "fall order lost indices");
        var offsets = new int[rig.layers.Length];
        var order = new int[rig.layers.Length];
        Array.Fill(order, -1);
        int n = 0;
        foreach (var layer in rig.layers)
        {
            offsets[layer.order] = n;
            n += layer.cols * layer.rows * 6;
        }
        for (int i = 0, rank = 0; i < fallen.Length; ++rank)
        {
            int key = grid.Layer[fallen[i]];
            var layer = rig.layers[key];
            int count = layer.cols * layer.rows * 6;
            Check(order[key] < 0 && i + count <= fallen.Length, "repeat or split layer");
            order[key] = rank;
            for (int j = 0; j < count; ++j)
                Check(fallen[i+j] == initial[offsets[key]+j], "layer geometry changed with depth");
            i += count;
        }
        Check(order.All(i => i >= 0), "missing layer");
        foreach (RigAction action in Enum.GetValues(typeof(RigAction)))
        {
            Check(!RigDepth.Falling(new RigSample(action, 0, 0)), "order changed on first sample");
            Check(RigDepth.Falling(new RigSample(action, 1, 1)) == (action == RigAction.Death),
                "alternate order leaked outside fall");
        }
        var sk = rig.skeleton;
        if (sk.pairedIndex >= 0) Check(fallen == grid.Indices, "split paired prop");
        if (rig.template != "bow" || sk.bow == null || sk.bow.mechanical) return;
        int Rank(string file) => order[Array.FindIndex(rig.layers, v => v.file == file)];
        int torso = Rank("torso");
        bool nearGrip = rig.id == "WhiteFeatherArcher";
        int grip = sk.propIndex, other = sk.bow.drawIndex;
        foreach (var l in rig.layers)
            if (l.jointIndex == grip || l.jointIndex == other)
                Check((order[l.order] > torso) == (l.jointIndex == grip ? nearGrip : !nearGrip),
                    "hand is on the wrong side of the torso: " + l.file);
        int bow = order[Array.FindIndex(rig.layers, v => v.bowPart == 1)];
        Check(Rank("string") < bow && Rank("base" + sk.propJoint) < bow && bow < Rank(sk.propJoint),
            "palm, string and fingers do not straddle the grip");
    }

    private static object Verify(Entry entry)
    {
        string raw = File.ReadAllText(entry.layout);
        RigLayout Parse() => JsonSerializer.Deserialize<RigLayout>(raw, Json);
        RigLayout rig = Parse();
        Check(rig != null && rig.schema == 2 && rig.Bind(entry.id), "invalid schema or hierarchy");
        Check(!Parse().Bind("unknown/" + entry.id), "ID guard");
        var broken = Parse();
        broken.skeleton.joints[0].parent = broken.skeleton.joints[0].id;
        Check(!broken.Bind(entry.id), "cyclic parent");
        broken = Parse();
        broken.layers[0].atlasX = broken.atlasWidth;
        Check(!broken.Bind(entry.id), "out-of-range UV");
        broken = Parse();
        broken.layers[0].joint = "missing joint";
        Check(!broken.Bind(entry.id), "unbound layer");

        var grid = new RigGrid(rig);
        CheckLayerOrder(rig, grid);
        Check(grid.Indices.Length % 3 == 0 && grid.Indices.All(i => i < grid.Rest.Length), "invalid indices");
        Check(grid.UV.All(v => v.X >= 0 && v.X <= 1 && v.Y >= 0 && v.Y <= 1), "invalid UV");
        var motion = new RigMotion(rig);
        var pose = motion.Complete;
        CheckPerformance(rig, grid, motion);
        var data = rig.skeleton;
        var joints = data.joints;
        Vector2 Pivot(int j) => new(joints[j].x, joints[j].y);
        Vector2 Joint(int j) => pose.Joint(j, Pivot(j));
        int frames = 0, hidden = 0;
        var actions = new HashSet<RigAction>();
        float plant = 0, support = 0, grip = 0, length = 0, menu = 0;
        float minAreaRatio = float.MaxValue, localBend = 0;
        long triangles = 0;
        var painted = new Vector2[grid.Rest.Length];
        bool standingHowl = rig.id == "EnemyRedEyeWolf";
        int skull = standingHowl ? Array.FindIndex(joints, j => j.id == "head") : -1;
        float chestClearance = float.MaxValue;
        var releases = rig.layers.Where(l => l.releaseOnContact).ToArray();
        bool rigid = rig.layers.Any(l => l.jointIndex == data.propIndex &&
            l.bone is "Weapon" or "Bow" or "Shield" or "Orb");
        var handle = new Vector2(data.gripX, data.gripY);
        var endpoint = new Vector2(data.emitterX, data.emitterY);
        foreach (var sample in Samples(entry, rig))
        {
            motion.Set(sample);
            frames++;
            actions.Add(sample.Action);
            bool walk = sample.Action == RigAction.Walk;
            bool strike = sample.Action is RigAction.Attack or RigAction.Special;
            float nearest = float.MaxValue;
            for (int j = 0; j < pose.Supports; ++j)
            {
                var spec = data.feet[j];
                var heel = pose.Contact(j, true);
                var toe = pose.Contact(j, false);
                var h = spec.Heel(walk);
                var t = spec.Ball(walk);
                nearest = Math.Min(nearest, Math.Min(h.Y - heel.Y, t.Y - toe.Y));
                if (!walk && sample.Action != RigAction.Death &&
                    (!(strike && spec.raise > 0) || (standingHowl &&
                        (sample.Action == RigAction.Special || spec.phase == 0))))
                    plant = Math.Max(plant, Math.Max(Vector2.Distance(h, heel), Vector2.Distance(t, toe)));
            }
            if (walk && pose.Supports > 0) support = Math.Max(support, Math.Abs(nearest));
            for (int j = 0; j < pose.ShadowCount; ++j)
            {
                var pt = pose.Shadow(j, out float w, out float h, out float opacity);
                Check(w > 0 && h > 0 && opacity >= 0 && opacity <= 1.001f &&
                    float.IsFinite(pt.X) && float.IsFinite(pt.Y), "invalid ground contact");
            }
            if (rigid)
                length = Math.Max(length, Math.Abs(Vector2.Distance(pose.Prop(handle), pose.Prop(endpoint))
                    - Vector2.Distance(handle, endpoint)));
            if (data.pairedIndex >= 0)
            {
                foreach (int hand in new[] { data.propIndex, data.pairedIndex })
                {
                    grip = Math.Max(grip, Vector2.Distance(Joint(hand), pose.Prop(Pivot(hand))));
                    int elbow = joints[hand].parentIndex;
                    int shoulder = joints[elbow].parentIndex;
                    foreach (var (i,j) in new[] { (shoulder, elbow), (elbow, hand) })
                        Check(Math.Abs(Vector2.Distance(Joint(i), Joint(j)) -
                            Vector2.Distance(Pivot(i), Pivot(j))) < .05f, "arm length change");
                }
            }
            foreach (var l in releases)
            {
                bool released = strike && sample.Phase >= sample.Contact;
                var p = motion.Skin(l.order, new Vector2(l.x, l.y));
                var q = motion.Skin(l.order, new Vector2(l.x + l.w, l.y + l.h));
                Check((Vector2.Distance(p, q) < .01f) == released, "held-item visibility");
                if (released) ++hidden;
            }
            for (int i = 0; i < grid.Rest.Length; ++i)
            {
                var p = painted[i] = motion.Skin(grid.Layer[i], grid.Rest[i]);
                Check(float.IsFinite(p.X) && float.IsFinite(p.Y) &&
                    Math.Abs(p.X) < 4 * rig.width && Math.Abs(p.Y) < 4 * rig.height, "bad vertex");
            }
            int first = 0, cell = 0;
            foreach (var l in rig.layers)
            {
                int stride = l.cols + 1, count = stride * (l.rows + 1);
                int last = cell + l.cols * l.rows * 6;
                // Intentional expression, step and release masks collapse every
                // vertex to the same point. Partial collapses are not valid masks.
                if (painted[first] == painted[first + count - 1])
                {
                    for (int n = first+1; n < first+count; ++n)
                        Check(painted[n] == painted[first], "partial collapse");
                }
                else
                {
                    if (standingHowl && l.file == "body")
                    {
                        // Test the whole support polygon in head coordinates. Its
                        // leading edge must stay behind the jaw even when tilted.
                        Vector2 hinge = Joint(skull);
                        Vector2 back = Vector2.Normalize(
                            pose.Joint(skull, Pivot(skull) + Vector2.UnitX * 64) - hinge);
                        for (int n = first; n < first+count; ++n)
                            chestClearance = Math.Min(chestClearance,
                                Vector2.Dot(painted[n]-hinge,back) + .085f * rig.span);
                    }
                    float rest = l.w * (float)l.h / (l.cols * l.rows);
                    for (int i=cell; i<last; i+=3)
                    {
                        Vector2 a=painted[grid.Indices[i]], u=painted[grid.Indices[i+1]]-a, v=painted[grid.Indices[i+2]]-a;
                        float area = (u.X * v.Y - u.Y * v.X) / rest;
                        if (!(area > .0001f))
                            throw new InvalidDataException($"{l.file} {sample.Action} phase {sample.Phase} surface {i/3}: {area}");
                        minAreaRatio = Math.Min(minAreaRatio, area);
                        triangles++;
                    }
                    if (l.file is "body" or "torso" or "vest")
                        for (int n=first+stride; n<first+count-stride; ++n)
                            localBend = Math.Max(localBend, Vector2.Distance(painted[n], .5f*(painted[n-stride]+painted[n+stride])));
                }
                first += count;
                cell = last;
            }
            if (standingHowl && sample.Action == RigAction.Special)
                Check(Math.Abs(Joint(0).X - Pivot(0).X) < .03f*rig.span, "pelvis left the braced stance");
            if (rig.template == "bow" && strike && sample.Phase/sample.Contact is >= .82f and <= .97f)
            {
                int wrist = data.bow.drawIndex;
                int elbow = joints[wrist].parentIndex;
                int arm = joints[elbow].parentIndex;
                Check(Joint(elbow).Y < Joint(arm).Y + .045f*rig.span, "elbow dropped through the chest");
                Check(Vector2.Distance(Joint(wrist),Joint(elbow)) <= 1.03f*Vector2.Distance(Pivot(wrist),Pivot(elbow)), "forearm stretch");
            }
        }
        if (!entry.enemy && pose.Supports > 0)
        {
            foreach (float displayHeight in new[] { 82f, 156f, 380f })
            {
                var clock = new RigWalkClock();
                float pixels = displayHeight * rig.unitsPerPixel / rig.cellHeight;
                const float speed = 1080f * .046f * .70f;
                var prior = new float[pose.Supports];
                var last = new float[pose.Supports];
                for (int i = 0; i <= 360; ++i)
                {
                    var sample = clock.Sample(rig, i / 120d, pixels, speed);
                    motion.Set(sample);
                    for (int j = 0; j < pose.Supports; ++j)
                    {
                        float phase = (sample.Phase + data.feet[j].phase) % 1;
                        float centre = (pose.Contact(j, true).X + pose.Contact(j, false).X) * pixels * .5f;
                        if (i > 0 && phase < .58f && phase >= last[j])
                            menu = Math.Max(menu, Math.Abs(centre - prior[j] + speed / 120));
                        prior[j] = centre;
                        last[j] = phase;
                    }
                    if (i == 360)
                        Check(clock.Sample(rig, 3, pixels / 2, speed).Phase == sample.Phase, "resize reset");
                }
            }
        }
        Check(plant < .01f && support < .01f && grip < .01f && length < .01f &&
            menu < .002f && actions.Count == 6, "pose tolerance or incomplete actions");
        if (standingHowl) Check(chestClearance > 0 && chestClearance < float.MaxValue, "chest in front of the jaw");
        if (!entry.enemy || standingHowl)
            Check(localBend > .01f, "missing local torso deformation");
        return new { entry.id, frames, hidden, vertices = grid.Rest.Length, layers = rig.layers.Length,
            plant, support, grip, length, menu, minAreaRatio, triangles, localBend };
    }

    public static int Main(string[] args)
    {
        var roster = JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(args[0]), Json);
        var report = new List<object>();
        foreach (var entry in roster)
        {
            try { report.Add(Verify(entry)); }
            catch (Exception e)
            {
                Console.Error.WriteLine(entry.id + ": " + e.Message);
                return 1;
            }
        }
        File.WriteAllText(args[1], JsonSerializer.Serialize(report, Json));
        Console.WriteLine($"Checked {report.Count} rigs, six actions each.");
        return 0;
    }
}
