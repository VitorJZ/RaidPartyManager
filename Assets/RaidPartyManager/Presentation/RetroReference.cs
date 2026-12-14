using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private sealed partial class Handbook
        {
            // Snapshot only what the player can see. Never inspect the simulator's
            // pending turn, the next map roll, unopened rewards, or unidentified gear.
            private void Capture(RetroScreen owner)
            {
                var focus = owner.Focus;
                var run = AdventureFlow.Active;
                var gear = new HashSet<string>();
                if (focus?.loot != null) Show(focus.loot);
                if (focus?.opening != null)
                    foreach (var item in focus.opening.Items) Show(item);
                if (focus?.starter != null) Passive(focus.starter);
                if (focus?.applicant != null)
                {
                    Passive(focus.applicant);
                    Trait(0, focus.applicantTrait);
                    Voice(0, focus.applicant.Personality);
                }
                if (owner.Combat && owner.root != null)
                {
                    var fight = owner.battle;
                    var field = owner.root.Q("battlefield") ?? owner.root;
                    var cards = field.Query<BattleUnitCard>().ToList();
                    if (fight.DisplayReadout?.LastHit is { } hit) Recent(fight, hit);
                    if (fight.DisplayReadout?.LastHeal is { } heal) Recent(fight, heal);
                    foreach (var card in cards)
                    {
                        var stacks = owner.battle.ConditionsOf(card.UnitId);
                        if (stacks == null) continue;
                        foreach (var stack in stacks)
                            Condition(stack.Kind, card.Character.Name, stack.Layers);
                    }
                    foreach (var card in cards)
                    {
                        var times = owner.battle.TimersOf(card.UnitId);
                        if (times != null)
                            foreach (var pair in times)
                            {
                                var timer = BattleBadgeArt.CountdownDetails(pair.Key);
                                Add(0, timer.Name, card.Character.Name + "\n" + timer.Description, $"剩余 {pair.Value}");
                            }
                        int shield = owner.battle.ShieldOf(card.UnitId);
                        if (shield > 0) Add(0, card.Character.Name, ShieldRule, $"护盾 {shield}", "铆钉圆盾");
                        string health = $"生命 {fight.DeskHealth(card.UnitId) ?? card.InitialHealth}/{card.MaximumHealth}";
                        if (fight.DeskEnergy(card.UnitId) is { } energy)
                            health += $"　能量 {energy.Remaining}/{energy.Capacity}";
                        string passive = fight.DisplayCopiedTrait(card.UnitId) is { } source
                            ? $"本场借用{source.Name}的被动\n{PassiveText(source)}" : PassiveText(card.Character);
                        chapters[0].Add(new Topic
                        {
                            Name = card.Character.Name, Unit = card.Character,
                            Tag = card.PositionSlots > 1 ? $"占{card.PositionSlots}格" : "场上",
                            Body = $"{health}\n行动间隔 {card.Character.ActionInterval}\n{passive}"
                        });
                    }
                    if (fight.DisplayReadout is { } readout && fight.DisplayTickLimit > 0)
                        Add(0, "战斗时限", $"最近一次结算 {readout.VisibleTick}/{fight.DisplayTickLimit}\n" +
                            "每轮按存活单位中最长的行动间隔推进。下一轮超出时限就会超时。\n※ 倍速和查阅手册不会消耗额外的战斗时间。", "战斗时间");
                }
                if (run != null && owner.page is ("party-editor" or "loadout-popup"))
                {
                    int seat = focus?.seat ?? 0;
                    if (owner.page == "loadout-popup")
                        seat = focus?.section == "member-tabs" ? seat :
                            owner.rows.Find(r => r.section == "member-tabs" && r.selected)?.seat ?? seat;
                    var members = run.Party.Members;
                    var member = seat > Rules.Positions
                        ? members.Where(m => !m.Position.HasValue).Skip(seat - Rules.Positions - 1).FirstOrDefault()
                        : members.FirstOrDefault(m => m.Position == seat);
                    if (member != null)
                    {
                        Passive(member.Character);
                        Trait(0, member.Trait);
                        Trait(0, member.SecondTrait);
                        Voice(0, member.Personality);
                        foreach (var id in member.EquipmentIds)
                            if (id != null) Show(run.Party.Inventory.FirstOrDefault(i => i.Id == id)?.Definition);
                        foreach (var skill in member.LearnedSkills) Show(skill);
                    }
                }
                // Cross-reference the unit's own effects too. Keep the focused object,
                // its traits and its personality ahead of the associated glossary.
                if (!owner.Combat)
                {
                    int entries = chapters[0].Count;
                    for (int i = 0; i < entries; i++)
                    {
                        var topic = chapters[0][i];
                        if (topic.Tag == "性格") continue;
                        foreach (StatusKind kind in Enum.GetValues(typeof(StatusKind)))
                            if (topic.Body.Contains(StatusRules.For(kind).Name) && chapters[0].All(t => t.Status != kind))
                                Condition(kind, topic.Name);
                    }
                }
                void Show(EquipmentDefinition item)
                {
                    if (item != null && gear.Add(item.Id)) Item(0, item);
                }
                void Passive(CharacterDefinition who)
                {
                    if (who == null) return;
                    string reach = who.Reach switch
                    {
                        AttackReach.Melee => "　近战", AttackReach.Ranged => "　远程", _ => ""
                    };
                    string heading = $"{AdventureFlow.ProfessionName(who.Profession)}　{who.Stage}阶{reach}";
                    chapters[0].Add(new Topic
                    {
                        Name = who.Name, Unit = who, Tag = "被动",
                        Body = heading + "\n" + PassiveText(who)
                    });
                }
            }

            private static string PassiveText(CharacterDefinition who)
            {
                string example = who.Specialty switch
                {
                    RetroPassive.Dividends => "开战清点一次。99金币算一份，100金币算两份，战斗中再赚到的钱留到下一场。",
                    RetroPassive.LightPack => "按每个人穿戴的装备数分别判断。技能书和背包里的装备不占这个名额。",
                    RetroPassive.SharePotion => "喝药和分饮合计只触发一次醉仙葫芦。下一瓶照常生效，但不再分饮。",
                    RetroPassive.MoonVenom => "本箭新加的毒要等下一次才算。若敌人原本没有中毒，这一箭只负责叠毒。",
                    RetroPassive.Nectar => "敌人剩2点生命，毒发打出8点，只按2点算。月蚀箭姬催毒也能让花开。无人受伤时不占次数，友方中毒不算。",
                    RetroPassive.Pursuit => "同一击既破盾又击倒，也只算一次机会。追击可以换目标，不能再引出下一轮追击。",
                    RetroPassive.Rewind => "第一招只花1点就只返1点。返还能量不提高上限，第二招起照常扣除。",
                    RetroPassive.ShieldWall => "只保护左右紧挨着的队友。站在最边上的时候，最多护住一人。",
                    _ => null
                };
                var core = string.IsNullOrWhiteSpace(who.TraitText) ? "无额外被动。" : who.TraitText;
                return example == null ? core : core + "\n※ " + example;
            }

            // Explain the hit that actually reached the screen, including mixed damage
            // and overkill. Never ask the simulator for the next queued action.
            private void Recent(BattlePrototype fight, BattleEvent e)
            {
                string from = fight.DisplayNameOf(e.ActorId);
                string target = fight.DisplayNameOf(e.TargetId) ?? "目标";
                string line = string.IsNullOrEmpty(from) ? target :
                    e.ActorId == e.TargetId ? target + "　自身触发" : $"{from} → {target}";
                if (e.ActionKind == ActionKind.Heal)
                {
                    Add(0, "最近治疗", line + $"\n飘字 +{e.HealingForDisplay}　实回 {e.Amount}\n" +
                        $"结算后生命 {e.TargetHealth}\n※ 只按实际恢复量统计治疗。", e.ActionName, "回春铃");
                    return;
                }
                string name = e.PoisonDamage ? "中毒" : e.ActionName;
                if (e.ShieldAbsorbed > 0) line += $"\n护盾抵挡 {e.ShieldAbsorbed}";
                foreach (var group in e.DamageForDisplay.GroupBy(p => p.Type))
                {
                    string kind = group.Key switch
                    {
                        DamageType.Physical => "物理", DamageType.Magic => "魔法",
                        DamageType.Fire => "火焰", DamageType.Lightning => "雷电",
                        DamageType.True => "真实", DamageType.Fixed => "固定", _ => ""
                    };
                    line += $"\n{kind}伤害 {group.Sum(p => (long)p.Amount)}";
                    if (group.Count() > 1) line += $"　共{group.Count()}段";
                }
                line += $"\n实际扣血 {e.Amount}　剩余 {e.TargetHealth}";
                if (e.CharmTriggered) line += "\n※ 精灵护符挡下了致命伤害。";
                else if (e.Intercepted) line += "\n※ 这次单体攻击被拦截，拦截者代为承伤。";
                else if (e.DamageForDisplay.Sum(p => (long)p.Amount) > e.Amount)
                    line += "\n※ 飘字包含溢出，溢出部分不计入评分。";
                Add(0, "最近受击", line, name, e.ShieldAbsorbed > 0 ? "铆钉圆盾" : "冲城盾击");
            }

            private void Catalogue(RetroScreen owner)
            {
                var known = new Dictionary<string, EquipmentDefinition>();
                void Keep(EquipmentDefinition item)
                {
                    if (item != null) known[item.Id] = item;
                }
                foreach (string id in CharacterCodexProgress.Items) Keep(PlayContent.FindItem(id));
                if (!owner.Title && AdventureFlow.Active?.Party is { } crew)
                {
                    foreach (var item in crew.Inventory.Concat(crew.SkillBooks)) Keep(item.Definition);
                    foreach (var member in crew.Members)
                        foreach (var skill in member.LearnedSkills) Keep(skill);
                }
                Keep(owner.Focus?.loot);
                foreach (var item in known.Values.OrderBy(i => i.Tier).ThenBy(i => i.Name, StringComparer.Ordinal))
                    Item(item is SkillBookDefinition ? 7 : 6, item);
            }

            private void Item(int chapter, EquipmentDefinition item)
            {
                string body = EquipmentTooltip.RetroDescription(item);
                string note = RetroItemNotes.Extra(item);
                if (!string.IsNullOrEmpty(note)) body += "\n※ " + note;
                string tag = item.Quality switch
                {
                    ItemQuality.Diamond => "终极",
                    ItemQuality.Gold => "高级",
                    _ when item.BossExclusive => "首领",
                    _ => item.Tier >= 0 ? "T" + item.Tier : "特殊"
                };
                Add(chapter, item.Name, body, tag, item.Name);
            }

            private void Condition(StatusKind kind, string holder = null, int amount = 0)
            {
                var data = StatusRules.For(kind);
                string rule = data.Description;
                string aside = kind switch
                {
                    StatusKind.Undying => "仍会扣血。若只剩3点生命，挨了8点伤害，最后还剩1点。",
                    StatusKind.Invincible => "挡下伤害，仍可能被施加眩晕或诅咒。层数按回合减少，挨打不扣层。",
                    StatusKind.Greed => "有2层贪婪时，获得1层盛气会变成3层。被施加1层中毒也会变成3层。",
                    StatusKind.Purity => "盛气等有利状态也会被清除。只清除负面状态的技能则会保留它们。",
                    StatusKind.Stunned => "挨打不会解除眩晕。身上同时有冰冻时，解冻后仍需等眩晕消失。",
                    StatusKind.Cursed => "护盾与恢复生命分开结算。无法回复生命时，仍可获得护盾。",
                    StatusKind.Exposed => "只放大下一次伤害。若受到多次独立攻击，每次会消耗1层。",
                    StatusKind.Thorns => "5层也只反击3点。层数决定持续时间，连击中的每次命中都会触发。",
                    StatusKind.Poison => "5层结算后通常剩4层。炼药师在场存活时，双方的毒都不会自然减少。",
                    StatusKind.Wet => "先有寒冷再沾水，也会立刻冰冻。雷击不会消耗潮湿。中毒结算时不会再补层。",
                    StatusKind.Chill => "2层寒冷会使一次火焰伤害翻倍。寒冷转成冰冻后按冰冻结算。",
                    StatusKind.Evaporation => "一次横扫命中多人也只消耗1层。再次攻击才会消耗下一层。",
                    StatusKind.Weakened or StatusKind.Resolve or StatusKind.Swift or StatusKind.Injured =>
                        "层数增加时，单次效果不会随之翻倍。",
                    StatusKind.Doom => "已有2层再获得1层，仍为2层。",
                    StatusKind.Vigor => "3层就是攻击力+3，直到这场战斗结束或被清除。",
                    StatusKind.ForestMark => "其他队员造成的伤害照常结算。",
                    _ => null
                };
                if (aside != null) rule += "\n※ " + aside;
                string tag = data.Negative ? "负面" : "增益";
                if (amount > 0) tag = holder + " " + amount + "层";
                string title = amount > 0 ? $"{data.Name} {amount}层" : data.Name;
                Add(holder == null ? 2 : 0, title, rule, tag, status: kind);
            }

            private void Voice(int chapter, Personality personality)
            {
                var voice = EmployeeVoice.For(personality);
                var subject = voice.Favorite switch
                {
                    EmployeeThought.Rivalry => "与队友的关系",
                    EmployeeThought.SelfDoubt => "自己的表现",
                    EmployeeThought.Appreciation => "被人认可",
                    EmployeeThought.Renewal or EmployeeThought.LowPay => null,
                    EmployeeThought.Benched => "坐替补席",
                    EmployeeThought.Equipment => "想穿的装备",
                    EmployeeThought.Training => "想学的本领",
                    EmployeeThought.Debut => "初次上阵",
                    _ => null
                };
                string detail = voice.Description;
                if (subject != null) detail += $"更常提起{subject}。";
                Add(chapter, voice.Name, detail + "\n※ 猜中礼帽时\n“" + voice.Say(EmployeeThought.HatWon, "金币") + "”", "性格");
            }

            private void Trait(int chapter, PlayerTrait trait)
            {
                if (trait == PlayerTrait.None) return;
                var info = PlayerMarket.Details(trait);
                Add(chapter, info.Name, info.Effect, "特性");
            }

            private void ConditionsAndCrew()
            {
                foreach (StatusKind kind in Enum.GetValues(typeof(StatusKind))) Condition(kind);
                Add(3, "口吻与偏好", "性格决定说话的口吻，也影响多件心事同时发生时，队员更愿意先提哪一件。升阶后保留原性格。\n※ 性格不会直接改变攻击、选敌或技能概率。", "性格");
                foreach (Personality kind in Enum.GetValues(typeof(Personality))) Voice(3, kind);
                Add(4, "被动与特性", "被动属于角色本身，升阶时可能改变。特性在加入队伍时确定，决定个人的额外效果。\n※ 超级队员保留两份特性。同名的数值效果能叠加，独立触发条件仍以各自说明为准。");
                for (int i = 1; i <= PlayerMarket.TraitCount; i++) Trait(4, (PlayerTrait)i);
                Add(5, "属性成长", "员工属性从3开始，最高5。每场战斗结算时，每名参战队员随机提高一项未满的属性。替补没有这次成长。\n※ 达到5点才获得对应的面板奖励。");
                Add(5, "六项奖励", "忠诚程度　最大生命值+3\n战术服从　特防+1\n薪酬偏好　能量上限+1\n上场需求　装备栏+1\n满意程度　攻击力+1\n吃苦耐劳　防御力+1", "满 5 点");
                Add(5, "想法与目标", "想法是队员的近况，目标才记录具体进度。同时至多两项目标。完成目标会额外提高一项未满的员工属性。\n※ 想戴一件装备出战，要实际带它参加相应场次。");
                Add(5, "业绩", "档案里的承伤是实际失去的生命值。治疗统计包含装备和技能的实际恢复。飘字包含溢出，业绩不包含。\n※ 工龄按旅途经过的天数增长。");
            }
        }
    }
}
