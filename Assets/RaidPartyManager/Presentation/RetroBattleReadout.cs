using System;
using System.Collections.Generic;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    // A ledger of visible impacts only. The simulator may already know the end of
    // this round; never read its future HP, rewards or ratings during playback.
    internal sealed class RetroBattleReadout
    {
        private const int Paper = 0x30, Gold = 0x38, Cyan = 0x2c, Red = 0x26, Green = 0x2a;
        private long enemyLoss, partyLoss, healed, lightning, poison, freezes, harvests;
        private int peak;
        private string link, outcome;
        private int linkColor;
        private float shownAt = -10f;
        private bool finisher;
        private bool shattered, severed, staggered, day, foretold, failedRitual;
        private string bearId;
        private int thornsLeft = HuntTactics.BearThorns;
        internal bool Shattered => shattered;
        internal bool Daybreak => day;
        internal bool Severed => severed;
        internal bool FailedRitual => failedRitual;
        internal BattleEvent? LastHit { get; private set; }
        internal BattleEvent? LastHeal { get; private set; }
        internal int VisibleTick { get; private set; }

        internal void Record(BattleEvent entry, Side target, IReadOnlyList<StatusStack> before, bool byAlly, float now)
        {
            if (entry.Kind is not (BattleEventKind.Action or BattleEventKind.Effect)) return;
            VisibleTick = entry.Tick;
            if (entry.ActionKind == ActionKind.Attack && (entry.Amount > 0 || entry.ShieldAbsorbed > 0 ||
                entry.Intercepted || entry.CharmTriggered)) LastHit = entry;
            if (entry.ActionKind == ActionKind.Heal && entry.HealingForDisplay > 0) LastHeal = entry;
            if (entry.ActionName == "荆棘披甲") bearId = entry.TargetId;
            if (bearId != null && entry.TargetId == bearId)
            {
                thornsLeft = 0;
                if (entry.StatusStacks != null)
                    foreach (var stack in entry.StatusStacks)
                        if (stack.Kind == StatusKind.Thorns) thornsLeft = stack.Layers;
            }
            switch (entry.ActionName)
            {
                case "王冠碎裂": shattered = true; break;
                case "双生断契": severed = true; break;
                case "棘甲崩裂": case "冲锋受阻": staggered = true; break;
                case "蝠翼蔽日": day = false; break;
                case "黎明禁疗": day = true; break;
                case "预言应验": foretold = true; break;
                case "预言落空": failedRitual = true; break;
            }
            int lost = 0, electric = 0, fire = 0, sparks = 0;
            foreach (var part in entry.DamageTaken)
            {
                lost += part.Amount;
                if (part.Type == DamageType.Lightning) { electric += part.Amount; sparks++; }
                if (part.Type == DamageType.Fire) fire += part.Amount;
            }
            if (entry.ActionKind == ActionKind.Attack && entry.DamageTaken.Count == 0) lost = entry.Amount;
            if (target == Side.Party)
            {
                if (entry.ActionKind == ActionKind.Heal) healed += entry.Amount;
                partyLoss += lost;
                if (entry.Equipment == EquipmentEffect.MoneyTreeBranch) harvests++;
                if (entry.Equipment == EquipmentEffect.ZuixianGourd) Link("药酒入喉", "攻击提升", 0x27);
                if (entry.Equipment == EquipmentEffect.WarmBell && entry.Amount > 0) Link("回春铃", $"护盾+{entry.Amount}", Green);
                if (entry.Equipment == EquipmentEffect.KindlingLamp) Link("引火灯", "技能添火", 0x27);
                if (entry.Equipment == EquipmentEffect.DuetScore) Link("初次合奏", "盛气与护盾", Cyan);
                if (entry.Equipment == EquipmentEffect.RelayRing) Link("三击接力", "盛气提升", Green);
                if (entry.Equipment == EquipmentEffect.WitchDoctorDoll && entry.Amount > 0) Link("以毒养身", $"回复{entry.Amount}点", Green);
                return;
            }
            bool froze = Has(entry.StatusStacks, StatusKind.Frozen) && !Has(before, StatusKind.Frozen);
            if (froze) freezes++;
            lightning += electric;
            enemyLoss += lost;
            peak = Math.Max(peak, lost);
            if (entry.PoisonDamage) poison += lost;
            if (froze && entry.ActionName == "冰冻")
                Link(Has(before, StatusKind.Wet) || entry.Detail == "潮湿遇寒冷" ? "寒潮相遇" : "三层寒冷", "冰冻！", Cyan);
            else if (entry.PoisonDamage && lost >= 5) Link("毒发", $"毒伤{lost}点", Green, lost >= 12);
            else if (byAlly && lost > 0)
            {
                if (sparks >= 5)
                    Link(Has(before, StatusKind.Thorns) ? "荆棘引雷" : $"雷击{sparks}段", $"雷伤{electric}点", Gold, true);
                else if (Has(before, StatusKind.Frozen) && !Has(entry.StatusStacks, StatusKind.Frozen))
                    Link(fire > 0 ? "烈焰破冰" : "碎冰一击", $"伤害{lost}点", fire > 0 ? 0x27 : Cyan, true);
                else if (electric > 0 && Has(before, StatusKind.Wet)) Link("潮湿引雷", $"雷伤{electric}点", Gold, electric >= 12);
                else if (fire > 0 && Has(before, StatusKind.Chill)) Link("冰火交锋", $"火伤{fire}点", 0x27, fire >= 12);
                else if (entry.Equipment == EquipmentEffect.FrostHammer) Link("裂冰锤", $"雷伤{electric}点", Cyan);
                else if (entry.Equipment == EquipmentEffect.StarShuttle) Link("三击追星", $"追加{lost}点", Cyan, true);
                else if (entry.Equipment == EquipmentEffect.ShatterChime) Link("破盾回响", $"反击{lost}点", Cyan);
                else if (entry.Equipment == EquipmentEffect.StormFork) Link("施法引雷", $"雷伤{electric}点", Gold);
                else if (lost >= 18 && lost == peak) Link("重击", $"伤害{lost}点", Red, true);
            }

            void Link(string title, string result, int ink, bool big = false)
            {
                // Multi-target effects share one flourish. A normal proc cannot
                // immediately replace the payoff that triggered it.
                if (now - shownAt < (big && !finisher ? .32f : 1.4f)) return;
                link = title;
                outcome = result;
                linkColor = ink;
                shownAt = now;
                finisher = big;
                GameAudio.Play(big ? SoundCue.RetroFinisher : SoundCue.RetroLink, big ? .45f : .32f);
            }

            static bool Has(IReadOnlyList<StatusStack> stacks, StatusKind kind)
            {
                if (stacks != null)
                    foreach (var s in stacks) if (s.Kind == kind && s.Layers > 0) return true;
                return false;
            }
        }

        internal static void Preview(NesCanvas c, int x, string id, float time)
        {
            var guide = HuntTactics.For(id);
            c.Window(x + 5, 143, 75, 76, Red);
            Centre(c, x, 149, "下场首领", Gold);
            RetroCast.Draw(c, id, guide.Name, x + 42, 195, 31, true, time);
            Centre(c, x, 201, guide.Name, Paper);
        }

        // Only events already visible on the field can change the readout.
        private (string Name, string Risk, string State) ReadBoss(string id, int round) => id switch
        {
            "EnemyBlockadeAdmiral" => ("鸣笛预警", "炮击后两位", "物理炮击"),
            "EnemyDrownedLanternRay" => ("寒雾", "半血加寒冷", "三层冰冻"),
            "EnemyNamelessKing" => ("葬王审判", "点名残血", "判定护盾"),
            "EnemySepulchralMatron" => ("守墓祈祷", "随从供血", "祈祷中"),
            "EnemyRoyalEngine" => ("皇车冲撞", "鸣笛后抢攻", "冲势 6点"),
            "EnemyAstralGovernor" => ("星光锁定", "依次点名", "护盾反射"),
            "EnemyCrucibleRegent" => ("炉温积累", "免疫火焰", "寒冷降温"),
            BloodMoonHunt.Wolf => ("猎群反扑", "扑咬前两位", "使者随行"),
            BloodMoonHunt.Bear when thornsLeft == 0 => ("荆棘耗尽", "不再反伤", "余棘 0层"),
            BloodMoonHunt.Bear when staggered => ("棘甲已破", $"荆棘{thornsLeft}层", "重掌中断"),
            BloodMoonHunt.Bear => ($"荆棘{thornsLeft}层", "受击反伤", "反伤3点"),
            BloodMoonHunt.Spider => ("血丝孵化", "卫蛛倒下时", "蛛母露破绽"),
            BloodMoonHunt.Bat when day => ("天亮", "蝠皇禁疗", "露出破绽"),
            BloodMoonHunt.Bat => ("入夜", "蝠皇减伤", "偶数轮破绽"),
            BloodMoonHunt.Knight => ("无首冲阵", "首击会波及", "直指前排"),
            BloodMoonHunt.Twins when severed => ("契约已断", "独立承伤", "露出破绽"),
            BloodMoonHunt.Twins => ("双生共命", "物魔混攻", "半血断契"),
            BloodMoonHunt.Prophet when failedRitual => ("预言落空", "使者全灭", "先知露破绽"),
            BloodMoonHunt.Prophet when foretold => ("预言应验", "终焉诅咒", "每轮扣血"),
            BloodMoonHunt.Prophet => ("终焉预言", round <= 1 ? "第三轮降临" : "即将降临", "使者助阵"),
            BloodMoonHunt.King when shattered => ("王冠已碎", "攻防已翻倍", "赤月蓄力"),
            BloodMoonHunt.King => ("王冠守护", "半血清异常", "王冠未碎"),
            _ => default
        };

        internal void Draw(NesCanvas c, int x, float time, string boss, int round)
        {
            float elapsed = time - shownAt;
            var readout = ReadBoss(boss, round);
            if (link != null && elapsed >= 0 && elapsed < (boss == null ? 2.1f : 1.3f))
            {
                int frame = (int)(elapsed * 10);
                int y = 143 + (frame == 0 ? 4 : frame == 1 ? -2 : 0);
                c.Window(5, y, 75, 70, frame < 2 ? Paper : linkColor);
                Centre(c, 0, y+8, finisher ? "BURST!" : "LINK!", Gold);
                Centre(c, 0, y+25, link, Paper);
                Centre(c, 0, y+46, outcome, linkColor);
                for (int n = 0; n < 2; n++)
                {
                    int px = n == 0 ? 15 : 69, py = y + 12;
                    int r = 1 + (frame + n) % 3;
                    c.Rect(px-r, py, r*2+1, 1, linkColor);
                    c.Rect(px, py-r, 1, r*2+1, linkColor);
                    c.Pixel(px, py, Paper);
                }
            }
            else if (readout.Name != null)
            {
                c.Window(5, 143, 75, 70, Red);
                Centre(c, 0, 150, readout.Name, Red);
                c.Rect(13, 166, 59, 1, 0x06);
                Centre(c, 0, 171, readout.Risk, Paper);
                Centre(c, 0, 191, readout.State, Gold);
            }
            Centre(c, x, 91, "本场战况", Cyan);
            c.Rect(x+9, 106, 67, 1, 0x0c);
            Stat(c, x, 111, "伤敌", enemyLoss, Red);
            Stat(c, x, 128, "受伤", partyLoss, Cyan);
            Stat(c, x, 145, "治疗", healed, Green);

            var (name, icon, value, unit, color) =
                harvests > 0 ? ("摇钱", 0b01110_10101_10101_10101_01110, harvests, "次", Gold) :
                freezes > 0 ? ("冰冻", 0b10101_01110_11111_01110_10101, freezes, "次", Cyan) :
                poison > 0 ? ("毒伤", 0b01110_10101_11111_01110_01010, poison, "点", Green) :
                lightning > 0 ? ("雷伤", 0b00110_01100_11111_00110_01100, lightning, "点", Gold) :
                ("单次最高", 0, (long)peak, "点", Gold);
            c.Window(x + 5, 167, 75, 50, color);
            if (icon == 0) Centre(c, x, 175, name, Paper);
            else
            {
                for (int bit = 0; bit < 25; bit++)
                    if ((icon & (1 << (24-bit))) != 0) c.Rect(x+19 + bit%5*3, 173 + bit/5*3, 3, 3, color);
                c.Text(x + 41, 174, name, Paper);
            }
            Centre(c, x, 195, Number(value) + unit, color);
        }

        // Use the free space below the shortcuts. Long boss reward lists get a
        // compact medal instead of covering a choice or the page indicator.
        internal static void DrawMvp(NesCanvas c, int x, BattleRating star, int shortcuts, float time)
        {
            int y = Math.Max(85, 45 + shortcuts * 19);
            if (y > 179) return;
            int tick = (int)(time * 8);
            int cx = x + 42;
            string name = star.Name ?? "";
            if (name.Length > 7) name = name[..7];
            string score = (star.ScoreTenths / 10m).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            c.Rect(x + 6, y, 73, 1, Gold);
            c.Rect(x + 10, y + 2, 65, 15, 0x06);
            Centre(c, x, y + 3, "MVP  " + score, Gold);
            if (y <= 129)
            {
                int feet = y + 63;
                c.Rect(cx-17, feet+1, 35, 2, Gold);
                c.Rect(cx-15, feet+3, 31, 2, 0x17);
                for (int i=0; i<6; i++)
                {
                    int sx = cx + (i%2 == 0 ? -1 : 1) * (20 + i * 7 % 14);
                    int sy = y + 22 + (i * 17 + tick) % 38;
                    int ink = (i + tick) % 3 == 0 ? Paper : Gold;
                    c.Rect(sx, sy-2, 1, 5, ink);
                    c.Rect(sx-2, sy, 5, 1, ink);
                }
                RetroCast.Draw(c, star.CharacterId, name, cx, feet, 32, false, time);
                int crown = y + 20 + (tick / 3 & 1);
                c.Rect(cx-5, crown+4, 11, 3, Gold);
                for (int i = -1; i <= 1; i++)
                {
                    int offset = cx + i*5;
                    c.Rect(offset-1, crown+1, 3, 4, Gold);
                    c.Pixel(offset, crown, Paper);
                    c.Pixel(offset, crown+5, Red);
                }
                y = feet + 7;
            }
            else y += 20;
            Centre(c, x, y, name, Paper);
            if (y+31 <= 219)
            {
                Stat(c, x, y+18, "伤害", star.Damage, Gold);
                if (y+47 <= 219) Stat(c, x, y+34, "承伤", star.RatedDamageTaken, Cyan);
                if (y+63 <= 219)
                {
                    if (star.Healing > 0) Stat(c, x, y+50, "治疗", star.Healing, Green);
                    else if (star.DebuffLayers > 0) Stat(c, x, y+50, "异常", star.DebuffLayers, Green);
                    else Stat(c, x, y+50, "击败", star.Kills, Red);
                }
            }
        }

        private static string Number(long n) => n > 99999 ? "99999+" : n.ToString();

        private static void Centre(NesCanvas c, int x, int y, string s, int color) =>
            c.Text(x + (RetroScreen.Wing - c.Width(s)) / 2, y, s, color);

        private static void Stat(NesCanvas c, int x, int y, string label, long value, int ink)
        {
            string text = Number(value);
            c.Text(x + 9, y, label, Paper);
            c.Text(x + 76 - c.Width(text), y, text, ink);
        }
    }
}
