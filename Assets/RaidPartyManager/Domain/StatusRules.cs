namespace RaidPartyManager.Domain
{
    public readonly struct StatusStack
    {
        public StatusKind Kind { get; }
        public int Layers { get; }

        public StatusStack(StatusKind kind, int layers)
        {
            Kind = kind;
            Layers = layers;
        }
    }

    public static class StatusRules
    {
        private static readonly (string Name, string Description, bool Negative)[] Entries =
        {
            ("盛气", "每层使攻击力+1。层数不随回合减少。", false),
            ("迅捷", "受到攻击时，有20%概率闪避。回合结束时减少1层。", false),
            ("坚毅", "受到的伤害减少50%。回合结束时减少1层。", false),
            ("不灭", "受到伤害时，生命值最低降至1点。", false),
            ("贪婪", "获得除贪婪外的状态时，每层贪婪使该状态额外增加1层。", false),
            ("纯净", "获得时清除其他状态。持续期间无法获得其他状态。回合结束时减少1层。", false),
            ("余烬", "攻击命中时，每层额外造成3点火焰伤害，随后消耗全部余烬。", false),
            ("中毒", "回合结束时，每层造成1点真实伤害，无视防御力、特防和护盾，随后减少1层。", true),
            ("破绽", "下一次受到的伤害增加50%，随后减少1层。", true),
            ("萎靡", "攻击力-2。回合结束时减少1层。", true),
            ("荆棘", "受到攻击时，对攻击者造成3点真实伤害。回合结束时减少1层。", false),
            ("眩晕", "无法行动。回合结束时减少1层。", true),
            ("受伤", "攻击时有20%概率未命中。", true),
            ("诅咒", "无法恢复生命值。回合结束时减少1层。", true),
            ("寒冷", "每层使受到的火焰伤害增加50%，受到火焰伤害后清除寒冷。达到3层或同时带有潮湿时，立即转为冰冻。", true),
            ("冰冻", "无法行动，也无法获得寒冷。下一次受到的伤害变为2倍，若为火焰伤害则变为3倍，随后解除冰冻。若本回合尚未行动，解冻后可行动。", true),
            ("潮湿", "受到的雷电伤害+2。获得中毒时，额外获得1层中毒。受到火焰伤害时，潮湿转为1层蒸发。同时带有寒冷时，两种状态转为1层冰冻。", true),
            ("蒸发", "下一次攻击造成的伤害减半，随后减少1层。", true),
            ("森之印", "每层使森语巡猎对该目标造成的伤害+1。层数不随回合减少。", true),
            ("终焉诅咒", "回合开始时，每层造成相当于自身最大生命值10%的真实伤害。重复施加时，仅保留较高层数。", true),
            ("无敌", "免疫所有伤害。回合结束时减少1层。", false),
        };

        public static (string Name, string Description, bool Negative) For(StatusKind kind) => Entries[(int)kind];
    }
}
