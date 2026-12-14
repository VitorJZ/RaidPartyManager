namespace RaidPartyManager.Domain
{
    // Extra clauses of an existing passive. The form, not the name or the
    // current scene, owns them. A copied passive carries the same clauses.
    public enum RetroPassive
    {
        None, LightPack, Dividends, Relics, Recon, SharePotion, Starlight,
        FallingStar, Rewind, MoonVenom, ShieldWall, Pursuit, Rekindle, Weave, Nectar
    }

    public static class RetroPassives
    {
        public const int DividendPrice = 50;
        public const int DividendLimit = 2;
        public const int VenomLimit = 6;
        public const int RewindLimit = 2;

        internal static RetroPassive For(string id) => id switch
        {
            "GoldHunter" => RetroPassive.LightPack,
            "GildedMerchant" => RetroPassive.Dividends,
            "RelicHunter" => RetroPassive.Relics,
            "IntelligenceOfficer" => RetroPassive.Recon,
            "RadiantMixer" => RetroPassive.SharePotion,
            "StarMage" => RetroPassive.Starlight,
            "StarfireMage" => RetroPassive.FallingStar,
            "Chronomancer" => RetroPassive.Rewind,
            "EclipseArcher" => RetroPassive.MoonVenom,
            "ShieldCommander" => RetroPassive.ShieldWall,
            "Vanguard" => RetroPassive.Pursuit,
            "EmberBrawler" => RetroPassive.Rekindle,
            "FateWeaver" => RetroPassive.Weave,
            "GraveGardener" or "RotBloomWitch" => RetroPassive.Nectar,
            _ => RetroPassive.None
        };

        internal static string Describe(RetroPassive passive, string core, int scale) => passive switch
        {
            RetroPassive.LightPack => core + $"出战时，开战给装备不超过1件的友方各{3*scale}点护盾。",
            RetroPassive.Dividends => core + $"出战时，开战每持有{DividendPrice}金币，自身和最靠前的另一名队友各获得{scale}层盛气，最多{DividendLimit*scale}层。不花金币。",
            RetroPassive.Relics => core + $"出战时，开战每穿1件高级或终极装备，自身获得{scale}层余烬。",
            RetroPassive.Recon => core + $"出战时，开战对攻击力最高的敌人施加{scale}层萎靡和{scale}层破绽。",
            RetroPassive.SharePotion => core + "每回合友方第一瓶生效的药水，也把同样的状态给最靠前的另一名友方。分出的药不再触发药水效果。",
            RetroPassive.Starlight => core + "开战获得等同于自身特防的护盾。",
            RetroPassive.FallingStar => core + $"回合结束时，另获得{scale}层余烬。",
            RetroPassive.Rewind => core + $"每场首次施法后，返还本次消耗的能量，最多{RewindLimit*scale}点。",
            RetroPassive.MoonVenom => core + $"远程普攻优先瞄准中毒最多的敌人。每回合首次普攻击中已中毒的敌人，额外结算命中前最多{VenomLimit*scale}层毒，不减层。",
            RetroPassive.ShieldWall => core + $"每回合开始，给两侧相邻队友各{2*scale}点护盾。",
            RetroPassive.Pursuit => core + $"每回合首次普攻击破护盾或击倒敌人后，向最靠前的可攻击敌人追击{scale}次。",
            RetroPassive.Rekindle => core + $"每次自身护盾被击破且仍存活时，额外获得{2*scale}层余烬。",
            RetroPassive.Weave => core + $"若开战时没有可升阶的队友，改为给全体友方各{scale}层盛气。",
            RetroPassive.Nectar => core + "敌人因中毒扣血时，为能接受治疗且当前生命最低的受伤友方恢复" +
                (scale == 1 ? "等量生命" : $"扣血量的{scale}倍生命") + "，每回合限一次。",
            _ => core
        };
    }
}
