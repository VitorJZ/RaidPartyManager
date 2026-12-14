namespace RaidPartyManager.Domain
{
    // The road sign, field guide, combat commentary and codex share the same rules.
    public static class HuntTactics
    {
        public const int ForetellingRound = 3;
        public const int BearThorns = 5;
        public const int BearWard = 14;

        public static (string Name, string Title, string Rule, string Omen) For(string boss) => boss switch
        {
            BloodMoonHunt.Wolf => ("赤瞳狼王", "猎群反扑",
                "每倒下一名血月使者，狼王获得1层盛气和1层破绽。",
                "狼王一次扑向两人。两侧的使者正随它奔来。"),
            BloodMoonHunt.Bear => ("荆棘巨熊", "破甲硬直",
                $"开战获得{BearThorns}层荆棘和{BearWard}点护盾。护盾被击破时取消蓄力，并获得1层眩晕和1层破绽。",
                $"开场带{BearThorns}层荆棘、{BearWard}点护盾。巨掌正在蓄力。"),
            BloodMoonHunt.Spider => ("血丝蛛母", "断网",
                "每倒下一只卫蛛，蛛母获得1层破绽。",
                "两只卫蛛护在蛛母身旁，新孵的卫蛛当轮不行动。"),
            BloodMoonHunt.Bat => ("噬月蝠皇", "昼夜交替",
                "奇数回合获得1层坚毅。偶数回合获得1层诅咒和1层破绽。",
                "奇数轮入夜，偶数轮天亮。"),
            BloodMoonHunt.Knight => ("无首猎骑", "迎面冲锋",
                "开场先冲撞前排。若首击命中却没能扣血，猎骑获得1层眩晕和1层破绽。",
                "开场冲撞前排，冲击会波及全队。"),
            BloodMoonHunt.Twins => ("双生猎魔人", "断契",
                "前排用物理，后排用魔法。共命伤害最多扣至半血。任一人降至半血时解除共命，存活的猎魔人各获得1层破绽。",
                "前排持银弹，后排施魔法。两人的命脉相连。"),
            BloodMoonHunt.Prophet => ("血月先知", "终焉预言",
                $"先知起手诅咒后排两人。有使者存活时，每回合开始获得1层坚毅。第{ForetellingRound}回合开始，每个存活的使者使讨伐队全体获得1层终焉诅咒。",
                $"先知盯着后排。第{ForetellingRound}回合，预言降临。"),
            BloodMoonHunt.King => ("赤月猎王", "王冠碎裂",
                "首次跌破半血时，王冠挡下这一击超出临界值的伤害并清除负面状态。猎王随后蓄力发动赤月坠地。",
                "王冠在半血时碎裂，猎王随之狂化。"),
            _ => default
        };
    }
}
