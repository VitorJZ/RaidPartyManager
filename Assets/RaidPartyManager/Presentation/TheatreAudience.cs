using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Audience figures share the chair geometry and the existing four-frame walk cycle.
    [DefaultExecutionOrder(250)]
    internal sealed class TheatreAudience : MonoBehaviour
    {
        private sealed class Patron
        {
            internal Transform Seat, Figure;
            internal MeshRenderer Ink;
            internal Texture2D Sheet;
            internal int Voice;
            internal int LastFrame = -1;
        }

        private static TheatreAudience active;
        // Physical neighbours run left to right. Save slots 2 and 5 formerly sat in the second row.
        internal static readonly (int Number, int SaveSlot)[] FrontSeats =
        {
            (-4, 2), (-3, 0), (-2, 1), (-1, 3),
            (1, 4), (2, 6), (3, 7), (4, 5)
        };
        private readonly Patron[] people = new Patron[FrontSeats.Length];
        private readonly double[] lastTopic = new double[Enum.GetValues(typeof(AudienceTopic)).Length];
        private readonly System.Random random = new();
        private MaterialPropertyBlock ink;
        private Material paper;
        private Camera eye;
        private VisualElement panel, bubble, tail;
        private Label caption, line;
        private AudienceTopic? pending;
        private AudienceTopic current;
        private AudienceBattleHighlights battleHighlights;
        private AudienceHighlight? pendingHighlight, currentHighlight;
        private (AudienceDecision Tone, string Action, AudienceMoment Moment, double At)? nextDecision;
        private double lastDecisionAt;
        private AudienceDecision? decision;
        private AudienceMoment moment;
        private double hiddenSince = -1;
        private string pendingSubject, subject;
        private sealed class HumanPatron
        {
            internal Patron Figure;
            internal int Seat = -1;
            internal float From, To;
            internal double Started;
            internal bool Walking;
        }

        private readonly Dictionary<ImmersiveRoom.Guest, HumanPatron> humanCast = new();
        private readonly List<ImmersiveRoom.Guest> finishedWalks = new();
        private bool quietAudience;
        private readonly HashSet<string> awardCast = new();

        internal void CallWinners(IEnumerable<AudienceContest.Viewer> winners)
        {
            awardCast.Clear();
            foreach (var winner in winners) awardCast.Add(winner.Identity);
        }
        private enum Exchange { Quiet, Comment, Reply, Farewell, Argument, Leaving, Arriving }
        private Exchange exchange;
        private int speaker = -1, first, neighbour, priority, reason, previousSpeaker = -1;
        private bool matchedPair;
        private double nextDeparture, walkStart, lastDiscussionEnd;
        private AdventureRun run;
        private string[] occupants;
        private const float AisleSpeed = 2.35f;
        // The chair mesh extends to z = .475 on the stage side of its backrest.
        private const float AisleDepth = .55f;
        private float exitX;
        private int sortingOrder;
        private AudienceVoice Voice(int seat) => AudienceVoice.Cast[people[seat].Voice];
        private double until, offered, nextLine, started;

        internal void Bind(VisualElement document, Camera camera, Transform[] rehearsalSeats = null)
        {
            bubble?.RemoveFromHierarchy();
            panel = document;
            eye = camera;
            if (paper == null) SeatCast(rehearsalSeats);
            var nextRun = AdventureFlow.Active;
            bool newHouse = occupants == null || run != nextRun;
            run = nextRun;
            active = this;
            if (!newHouse) return;

            var saved = run?.AudienceSeats;
            occupants = saved != null && saved.Length == people.Length && saved.Distinct().Count() == people.Length &&
                saved.All(id => AudienceVoice.Cast.Any(v => v.Art == id))
                ? (string[])saved.Clone() : DrawSeats();
            for (int i = 0; i < people.Length; i++)
                Seat(i, Array.FindIndex(AudienceVoice.Cast, v => v.Art == occupants[FrontSeats[i].SaveSlot]));
            SaveSeats();
            speaker = previousSpeaker = -1;
            exchange = Exchange.Quiet;
            pending = null;
            pendingHighlight = currentHighlight = null;
            battleHighlights = null;
            decision = null;
            nextDecision = null;
            lastDecisionAt = double.NegativeInfinity;
            lastDiscussionEnd = double.NegativeInfinity;
            hiddenSince = -1;
            Array.Fill(lastTopic, double.NegativeInfinity);
            nextLine = Time.unscaledTimeAsDouble + 1.4;
            nextDeparture = Time.unscaledTimeAsDouble + random.Next(85, 146);
            Offer(AudienceTopic.Opening);
        }

        internal void Unbind()
        {
            awardCast.Clear();
            if (active == this) active = null;
            if (battleHighlights != null) SetBattle(false);
            panel = null;
            bubble?.RemoveFromHierarchy();
        }

        private void OnDestroy()
        {
            Unbind();
            ClearHumanCast();
            if (paper != null) Destroy(paper);
        }

        private void SeatCast(Transform[] rehearsalSeats)
        {
            ink = new MaterialPropertyBlock();
            sortingOrder = rehearsalSeats == null ? 0 : 63;
            paper = new Material(Resources.Load<Shader>("AudienceInk")) { renderQueue = rehearsalSeats == null ? 3161 : 3100 };
            for (int i = 0; i < people.Length; i++)
            {
                int number = FrontSeats[i].Number;
                string side = number < 0 ? "L" : "R";
                var chair = rehearsalSeats == null ? transform.Find($"Front row/Seat {side}{Math.Abs(number)}") : rehearsalSeats[i];
                people[i] = CreatePatron(chair);
            }
            Color cream = new Color32(255, 241, 208, 255);
            bubble = new VisualElement { name = "audience-speech", pickingMode = PickingMode.Ignore };
            bubble.style.position = Position.Absolute;
            bubble.style.backgroundColor = cream;
            bubble.style.paddingLeft = bubble.style.paddingRight = 8;
            bubble.style.paddingTop = 3;
            bubble.style.paddingBottom = 5;
            PrototypeStyle.Outline(bubble, new Color32(97, 71, 53, 255), 8);
            tail = new VisualElement { pickingMode = PickingMode.Ignore };
            tail.style.position = Position.Absolute;
            tail.style.bottom = -4;
            tail.style.width = tail.style.height = 7;
            tail.style.rotate = new Rotate(new Angle(45));
            tail.style.backgroundColor = cream;
            bubble.Add(tail);
            caption = PrototypeStyle.Text("", 11, new Color32(113, 69, 47, 255));
            line = PrototypeStyle.Text("", 14, new Color32(46, 37, 40, 255));
            line.enableRichText = false;
            caption.pickingMode = line.pickingMode = PickingMode.Ignore;
            bubble.Add(caption);
            bubble.Add(line);
        }

        private Patron CreatePatron(Transform chair)
        {
            var figure = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var collider = figure.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            figure.transform.SetParent(chair, false);
            var renderer = figure.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paper;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ScenePuppet.Bind(renderer, SceneRole.Audience);
            return new Patron { Seat = chair, Figure = figure.transform, Ink = renderer };
        }

        private string[] DrawSeats()
        {
            var bag = AudienceVoice.Cast.Select(v => v.Art).ToArray();
            for (int i = 0; i < people.Length; i++)
            {
                int j = random.Next(i, bag.Length);
                (bag[i], bag[j]) = (bag[j], bag[i]);
            }
            return bag.Take(people.Length).ToArray();
        }

        private void SaveSeats()
        {
            if (run != null) run.AudienceSeats = (string[])occupants.Clone();
        }

        private void Seat(int index, int voice)
        {
            var patron = people[index];
            var profile = AudienceVoice.Cast[voice];
            patron.Voice = voice;
            patron.Figure.name = profile.Name;
            patron.Sheet = Resources.Load<Texture2D>("Audience/" + profile.Art);
            Sit(patron);
            patron.LastFrame = -1;
            SetFrame(patron, 0);
        }

        private static void Sit(Patron patron)
        {
            // Keep the lower edge on the cushion and the shoulders within the original chair width.
            patron.Figure.localPosition = new Vector3(0, .86f, .19f);
            patron.Figure.localScale = Vector3.one * .82f;
        }

        private void ClearHumanCast()
        {
            foreach (var visitor in humanCast.Values)
                if (visitor.Figure.Figure != null) Destroy(visitor.Figure.Figure.gameObject);
            humanCast.Clear();
        }

        private void SyncHumanCast(double now)
        {
            for (int i = 0; i < people.Length; i++)
            {
                var visitor = ImmersiveRoom.SeatAt(i);
                if (visitor == null) continue;
                var chair = people[i].Seat;
                if (!humanCast.TryGetValue(visitor, out var walker))
                {
                    var figure = CreatePatron(chair);
                    figure.Figure.name = "观众 " + visitor.Id;
                    figure.Voice = visitor.Voice;
                    figure.Sheet = Resources.Load<Texture2D>("Audience/" + AudienceVoice.Cast[visitor.Voice].Art);
                    figure.Figure.localPosition = new Vector3(AisleExit(chair), .66f, AisleDepth);
                    walker = new HumanPatron { Figure = figure };
                    humanCast.Add(visitor, walker);
                }
                if (walker.Figure.Voice != visitor.Voice)
                {
                    walker.Figure.Voice = visitor.Voice;
                    walker.Figure.Sheet = Resources.Load<Texture2D>("Audience/" + visitor.Avatar.key);
                    walker.Figure.LastFrame = -1;
                }
                if (walker.Seat != i)
                {
                    walker.Figure.Figure.SetParent(chair, true);
                    walker.Figure.Seat = chair;
                    StartWalk(walker, i, 0, now);
                }
            }

            foreach (var (visitor, walker) in humanCast)
            {
                if (visitor.Seat < 0 && walker.Seat >= 0)
                    StartWalk(walker, -1, AisleExit(walker.Figure.Seat), now);
                var patron = walker.Figure;
                patron.Ink.forceRenderingOff = awardCast.Contains(visitor.Identity);
                if (walker.Walking)
                {
                    float distance = Mathf.Max(.1f, Mathf.Abs(walker.To - walker.From));
                    float time = (float)(now - walker.Started);
                    float progress = Mathf.Clamp01(time * AisleSpeed / distance);
                    if (progress >= 1)
                    {
                        if (walker.Seat < 0)
                        {
                            finishedWalks.Add(visitor);
                            continue;
                        }
                        walker.Walking = false;
                        Sit(patron);
                    }
                    else
                    {
                        patron.Figure.localPosition = new Vector3(Mathf.Lerp(walker.From, walker.To, progress), .66f, AisleDepth);
                        patron.Figure.localScale = new Vector3(walker.To > walker.From ? -1.38f : 1.38f, 1.38f, 1);
                        SetFrame(patron, 12 + (int)(time * 5.8f) % 4);
                        continue;
                    }
                }

                SetFrame(patron, (int)(now * 1.65 + walker.Seat * 1.37) % 4);
            }
            foreach (var visitor in finishedWalks)
            {
                Destroy(humanCast[visitor].Figure.Figure.gameObject);
                humanCast.Remove(visitor);
            }
            finishedWalks.Clear();

            static void StartWalk(HumanPatron walker, int seat, float destination, double start)
            {
                walker.Seat = seat;
                walker.From = walker.Figure.Figure.localPosition.x;
                walker.To = destination;
                walker.Started = start;
                walker.Walking = true;
            }
        }

        private float AisleExit(Transform chair)
        {
            if (eye == null) return -8f;
            var aisle = chair.TransformPoint(Vector3.forward * AisleDepth);
            var screen = eye.WorldToViewportPoint(aisle);
            var edge = eye.ViewportToWorldPoint(new Vector3(-.12f, screen.y, Mathf.Max(eye.nearClipPlane, screen.z)));
            return Mathf.Min(-8f, chair.InverseTransformPoint(edge).x);
        }

        internal static void Discuss(AudienceTopic topic, string subject = "") => active?.Offer(topic, subject);

        internal static bool ReactIf(bool accepted, AudienceDecision tone, string action, AudienceMoment moment = AudienceMoment.Other)
        {
            if (accepted) React(tone, action, moment);
            return accepted;
        }

        internal static void React(AudienceDecision tone, string action, AudienceMoment moment = AudienceMoment.Other)
        {
            if (ImmersiveRoom.AudienceActive || active == null || active.battleHighlights != null) return;
            // A fast sequence of clicks should leave one current choice to discuss when the camera pulls back.
            active.nextDecision = (tone, action, moment, Time.unscaledTimeAsDouble);
        }

        internal static void Battle(bool playing) => active?.SetBattle(playing);

        private void SetBattle(bool playing)
        {
            if (playing == (battleHighlights != null)) return;
            battleHighlights = playing ? new AudienceBattleHighlights() : null;
            nextDecision = null;
            decision = null;
            pending = null;
            pendingHighlight = currentHighlight = null;
            if (exchange is not (Exchange.Leaving or Exchange.Arriving))
            {
                exchange = Exchange.Quiet;
                speaker = -1;
                bubble.RemoveFromHierarchy();
            }
            Array.Fill(lastTopic, double.NegativeInfinity, (int)AudienceTopic.Strike, lastTopic.Length - (int)AudienceTopic.Strike);
            lastDiscussionEnd = double.NegativeInfinity;
            nextDeparture = Time.unscaledTimeAsDouble + random.Next(85, 146);
        }

        internal static void Observe(BattleEvent e, string actor, string target, bool partyActor, bool ally,
            int maximumHealth, IReadOnlyList<StatusStack> previous)
        {
            var house = active;
            if (ImmersiveRoom.AudienceActive || house?.battleHighlights == null) return;
            if (HuntDialogue.For(e) != null)
            {
                house.Offer(AudienceTopic.HuntMove, e.ActionName);
                return;
            }
            var highlight = house.battleHighlights.Read(e, actor, target, partyActor, ally, maximumHealth, previous);
            if (highlight is { } play)
            {
                house.Offer(play.Topic, target, play);
                return;
            }
            if (e.Kind == BattleEventKind.Defeated) Discuss(ally ? AudienceTopic.AllyDown : AudienceTopic.EnemyDown, target);
            else if (ally && e.ShieldAbsorbed >= 4) Discuss(AudienceTopic.Shield, target);
            else if (ally && partyActor && e.ActionKind == ActionKind.Heal && e.Amount >= 4) Discuss(AudienceTopic.Heal, target);
            else if (partyActor && e.Kind == BattleEventKind.Action && e.ActorEnergy.HasValue && e.SkillBookId != null)
                Discuss(AudienceTopic.Skill, actor);
        }

        private void Offer(AudienceTopic topic, string who = "", AudienceHighlight? highlight = null)
        {
            if (ImmersiveRoom.AudienceActive) return;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastTopic[(int)topic] < (highlight.HasValue ? 10 : 18)) return;
            int weight = topic switch
            {
                AudienceTopic.HuntMove or AudienceTopic.HuntArrival or AudienceTopic.HuntResult => 8,
                AudienceTopic.Burst or AudienceTopic.Flurry or AudienceTopic.Shatter => 8,
                AudienceTopic.WetFreeze or AudienceTopic.ChillFreeze or AudienceTopic.Assist or AudienceTopic.PoisonTick => 7,
                AudienceTopic.Steam or AudienceTopic.PoisonStack or AudienceTopic.WetShock or AudienceTopic.ExposedHit => 6,
                AudienceTopic.AllyDown or AudienceTopic.EnemyDown => 4,
                AudienceTopic.Opening => 0,
                AudienceTopic.Strike => 1,
                _ => 3
            };
            if (pending.HasValue && weight < priority && now - offered < 5) return;
            pending = topic;
            pendingHighlight = highlight;
            pendingSubject = who;
            priority = weight;
            offered = now;
        }

        private void LateUpdate()
        {
            if (occupants == null) return;
            if (panel != null && eye != null && AdventureFlow.Active != null && run != AdventureFlow.Active) Bind(panel, eye);
            double now = Time.unscaledTimeAsDouble;
            if (ImmersiveRoom.AudienceActive)
            {
                if (!quietAudience || exchange != Exchange.Quiet)
                {
                    foreach (var patron in people) patron.Ink.forceRenderingOff = true;
                    if (exchange is Exchange.Leaving or Exchange.Arriving) Sit(people[first]);
                    quietAudience = true;
                    speaker = -1;
                    exchange = Exchange.Quiet;
                    pending = null;
                    currentHighlight = pendingHighlight = null;
                    decision = null;
                    nextDecision = null;
                    bubble.RemoveFromHierarchy();
                }
                SyncHumanCast(now);
                return;
            }
            if (quietAudience)
            {
                quietAudience = false;
                ClearHumanCast();
                foreach (var patron in people) patron.Ink.forceRenderingOff = false;
                nextLine = now + 1.4;
                nextDeparture = now + random.Next(85, 146);
            }
            if (exchange is Exchange.Leaving or Exchange.Arriving) Walk(now);
            AnimatePatrons(now);

            if (panel?.panel == null || eye == null || DockPlayhouse.Moving || panel.resolvedStyle.display == DisplayStyle.None)
            {
                if (hiddenSince < 0) hiddenSince = now;
                bubble.RemoveFromHierarchy();
                return;
            }
            if (hiddenSince >= 0)
            {
                if (speaker >= 0) until += now - hiddenSince;
                hiddenSince = -1;
            }

            if (pendingHighlight.HasValue && now - offered < 5 &&
                (exchange == Exchange.Quiet || exchange is (Exchange.Comment or Exchange.Reply) &&
                    now - started >= (currentHighlight.HasValue ? 2.8 : 1.6)) && TryStartPending(now))
            {
                PositionBubble();
                return;
            }
            if (nextDecision is { } choice && now - choice.At >= 8) nextDecision = null;
            if (nextDecision is { } next && (next.Moment != AudienceMoment.Other || now - lastDecisionAt >= 6) &&
                exchange is (Exchange.Quiet or Exchange.Comment or Exchange.Reply) &&
                (!decision.HasValue || now >= until) && TryDiscussDecision(now))
            {
                PositionBubble();
                return;
            }
            if (speaker >= 0 && now >= until) AdvanceConversation(now);
            else if (exchange == Exchange.Quiet && now >= nextLine)
            {
                if (pending.HasValue)
                {
                    if (now - offered < (pendingHighlight.HasValue ? 5 : 8)) TryStartPending(now);
                    else { pending = null; pendingHighlight = null; }
                }
                else if (battleHighlights == null && now >= nextDeparture) StartFarewell(now);
            }
            if (speaker >= 0) PositionBubble();
        }

        private void AnimatePatrons(double now)
        {
            bool cheer = exchange == Exchange.Comment &&
                currentHighlight?.Topic is AudienceTopic.Burst or AudienceTopic.Flurry or AudienceTopic.Shatter or AudienceTopic.Assist;
            for (int i = 0; i < people.Length; i++)
            {
                if (i == first && exchange is (Exchange.Leaving or Exchange.Arriving)) continue;
                bool emphatic = currentHighlight.HasValue || exchange is Exchange.Farewell or Exchange.Argument ||
                    (decision.HasValue ? decision == AudienceDecision.Risk :
                        current is AudienceTopic.AllyDown or AudienceTopic.Poison or AudienceTopic.EnemyDown or AudienceTopic.Strike);
                int row = i != speaker ? 0 : emphatic != (exchange == Exchange.Reply) ? 2 : 1;
                int cel = row == 0 ? (int)(now * (1.55 + i % 5 * .11) + i * 1.7) % 4 : (int)((now - started) * 3.4) % 4;
                if (cheer && Math.Abs(i - speaker) == 1)
                {
                    double elapsed = now - started - (i < speaker ? .12 : .32);
                    if (elapsed >= 0 && elapsed < 1) { row = 2; cel = (int)(elapsed * 4); }
                }
                SetFrame(people[i], row * 4 + cel);
            }
        }

        private bool TryStartPending(double now)
        {
            if (!pending.HasValue) return false;
            int visible = ChooseVisibleSpeaker();
            if (visible < 0) return false;
            current = pending.Value;
            currentHighlight = pendingHighlight;
            subject = pendingSubject;
            pending = null;
            pendingHighlight = null;
            decision = null;
            first = visible;
            neighbour = ClosestVisibleNeighbour(first);
            int partner = Array.FindIndex(people, p => p.Voice == (people[first].Voice ^ 1));
            matchedPair = !currentHighlight.HasValue && partner >= 0 && Visible(partner) && Math.Abs(first - partner) <= 2;
            if (matchedPair)
            {
                neighbour = partner;
                if (people[first].Voice % 2 != 0) (first, neighbour) = (neighbour, first);
            }
            previousSpeaker = first;
            lastTopic[(int)current] = now;
            exchange = Exchange.Comment;
            if (currentHighlight is { } play)
            {
                if (random.Next(3) != 0) neighbour = -1;
                Speak(first, Voice(first).HighlightLine(play, false), now);
            }
            else if (current is AudienceTopic.HuntArrival or AudienceTopic.HuntMove or AudienceTopic.HuntResult)
                Speak(first, HuntDialogue.FromSeat(subject, Voice(first), false), now);
            else
            {
                if (!matchedPair && random.Next(3) != 0) neighbour = -1;
                Speak(first, matchedPair ? Voice(first).Say(current, subject) : Voice(first).Comment(current, subject), now);
            }
            return true;
        }

        private bool TryDiscussDecision(double now)
        {
            int visible = ChooseVisibleSpeaker();
            if (visible < 0) return false;
            var choice = nextDecision.Value;
            nextDecision = null;
            lastDecisionAt = now;
            decision = choice.Tone;
            moment = choice.Moment;
            pending = null;
            currentHighlight = pendingHighlight = null;
            first = previousSpeaker = visible;
            neighbour = moment != AudienceMoment.Other ? ClosestVisibleNeighbour(first) : -1;
            exchange = Exchange.Comment;
            string lead = moment switch
            {
                AudienceMoment.Seed => "真把五十枚金币留下，挑了那颗种子！",
                AudienceMoment.SeedGold => "五十枚金币到手了！",
                AudienceMoment.ClinicVote => "他们把票投给公共诊所了。",
                AudienceMoment.LibraryVote => "这一票给了图书馆。",
                _ => $"“{choice.Action}”……"
            };
            Speak(first, lead + Voice(first).OnDecision(choice.Tone), now);
            return true;
        }

        private bool Visible(int seat)
        {
            var head = eye.WorldToViewportPoint(people[seat].Figure.TransformPoint(Vector3.up * .49f));
            return head.z >= eye.nearClipPlane && head.x >= 0 && head.x <= 1 && head.y >= 0 && head.y <= 1;
        }

        private int ChooseVisibleSpeaker()
        {
            int start = random.Next(people.Length);
            for (int i = 0; i < people.Length; i++)
            {
                int seat = (start + i) % people.Length;
                if (seat != previousSpeaker && Visible(seat)) return seat;
            }
            return previousSpeaker >= 0 && Visible(previousSpeaker) ? previousSpeaker : -1;
        }

        private int ClosestVisibleNeighbour(int seat)
        {
            for (int d = 1; d < people.Length; d++)
            {
                if (seat + d < people.Length && Visible(seat + d)) return seat + d;
                if (seat >= d && Visible(seat - d)) return seat - d;
            }
            return -1;
        }

        private int NextSeat(int seat) => seat == 0 ? 1 : seat == people.Length - 1 ? seat - 1 : seat + (random.Next(2) == 0 ? -1 : 1);

        private void StartFarewell(double now)
        {
            reason = random.Next(6);
            // Only the two people who just discussed the performance can leave over a disagreement.
            if (reason == 3 && (neighbour < 0 || now - lastDiscussionEnd > 12)) reason = 4;
            if (reason != 3)
            {
                first = random.Next(people.Length);
                neighbour = NextSeat(first);
            }
            lastDiscussionEnd = double.NegativeInfinity;
            exchange = Exchange.Farewell;
            Speak(first, Voice(first).Farewell(reason), now);
        }

        private void AdvanceConversation(double now)
        {
            if (exchange == Exchange.Comment && neighbour >= 0)
            {
                exchange = Exchange.Reply;
                Speak(neighbour, currentHighlight is { } play ? Voice(neighbour).HighlightLine(play, true) :
                    current is AudienceTopic.HuntArrival or AudienceTopic.HuntMove or AudienceTopic.HuntResult ? HuntDialogue.FromSeat(subject, Voice(neighbour), true) :
                    decision.HasValue ? Voice(neighbour).ReplyToDecision(decision.Value, moment) :
                    matchedPair ? Voice(neighbour).Say(current, subject) : Voice(neighbour).Comment(current, subject), now);
            }
            else if (exchange == Exchange.Farewell && reason is 2 or 3)
            {
                exchange = Exchange.Argument;
                Speak(neighbour, Voice(neighbour).ObjectTo(reason), now);
            }
            else
            {
                if (exchange == Exchange.Reply) lastDiscussionEnd = now;
                speaker = -1;
                decision = null;
                currentHighlight = null;
                bubble.RemoveFromHierarchy();
                if (exchange is Exchange.Farewell or Exchange.Argument)
                {
                    exchange = Exchange.Leaving;
                    var seat = people[first].Seat;
                    var aisle = seat.TransformPoint(Vector3.forward * AisleDepth);
                    var depth = Vector3.Dot(aisle - eye.transform.position, eye.transform.forward);
                    // Cache a destination in this row. A zoom during the exchange cannot drag the walker with it.
                    var edge = eye.ViewportToWorldPoint(new Vector3(-.12f, eye.WorldToViewportPoint(aisle).y,
                        Mathf.Max(eye.nearClipPlane, depth)));
                    exitX = Mathf.Min(-8f, seat.InverseTransformPoint(edge).x);
                    walkStart = now;
                    Walk(now);
                }
                else
                {
                    exchange = Exchange.Quiet;
                    nextLine = now + 1.6;
                }
            }
        }

        private void Walk(double now)
        {
            bool leaving = exchange == Exchange.Leaving;
            float elapsed = (float)(now - walkStart);
            float t = Mathf.Clamp01(elapsed * AisleSpeed / -exitX);
            if (t >= 1)
            {
                if (leaving)
                {
                    // The outgoing spectator is still in occupants when drawing, so cannot immediately re-enter.
                    var candidates = AudienceVoice.Cast.Where(v => !occupants.Contains(v.Art)).ToArray();
                    var incoming = candidates[random.Next(candidates.Length)];
                    occupants[FrontSeats[first].SaveSlot] = incoming.Art;
                    Seat(first, Array.IndexOf(AudienceVoice.Cast, incoming));
                    SaveSeats();
                    exchange = Exchange.Arriving;
                    walkStart = now;
                    Walk(now);
                }
                else
                {
                    Seat(first, people[first].Voice);
                    exchange = Exchange.Quiet;
                    nextDeparture = now + random.Next(85, 146);
                    nextLine = now + 1;
                }
                return;
            }
            float x = leaving ? Mathf.Lerp(0, exitX, t) : Mathf.Lerp(exitX, 0, t);
            var patron = people[first];
            patron.Figure.localPosition = new Vector3(x, .66f, AisleDepth);
            patron.Figure.localScale = new Vector3(leaving ? 1.38f : -1.38f, 1.38f, 1);
            SetFrame(patron, 12 + (int)(elapsed * 5.8f) % 4);
        }

        private void SetFrame(Patron patron, int frame)
        {
            if (frame == patron.LastFrame) return;
            patron.LastFrame = frame;
            ink.SetTexture("_MainTex", patron.Sheet);
            ink.SetVector("_MainTex_ST", new Vector4(.25f, .25f, (frame % 4) * .25f, (3 - frame / 4) * .25f));
            ink.SetColor("_Color", new Color(.85f, .82f, .82f));
            patron.Ink.SetPropertyBlock(ink);
        }

        private void Speak(int index, string words, double now)
        {
            speaker = index;
            started = now;
            caption.text = Voice(index).Name;
            line.text = words;
            until = now + Mathf.Clamp(1.25f + words.Length * .095f, 2.65f, 5.2f);
        }

        private void PositionBubble()
        {
            var head = people[speaker].Figure.TransformPoint(new Vector3(0, .49f, 0));
            var p = eye.WorldToViewportPoint(head);
            var bounds = panel.contentRect;
            if (p.z < eye.nearClipPlane || p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1 ||
                bounds.width < 10 || bounds.height < 10)
            {
                bubble.RemoveFromHierarchy();
                return;
            }
            if (bubble.parent != panel) panel.Add(bubble);
            float width = Mathf.Min(216, bounds.width * .66f);
            float x = Mathf.Clamp(p.x * bounds.width - width * .5f, 4, bounds.width - width - 4);
            bubble.style.width = width;
            bubble.style.left = x;
            bubble.style.bottom = Mathf.Max(4, p.y * bounds.height + 3);
            tail.style.left = Mathf.Clamp(p.x * bounds.width - x - 4, 6, width - 12);
        }
    }
}
