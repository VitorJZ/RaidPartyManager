using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private void DraftHeader(NesCanvas c)
        {
            bool draft = page == "starter-draft";
            int count = 0;
            foreach (var row in rows) if (row.draftOrder > 0) count++;
            string title = draft ? $"挑选队员 {count}/2" : "首战行装";
            string hint = !draft ? (Focus?.opening == null ? "手动整备" : "确认后开战") : count switch
            {
                0 => "下一位 · 前排", 1 => "下一位 · 后排", _ => "队员就绪"
            };
            c.Text(5, 2, title, Gold);
            c.Text(251 - c.Width(hint), 2, hint, Cyan);
            c.Rect(0, 15, 256, 1, 0x11);
        }

        private static string Specialty(CharacterDefinition hero) => hero.Specialty switch
        {
            RetroPassive.LightPack => "轻装盾＋赚金",
            RetroPassive.Recon => "侦察与破绽",
            RetroPassive.SharePotion => "制药与分饮",
            RetroPassive.Weave => "升阶或鼓舞",
            RetroPassive.Starlight => "带盾成长",
            RetroPassive.Nectar => "毒花回春",
            _ => BasicSpecialty(hero)
        };

        // Keep both halves of the opening passive on the small draft card.
        // The handbook uses the full definition, including limits and timing.
        private static string DraftPassive(CharacterDefinition hero) => hero.Specialty switch
        {
            RetroPassive.LightPack => "战后赚5金币，替补也算。出战时，装备不超过1件的友方开战各得3护盾。",
            RetroPassive.Recon => "存活时可查看敌阵，替补也算。出战时，开战给攻击最高的敌人各1层萎靡和破绽。",
            RetroPassive.SharePotion => "出战存活，战后得1瓶药水。每回合首瓶友方药水也惠及最靠前的另一人。",
            RetroPassive.Weave => "开战随机让1名队友本场升至2阶。若无人能升阶，全队各得1层盛气。",
            RetroPassive.Starlight => "开战获得等同特防的护盾。每回合结束，攻击力依次增加1、2、3点……",
            _ => hero.TraitText
        };

        private static string BasicSpecialty(CharacterDefinition hero) => hero.Trait switch
        {
            CharacterTrait.DamageLimit => "单次至多受7伤",
            CharacterTrait.EscalatingAttack => "越打越强",
            CharacterTrait.HealAlly => "救治队友",
            CharacterTrait.PoisonOnHit => "毒箭叠毒",
            CharacterTrait.RepeatTargetDamage => "追打增伤",
            CharacterTrait.IgnoreMagicDefense => "无视特防",
            CharacterTrait.GeneratePotion => "战后制药",
            CharacterTrait.EvolveAlly => "临时升阶",
            CharacterTrait.CopyAdvancedTrait => "复制被动",
            CharacterTrait.ChorusArmory => "全队扩栏",
            CharacterTrait.RevealEnemies => "侦察敌阵",
            CharacterTrait.FirstDamageToTarget => "首击增伤",
            CharacterTrait.GainShieldAtRoundEnd => "每轮加盾",
            CharacterTrait.GoldAtBattleEnd => "战后赚金",
            CharacterTrait.DoubleShot => "普攻连射",
            _ => hero.Reach == AttackReach.Melee ? "近战" : "远程"
        };

        private static void DrawDraftCandidate(NesCanvas c, float time, Cell tile, DeskControl row, int paper, bool here)
        {
            int x = tile.X, y = tile.Y;
            var hero = row.starter;
            RetroCast.Draw(c, hero.Id, hero.Name, x + 22, y + 41, 31, false, time, walking: row.selected);
            c.Text(x + 43, y + 3, Fit(hero.Name, 12), paper);
            c.Text(x + 43, y + 18, AdventureFlow.ProfessionName(hero.Profession), Cyan);
            if (row.selected) c.Text(x + 78, y + 18, row.draftOrder == 1 ? "前排" : "后排", Gold);
            c.Text(x + 43, y + 33, Specialty(hero), row.disabled ? Grey : Paper);
            if (here) Cursor(c, x + 1, y + 18, Gold);
        }

        private string DraftDetail(DeskControl row)
        {
            if (row.starter is { } hero)
            {
                var s = hero.BaseStats;
                return $"攻{s.Attack}  防{s.Defense}  特防{s.SpecialDefense}  HP{s.Health}\n被动：{DraftPassive(hero)}";
            }
            if (row.element == "return-main-menu") return "返回主菜单，本次选人不保留。";
            var front = rows.Find(r => r.draftOrder == 1)?.starter;
            var back = rows.Find(r => r.draftOrder == 2)?.starter;
            return Line("前排", front) + "\n" + Line("后排", back);

            static string Line(string position, CharacterDefinition unit) => unit == null
                ? position + "  —"
                : $"{position}  {unit.Name}  {Specialty(unit)}";
        }

        private void DrawPacking(NesCanvas c, float time)
        {
            c.Window(0, 16, 256, 141);
            foreach (var tile in grid)
            {
                var choice = rows[tile.I];
                var kit = choice.opening;
                bool here = tile.I == index;
                int y = tile.Y;
                c.Rect(6, y, 244, 32, here ? 0x01 : Ink);
                if (here) Cursor(c, 8, y + 9, Gold);
                c.Text(19, y + 2, (tile.I + 1).ToString(), Cyan);
                c.Text(31, y + 2, choice.label, here ? Gold : Paper);
                c.Text(19, y + 17, kit?.Pitch ?? "随机两件", here ? Paper : Grey);
                for (int j = 0; j < 2; j++)
                {
                    int x = 174 + 40*j;
                    if (kit != null) RetroItems.Draw(c, kit.Items[j].Name, x, y, 2);
                    else
                    {
                        c.Window(x + 3, y + 3, 26, 26, here ? Gold : Grey);
                        c.Text(x + 10, y + 4, "?", here ? Gold : Grey, 2);
                    }
                }
            }
            c.Window(0, 157, 256, 66, Cyan);
            var plan = Focus.opening;
            for (int n = 0; n < 2; n++)
            {
                var hero = state.starters[n];
                int y = 162 + 29*n;
                RetroCast.Draw(c, hero.Id, hero.Name, 22, y + 25, 23, false, time + .2f*n, walking: plan != null);
                c.Text(39, y + 6, hero.Name, Gold);
                int x = 111;
                if (plan != null)
                    for (int i = 0; i < 2; i++)
                    {
                        if (plan.Owners[i] != n) continue;
                        string name = plan.Items[i].Name;
                        c.Text(x, y + 6, name, Paper);
                        x += c.Width(name) + 8;
                    }
                if (x == 111) c.Text(x, y + 6, plan == null ? "手动整备" : "未装备", Grey);
            }
        }
    }
}
