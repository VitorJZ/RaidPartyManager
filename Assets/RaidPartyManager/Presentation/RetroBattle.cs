using System;
using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Draw only the 144-line arena. The ordinary battle remains the sole simulation and clock.
    internal static partial class RetroBattle
    {
        private const int Ink = 0x0F, White = 0x30, Gold = 0x37, Red = 0x26, Sky = 0x2C, Green = 0x2A;
        private const int Ground = 144, Slot = 29;
        private struct Actor
        {
            public BattleUnitCard Card;
            public BossEntranceCue Cue;
            public bool Enemy, Walking, Attack, Hit, Gone, Rebirth;
            public int Home, X, Feet, Height, Hp, NextNumber;
            public int? MeleePush;
            public float Entrance;
            public int Direction => Enemy ? -1 : 1;
            public int Middle => Feet - Height / 2;
            public int Color => Enemy ? Red : Sky;
            public bool Boss => Enemy && Card.Character.Rank == EnemyRank.Boss;
        }

        // Shared scratch only; clear at the end so the last battle's UI is never kept alive.
        private static readonly Actor[] Cast = new Actor[Rules.Positions * 2];

        internal static void Draw(NesCanvas c, BattlePrototype battle, VisualElement root, float time)
        {
            if (battle == null || root == null) return;
            var field = root.Q("battlefield") ?? root;
            var now = battle.DisplayTime;
            Read(field.Q("party-positions"), battle, now);
            Read(field.Q("enemy-positions"), battle, now);
            var playback = battle.DisplayAction;
            var action = battle.DisplayEvent;
            int source = Find(action.ActorId), target = Find(action.TargetId);
            if (playback != null && source >= 0)
                Choreograph(ref Cast[source], target, playback, action, now);

            int tick = (int)(now * 30);
            Header(c, battle.DisplayRound, source, target, action, playback, now);
            // The attacker crosses in front of the formation while the gauges stay at home.
            for (int i = 0; i < Cast.Length; i++)
                if (i != source && Cast[i].Card != null) Figure(c, Cast[i], (float)now, tick);
            if (source >= 0) Figure(c, Cast[source], (float)now, tick);
            if (playback != null && source >= 0)
                Perform(c, Cast[source], target, action, playback, now, tick);
            DrawProcs(c, battle.DisplayProcs, now);
            Numbers(c, battle.DisplayNumbers, now);
            for (int i = 0; i < Cast.Length; i++)
            {
                ref var actor = ref Cast[i];
                if (actor.Card == null || actor.Entrance < .92f) continue;
                Gauges(c, actor, battle, tick);
                if (actor.Hp <= 0 || actor.Gone) continue;
                if (!actor.Walking) Conditions(c, actor, battle, tick);
            }
            Array.Clear(Cast, 0, Cast.Length);
        }

        private static int Home(BattleUnitCard card) => (card.IsEnemy ? 134 : 6) +
            Slot * (2 * card.LineIndex + (card.IsEnemy ? card.PositionSlots : 1)) / 2;

        private static int BodyHeight(BattleUnitCard card) =>
            (card.IsEnemy ? card.PositionSlots : 1) switch { 2 => 36, 3 => 50, 4 => 62, _ => 26 };

        // Measure once at takeoff. A collapsing target must not move the point of contact.
        internal static int MeleeOffset(BattleUnitCard attacker, BattleUnitCard defender)
        {
            int gap = Home(defender) - Home(attacker);
            int reach = (BodyHeight(attacker) + BodyHeight(defender)) * 2 / 5;
            return Math.Sign(gap) * Math.Max(0, Math.Abs(gap) - reach);
        }

        private static void Read(VisualElement line, BattlePrototype battle, double now)
        {
            if (line == null) return;
            for (int i = 0; i < line.childCount; i++)
            {
                if (line[i] is not BattleUnitCard card) continue;
                bool enemy = card.IsEnemy;
                int home = Home(card);
                ref var a = ref Cast[card.LineIndex + (enemy ? Rules.Positions : 0)];
                a = new Actor
                {
                    Card = card, Enemy = enemy, X = home, Home = home, Feet = Ground,
                    Height = BodyHeight(card),
                    Hp = battle.DeskHealth(card.UnitId) ?? card.InitialHealth,
                    Hit = card.Sprite?.IsHit == true,
                    Rebirth = card.Sprite?.IsRebirthingAt(now) == true,
                    Entrance = Mathf.Min(battle.ArrivalOf(card.UnitId), card.Sprite?.ArrivalAt(now) ?? 1)
                };
                if (a.Boss && a.Entrance < 1)
                    a.Cue = battle.ArrivalCueOf(card.UnitId);
                if (a.Entrance < 1 && a.Cue == null)
                {
                    float u = a.Entrance;
                    a.X = Blend(enemy ? 261 + a.Height : -a.Height, home, u);
                    a.Walking = true;
                }
                if (a.Hp <= 0)
                {
                    float fall = card.Sprite?.FallAt(now) ?? 1;
                    a.Gone = fall >= 1;
                    if (card.Sprite?.IsRetreating == true)
                    {
                        a.Walking = true;
                        a.X = Blend(home, enemy ? 260 + a.Height : -a.Height, fall);
                    }
                    else
                    {
                        a.Hit = true;
                        a.Height = Mathf.Max(2, (int)(a.Height * (1 - fall * fall)));
                        a.Gone |= fall > .48f && (int)(fall * 18) % 2 == 1;
                    }
                }
                else if (a.Hit) a.X -= a.Direction * 2;
                a.NextNumber = a.Feet - a.Height - 8;
            }
        }

        private static int Find(string id)
        {
            if (id != null)
                for (int i = 0; i < Cast.Length; i++)
                    if (Cast[i].Card?.UnitId == id) return i;
            return -1;
        }

        private static int Blend(int x, int y, float t) => Mathf.RoundToInt(Mathf.Lerp(x, y, t));
        private static float Progress(double now, double start, double end) =>
            end > start ? Mathf.Clamp01((float)((now - start) / (end - start))) : 1;

        private static void Choreograph(ref Actor actor, int target, BattleActionPlayback move, BattleEvent action, double now)
        {
            if (actor.Hp <= 0) return;
            actor.Attack = now >= move.PoseAt && now < move.ReturnAt;
            if (target < 0 || actor.Card == Cast[target].Card) return;
            if (move.RunOffset != 0)
            {
                float t = now < move.ReturnAt ? Progress(now, move.StartedAt, move.PoseAt) :
                    1 - Progress(now, move.ReturnAt, move.FinishAt);
                actor.Walking = !actor.Attack;
                actor.X = Blend(actor.Home, actor.Home + move.RunOffset, t);
                actor.Feet += (int)(Mathf.Sin(t * Mathf.PI) * 3);
                if (actor.Attack)
                {
                    float thrust = move.MeleeThrust(now);
                    actor.X += Math.Sign(move.RunOffset) * Mathf.RoundToInt(4 * thrust);
                    actor.MeleePush = Mathf.RoundToInt(2 * thrust);
                }
            }
            else if (actor.Attack && action.ActionKind == ActionKind.Attack)
                actor.X += actor.Direction * Blend(-2, 4, Progress(now, move.PoseAt, move.ReleaseAt));
        }

        private static void Figure(NesCanvas c, Actor a, float time, int tick)
        {
            if (a.Gone || a.Entrance <= 0) return;
            if (a.Cue != null)
            {
                RetroEntrance.Draw(c, a.Card.Character.Id, a.Cue, a.Home, a.Height, a.Entrance, time);
                return;
            }
            int x = a.X, feet = a.Feet, radius = a.Height * 2 / 5;
            c.Rect(x - radius, Ground, radius * 2, 2, Ink);
            c.Rect(x - radius + 3, Ground - 1, radius * 2 - 6, 4, Ink);
            if (a.Attack || a.Rebirth)
            {
                int color = a.Rebirth ? 0x16 : a.Color;
                for (int i = -2; i <= 2; i++)
                {
                    int h = (tick + (i + 2) * 5) % 18;
                    c.Rect(x + 6 * i, feet - h, 1, 3, color);
                }
            }
            var person = a.Card.Character;
            RetroCast.DrawTo(c, person.Id, person.Name, x, feet, a.Height, a.Enemy, time,
                a.Attack, a.Hit, a.Walking, person.IsSuper, NesCanvas.H, a.MeleePush);
            if (a.Rebirth) Sparkles(c, x, a.Middle, tick, Red);
            if (a.Walking && (a.Boss ? a.Entrance > .77f : true))
                for (int i = 0; i < 3; i++)
                {
                    int step = (tick + i * 4) % 11;
                    c.Rect(x - (radius + step) * a.Direction, feet - step / 3, 3 - step / 4, 1, 0x37);
                }
        }

        private static void Gauges(NesCanvas c, Actor a, BattlePrototype battle, int tick)
        {
            int x = a.Home, width = 24 + (a.Enemy ? Slot * (a.Card.PositionSlots - 1) : 0);
            int max = a.Card.MaximumHealth;
            if (max <= 0) return;
            int fill = Mathf.Clamp(Mathf.CeilToInt(a.Hp * (float)width / max), 0, width);
            int shade = a.Enemy ? 0x16 : 0x1A;
            int light = a.Enemy ? Red : Green;
            if (fill * 4 <= width) light = tick % 18 < 9 ? 0x27 : Red;
            int left = x - width / 2;
            c.Rect(left - 1, 147, width + 2, 4, Ink);
            c.Rect(left, 148, width, 2, 0x00);
            if (fill > 0)
            {
                c.Rect(left, 148, fill, 2, shade);
                c.Rect(left, 148, fill, 1, light);
            }
            if (!a.Enemy && battle.DeskEnergy(a.Card.UnitId) is { } energy)
                for (int i = 0; i < energy.Capacity; i++)
                    c.Rect(left + 3 * i, 145, 2, 2, i < energy.Remaining ? Sky : 0x01);
            int digits = Size(a.Hp) + 1 + Size(max);
            bool both = 4 * digits <= width + 2;
            int start = x - (both ? digits : Size(a.Hp)) * 2;
            c.Rect(start - 1, 150, 4 * (both ? digits : Size(a.Hp)) + 1, 7, Ink);
            int end = Number(c, start, 151, a.Hp, 1, a.Hp > 0 ? White : 0x10);
            if (both)
            {
                for (int i = 0; i < 5; i++) c.Pixel(end + 2 - i / 2, 151 + i, 0x10);
                Number(c, end + 4, 151, max, 1, 0x31);
            }
        }

        private static void Header(NesCanvas c, int round, int source, int target, BattleEvent action,
            BattleActionPlayback move, double now)
        {
            // Leave the skyline open during the entrance. A boss gets its own warning pennant.
            if (round == 0)
            {
                foreach (var actor in Cast)
                    if (actor.Card != null && actor.Boss)
                    {
                        string name = actor.Card.Character.Name;
                        int w = c.Width(name);
                        Ribbon(c, 128 - w / 2 - 12, w + 24, Red);
                        c.Text(128 - w / 2, 24, name, White);
                        return;
                    }
                return;
            }
            Ribbon(c, 4, 34, Sky);
            c.Text(10, 23, "R", Sky);
            Number(c, 19, 26, round, 1, White);
            if (source < 0 && target < 0) return;
            string title = action.ActionName;
            if (string.IsNullOrEmpty(title))
            {
                if (move == null) return;
                title = action.ActionKind switch { ActionKind.Heal => "治疗", ActionKind.Shield => "护盾", _ => "攻击" };
            }
            string left = source < 0 ? "" : Cast[source].Card.Character.Name;
            string right = target < 0 || source == target ? "" : Cast[target].Card.Character.Name;
            if (c.Width(left) + c.Width(right) + c.Width(title) > 184) right = "";
            if (c.Width(left) + c.Width(title) > 184) left = "";
            if (c.Width(title) > 184) title = title[..Math.Min(15, title.Length)];
            int width = c.Width(left) + c.Width(right) + c.Width(title) + 26;
            int x = 252 - width;
            Ribbon(c, x, width, action.SkillBookId != null ? 0x24 : Gold);
            if (source >= 0) c.Text(x + 6, 23, left, Cast[source].Color);
            x += c.Width(left) + 12;
            c.Text(x, 23, title, Gold);
            if (target >= 0) c.Text(x + c.Width(title) + 8, 23, right, Cast[target].Color);
            if (move != null && target >= 0 && now < move.ImpactAt)
            {
                int tx = Cast[target].Home, y = Ground - Cast[target].Height - 21;
                for (int i = 0; i < 4; i++) c.Rect(tx - 3 + i, y + i, 7 - i * 2, 1, Gold);
            }
        }

        private static void Ribbon(NesCanvas c, int x, int width, int color)
        {
            c.Rect(x, 21, width, 16, Ink);
            c.Rect(x + 2, 20, width - 4, 1, color);
            c.Rect(x + 2, 37, width - 4, 1, color);
            c.Rect(x + 1, 22, width - 2, 14, 0x01);
            c.Pixel(x + 2, 22, White);
            c.Pixel(x + width - 3, 22, White);
        }

        private static void Conditions(NesCanvas c, Actor unit, BattlePrototype battle, int tick)
        {
            string id = unit.Card.UnitId;
            var states = battle.ConditionsOf(id);
            var timers = battle.TimersOf(id);
            int shield = battle.ShieldOf(id);
            int total = (states?.Count ?? 0) + (shield > 0 ? 1 : 0) + (timers?.Count ?? 0);
            if (total == 0) return;
            int perPage = unit.Height >= 36 ? 3 : 2;
            int start = tick / 38 % ((total + perPage - 1) / perPage) * perPage;
            int count = Math.Min(perPage, total - start);
            int offset = 0;
            if (timers != null)
                foreach (var timer in timers) Badge(timer.Key switch
                {
                    BattleCountdownKind.CalamityChant => (0b00111_01110_11111_00110_01100, 0x23),
                    BattleCountdownKind.ScavengerEscape => (0b01110_11111_00100_10101_01010, Gold),
                    BattleCountdownKind.AdmiralBroadside => (0b00011_00111_01110_11111_01010, Red),
                    BattleCountdownKind.EnemyCharge => (0b00100_01110_11011_00100_00100, Sky),
                    BattleCountdownKind.StoneGuard => (0b01110_11001_10101_10011_01110, 0x31),
                    _ => (0b00100_01110_01010_11111_00100, Gold)
                }, timer.Value);
            if (shield > 0) Badge((0b11111_10001_10001_01010_00100, Sky), shield);
            if (states != null)
                for (int i = 0; i < states.Count && offset < start + count; i++)
                    Badge(Symbol(states[i].Kind), states[i].Layers);

            void Badge((int mask, int color) glyph, int value)
            {
                int i = offset++ - start;
                if (i < 0 || i >= count) return;
                int x = unit.X + 15 * i - (count * 15 - 1) / 2;
                int y = Ground - unit.Height - 12;
                c.Rect(x, y, 14, 7, Ink);
                for (int bit = 0; bit < 25; bit++)
                    if ((glyph.mask & (1 << (24 - bit))) != 0) c.Pixel(x + 1 + bit % 5, y + 1 + bit / 5, glyph.color);
                Number(c, x + 7, y + 1, Math.Min(value, 99), 1, value > 99 ? Gold : White);
            }
        }

        internal static void DrawReferenceSymbol(NesCanvas canvas, StatusKind kind, int x, int y)
        {
            var (mask, ink) = Symbol(kind);
            for (int bit = 0; bit < 25; bit++)
                if ((mask & (1 << (24 - bit))) != 0)
                    canvas.Rect(x + 3 * (bit % 5), y + 3 * (bit / 5), 3, 3, ink);
        }

        // Five rows of five bits, high bit first. These icons are small enough to fit two per hero.
        private static (int Mask, int Color) Symbol(StatusKind kind) => kind switch
        {
            StatusKind.Vigor       => (0b00100_01110_10101_00100_00100, Red),
            StatusKind.Swift       => (0b01010_00101_01010_10100_01010, Gold),
            StatusKind.Resolve     => (0b00100_01110_11111_01110_00100, Sky),
            StatusKind.Undying     => (0b01010_11111_11111_01110_00100, Red),
            StatusKind.Greed       => (0b01110_10001_10101_10001_01110, Gold),
            StatusKind.Purity      => (0b00100_00100_11111_00100_00100, Green),
            StatusKind.Ember       => (0b00100_10110_11111_11011_01110, 0x27),
            StatusKind.Poison      => (0b01110_10101_11111_01110_01010, Green),
            StatusKind.Exposed     => (0b10101_10101_00000_10001_01110, 0x27),
            StatusKind.Weakened    => (0b00100_00100_10101_01110_00100, Red),
            StatusKind.Thorns      => (0b10101_10101_10101_01110_00100, 0x2B),
            StatusKind.Stunned     => (0b00100_11111_01110_01010_10001, Gold),
            StatusKind.Injured     => (0b10001_01010_00100_01010_10001, Red),
            StatusKind.Cursed      => (0b10001_11111_10101_01110_01010, 0x24),
            StatusKind.Chill       => (0b10101_01110_11111_01110_10101, 0x31),
            StatusKind.Frozen      => (0b00100_01010_10101_01010_00100, Sky),
            StatusKind.Wet         => (0b00100_00100_01110_11011_01110, 0x22),
            StatusKind.Evaporation => (0b01001_10010_01001_00000_11111, 0x31),
            StatusKind.ForestMark  => (0b00100_01110_11111_00100_01110, Green),
            StatusKind.Doom        => (0b11111_01010_00100_01010_11111, 0x24),
            StatusKind.Invincible  => (0b10101_11111_11111_00000_11111, Gold),
            _ => (0b00100_01110_11111_01110_00100, White)
        };

        private static void Perform(NesCanvas c, Actor a, int target, BattleEvent action, BattleActionPlayback move, double now, int tick)
        {
            if (a.Gone || now < move.PoseAt) return;
            bool spell = action.SkillBookId != null || action.ActionKind != ActionKind.Attack;
            if (spell && now <= move.ReleaseAt) Sparkles(c, a.X, a.Middle, tick, 0x34);
            if (now < move.ReleaseAt) return;
            if (now < move.ImpactAt)
            {
                float t = Progress(now, move.ReleaseAt, move.ImpactAt);
                if (move.IsPiercing)
                {
                    int x = Blend(a.X, a.Enemy ? -8 : 264, t);
                    Arrow(c, x, a.Middle, a.Direction, Sky, true);
                }
                else if (move.MeteorTarget != null)
                {
                    int landing = Find(move.MeteorTarget);
                    if (landing < 0) return;
                    var victim = Cast[landing];
                    Orb(c, Blend(victim.X - 38 * a.Direction, victim.X, t), Blend(45, victim.Middle, t), a.Direction, 0x27, tick);
                }
                else for (int i = 0; i < move.FlightCount; i++)
                {
                    int receiver = Find(move.FlightTarget(i));
                    if (receiver < 0) continue;
                    var victim = Cast[receiver];
                    int x = Blend(a.X + 9 * a.Direction, victim.Home, t);
                    int y = Blend(a.Middle, move.FlightMissed(i) ? victim.Feet - victim.Height - 5 : victim.Middle, t);
                    Missile(c, a, action, x, y, move.IsArrow, t, tick);
                }
            }
            else if (target >= 0 && now < move.ImpactAt + .28)
            {
                var victim = Cast[target];
                int f = Math.Min(7, (int)(Progress(now, move.ImpactAt, move.ImpactAt + .28) * 8));
                if (action.Detail == "未命中")
                {
                    int x = victim.X - 12, y = victim.Feet - victim.Height - 16;
                    c.Rect(x - 1, y, 26, 12, Ink);
                    c.Text(x, y, "MISS", White);
                }
                else if (action.ShieldAbsorbed > 0 || action.ActionKind == ActionKind.Shield)
                    DrawMark(c, action.ShieldAbsorbed > 0 && action.TargetShield == 0 ? Mark.Shatter : Mark.Ward,
                        victim.X, victim.Middle, victim.Direction, f);
                else if (action.ActionKind == ActionKind.Heal)
                    DrawMark(c, Mark.Mend, victim.X, victim.Middle, victim.Direction, f);
                else if (!spell && action.AttackReach == AttackReach.Melee)
                    Contact(c, a, victim, f);
            }
        }

        private static void Arrow(NesCanvas c, int x, int y, int d, int color, bool piercing)
        {
            int tail = x - (piercing ? 24 : 11) * d;
            if (piercing) c.Line(tail, y + 1, x, y + 1, 0x22);
            c.Line(tail, y, x, y, White);
            for (int i = 1; i <= 3; i++)
            {
                c.Pixel(x - d * i, y - i, color);
                c.Pixel(x - d * i, y + i, color);
            }
            c.Line(tail, y - 2, tail + 3 * d, y, Red);
            c.Line(tail, y + 2, tail + 3 * d, y, Red);
        }

        private static void Orb(NesCanvas c, int x, int y, int d, int color, int tick)
        {
            for (int i = -2; i <= 2; i++)
                c.Line(x, y + i, x - d * (6 + ((2 * i + tick) & 7)), y + i, color);
            c.Rect(x - 2, y - 4, 5, 9, color);
            c.Rect(x - 4, y - 2, 9, 5, color);
            c.Rect(x - 2, y - 2, 5, 5, White);
        }

        private static void Sparkles(NesCanvas c, int x, int y, int tick, int color)
        {
            for (int i = 0; i < 4; i++)
            {
                int px = x - 12 + (i * 7 + 3) % 25, py = y + 13 - (tick + i * 13) % 28;
                c.Rect(px - 1, py, 3, 1, color);
                c.Rect(px, py - 2, 1, 5, color);
                c.Pixel(px, py, White);
            }
        }

        // Matches the desktop's individual launch times, including accelerated multi-hit bursts.
        private static void Numbers(NesCanvas c, IReadOnlyList<FloatingCombatNumbers> groups, double now)
        {
            for (int g = groups.Count - 1; g >= 0; g--)
            {
                var group = groups[g];
                int index = Find(group.TargetId);
                if (index < 0) continue;
                ref var victim = ref Cast[index];
                for (int i = group.Count - 1; i >= 0; i--)
                {
                    var (amount, kind, t) = group.ReadNumber(i, now);
                    if (t < 0 || t >= 1) continue;
                    int color = kind switch
                    {
                        "healing" => Green, "poison" => 0x29, "magic" => Sky, "fire" => 0x27,
                        "lightning" => 0x23, "true" => Gold, "fixed" => 0x31, _ => White
                    };
                    if (t < .48f && i % 2 == 0)
                        Impact(c, victim, kind, color, t * 2, amount);
                    int scale = group.Count > 3 ? 1 : amount >= 24 && t < .3f ? 3 : 2;
                    int width = (Size(amount) + 1) * 4 * scale;
                    int x = Mathf.Clamp(victim.Home - width / 2, 1, 255 - width);
                    int y = Mathf.Min(victim.NextNumber, Ground - victim.Height - 16 - (int)(25 * t)) - scale * 5;
                    if (y < 40) break;
                    victim.NextNumber = y - 2;
                    c.Rect(x - 1, y - 1, width, 5 * scale + 2, Ink);
                    c.Rect(x, y + scale * 2, scale * 3, scale, color);
                    if (kind == "healing") c.Rect(x + scale, y + scale, scale, scale * 3, color);
                    Number(c, x + 4 * scale, y, amount, scale, color);
                }
            }
        }

        private static void Impact(NesCanvas c, Actor victim, string kind, int color, float t, int amount)
        {
            int x = victim.X, y = victim.Middle;
            int f = (int)(t*8);
            if (kind is "healing" or "poison" or "fire")
            {
                DrawMark(c, kind == "healing" ? Mark.Mend : kind == "poison" ? Mark.Poison : Mark.Flame,
                    x, y, victim.Direction, f);
                return;
            }
            if (amount >= 24)
                RetroInk.Shards(c, x, y, f, 32, color, 12);
            int radius = Blend(4, amount >= 24 ? 24 : 15, t);
            if (kind == "magic")
            {
                RetroInk.Arc(c,x,y,radius,Math.Max(2,14-f),Sky,f*5,26);
                RetroInk.Arc(c,x,y,Math.Max(2,14-f),radius,0x32,16+f*5,26);
                return;
            }
            if (kind is "true" or "fixed")
            {
                for (int i = 0; i < 4; i++)
                {
                    int u = x + RetroInk.Cos(i*8,radius), v = y + RetroInk.Sin(i*8,radius);
                    c.Line(u,v,x+RetroInk.Cos(i*8+8,radius),y+RetroInk.Sin(i*8+8,radius),color);
                }
                RetroInk.Glint(c,x,y,8-f,color);
                return;
            }
            if (kind == "lightning")
            {
                int dx = t < .5f ? 5 : -5;
                for (int i = 0; i < 2; i++)
                {
                    int shade = i == 0 ? White : color;
                    c.Line(x + dx + i, y - 31, x - dx + i, y - 14, shade);
                    c.Line(x - dx + i, y - 14, x + dx + i, y - 18, shade);
                    c.Line(x + dx + i, y - 18, x + i, y, shade);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                int px = x + (i % 3 - 1) * radius, py = y + (i < 3 ? -1 : 1) * radius * 2 / 3;
                int dx = i % 3 - 1, dy = i < 3 ? -1 : 1;
                c.Line(px, py, px + 4 * dx, py + 3 * dy, color);
                c.Pixel(px, py + dy, 0x27);
            }
        }

        // A 3x5 numeric face fits two health values and a separator into one 29-pixel slot.
        private static readonly int[] Digits =
        {
            0b111_101_101_101_111, 0b010_110_010_010_111, 0b111_001_111_100_111,
            0b111_001_111_001_111, 0b101_101_111_001_001, 0b111_100_111_001_111,
            0b111_100_111_101_111, 0b111_001_010_010_010, 0b111_101_111_101_111, 0b111_101_111_001_111
        };

        private static int Size(int n)
        {
            int digits = 1;
            while (n >= 10) { n /= 10; digits++; }
            return digits;
        }

        private static int Number(NesCanvas c, int x, int y, int n, int scale, int color)
        {
            if (n >= 10) x = Number(c, x, y, n / 10, scale, color);
            int bits = Digits[Mathf.Max(0, n % 10)];
            for (int pixel = 0; pixel < 15; pixel++)
                if ((bits & 1 << (14 - pixel)) != 0)
                    c.Rect(x + pixel % 3 * scale, y + pixel / 3 * scale, scale, scale, color);
            return x + 4 * scale;
        }
    }
}
