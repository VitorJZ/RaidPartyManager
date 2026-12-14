using RaidPartyManager.Domain;
using static RaidPartyManager.Domain.EquipmentEffect;
using S = RaidPartyManager.Domain.SkillEffect;

namespace RaidPartyManager.Presentation
{
    // Rendering only. The ledger, codex, and H retain the complete authored
    // condition, restrictions, tier and any quality-scaled effects.
    internal static class RetroItemNotes
    {
        internal static string Compact(EquipmentDefinition item)
        {
            int m = item.Multiplier;
            string factor = m == 1 ? "" : m + "×";
            if (item is SkillBookDefinition b)
                return b.SkillEffect switch
                {
                    S.ToxicMist => $"给1名敌人施加{factor}攻击力层中毒。若友方佩戴巫医玩偶，30%改给佩戴者。",
                    S.VenomSurge => $"每点能量使全体敌人中毒+{3*m}层，自身中毒+{m}层。",
                    S.HeroicAnthem when b.RetroRevision => $"全队清除负面状态。每清除1种，该队员护盾+{3*m}。",
                    S.TwinCover => $"自身和身后最近队友护盾+{4*m}，该队友半血及以下改为+{7*m}。",
                    S.NightWatch => $"全队恢复{3*m}点生命。接下来两轮开始时各再恢复{2*m}点。",
                    S.HookArrow => $"最后方敌人受{factor}攻击力+{3*m}点物理伤害，破绽+{m}层。",
                    S.Intercept => $"两回合内替队友挡{3*m}次单体攻击，仅承受25%伤害。",
                    S.StarChorus => $"全体魔伤{factor}攻击力+{m}。每名施过法的其他友方再加{3*m}点。",
                    S.CometArrow => $"最后方敌人受{factor}攻击力+{2*m}点真实伤害。全队每命中3次普攻再加{3*m}点。",
                    S.ShieldRush => $"自身护盾+{4*m}，再对最前方造成{factor}攻击力+当前护盾的物理伤害。",
                    S.DoubleTime => $"对同一人连续普攻{2*m}次，攻击力减半，向上取整。",
                    S.LongNightPrayer => $"全队清除负面状态，各恢复{5*m}点生命和获得{5*m}点护盾。",
                    S.ReturnFromDeath => $"复活1名队友，恢复{System.Math.Min(100,50*m)}%生命，本场攻击力变为{2*m}倍。",
                    _ => null
                };

            return item.Effect switch
            {
                StaticPrism => $"自身与目标每有1层状态，攻击追加{m}段雷伤，每段1点。",
                ZuixianGourd => $"全队每触发一次药水，自身本场攻击力+{2*m}，无上限。",
                RitualMask => $"双方的回合结束效果额外结算{m}次，含中毒和状态衰减。",
                WitchDoctorDoll => $"场上每次中毒扣血，自身恢复扣血量的{m}倍。",
                ExecutionMask => $"每轮首次攻击，额外造成目标最大生命{10*m}%的真实伤害。只取最高。",
                Bagua => $"奇数位命中附加{m}层寒冷，偶数位追加{3*m}点火焰伤害。",
                ElvenCharm => $"抵挡致命一击，恢复到{System.Math.Min(100,50*m)}%生命，随后消耗。",
                CounterHorn => $"受攻击时反击{m}次。反击不再引发反击。",
                ArcaneCrystal => $"造成魔法伤害时，恢复实际魔伤的{50*m}%。",
                RubyPendant => $"攻击造成物理伤害时，恢复实际物伤的{50*m}%。",
                ColdSoulReliquary => $"开战自身护盾+{5*m}，相邻队友+{3*m}。护盾在时，受护者命中附{2*m}层寒冷。",
                DuetScore => $"每名友方本场首次施法后，自身盛气+{m}层、护盾+{2*m}。",
                StormFork => $"每轮我方首次施法后，生命最低的敌人受到{3*m}点雷伤。",
                WarmBell => $"自身每轮首次有效治疗时，受疗者护盾+{3*m}。",
                ChorusDrum => $"开战和本场自身首次施法后，全队盛气各+{m}层。",
                _ => null
            };
        }

        internal static string Extra(EquipmentDefinition item)
        {
            if (item is SkillBookDefinition b)
                return b.SkillEffect switch
                {
                    S.DoubleTime => "每击可计入全队普攻次数，不会重复整套连射。目标倒下时停止。",
                    S.CometArrow => "按全队本场已命中的普攻累计。释放后保留累计次数。",
                    S.StarChorus => "同一名队友多次施法只计一次。已经施过法的队友倒下仍计入。",
                    S.ShieldRush => "先加盾再计算。不会消耗护盾，原有护盾也计入伤害。",
                    S.DawnPrelude => "按当前站位选择存活的两人，施法者也可能受益。",
                    S.HeroicAnthem => "按状态种类计算。清除3层中毒只算一种。",
                    S.ToxicMist => "佩戴者需能中毒、能恢复生命，施法者自己也可以成为目标。",
                    S.VenomSurge => "使用时剩多少就消耗多少。即使能量上限很高，也只算实际消耗。",
                    _ => null
                };

            return item.Effect switch
            {
                StaticPrism => $"自身2层盛气，目标3层荆棘，共追加{5*item.Multiplier}段。雷伤加成对每段生效。",
                WindChime => "加到各段伤害上。免疫的伤害不会因为风铃变成有效伤害。",
                StormFork => "佩戴者也算我方。挑选施法结算后仍存活的目标，生命相同时优先站位靠前者。",
                DuetScore => "本场同一人换技能施放不会重复触发。佩戴者自己的首次施法也算。",
                RelayRing or StarShuttle => "回合结束后保留进度。按全队实际命中普攻的次数累计，与伤害段数无关。",
                RivetedShield or ShatterChime => "承受的伤害等于剩余护盾时也算破盾，中毒跳过护盾。",
                ZuixianGourd => "队友用药也算。同一回合触发多瓶，逐瓶计算。加成战后清空。",
                WitchDoctorDoll => "敌我双方都算。按实际扣除的生命计算，不含溢出。",
                RitualMask => "同一状态可能在一个回合结束时递减多次。面具自身不会再次触发面具。",
                ExecutionMask => $"目标最大生命值为23时，面具额外造成{23*item.Multiplier/10}点真实伤害。看生命上限，残血时也一样。",
                RubyPendant or ArcaneCrystal => $"实际造成5点对应伤害，可恢复{5*item.Multiplier/2}点生命。被护盾挡掉的部分不计。",
                Bagua => "换位会改变效果。1号、3号位附加寒冷，2号、4号位追加火焰伤害。",
                ColdSoulReliquary => "受到保护的队友也能附加寒冷。相邻看战斗站位，替补不算。",
                PanaceaBottle => "同一人佩戴两瓶普通万能药瓶，保留概率合计100%。",
                WarmBell => "满血时没有实际恢复，不占本回合的次数。自我治疗也有效。",
                FrostHammer => "命中前就要有寒冷或冰冻。该次命中刚附加的寒冷不算。",
                _ => null
            };
        }
    }
}
