using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Run
{
    public static class BossSpoils
    {
        public static (EquipmentDefinition[] Choices, EquipmentDefinition[] Equipment) Roll(string bossId,
            IEnumerable<EquipmentDefinition> catalogue, Random random, PartyRun retroParty = null)
        {
            var items = catalogue.GroupBy(item => item.Id).Select(group => group.First()).ToArray();
            var choices = items.Where(item => item.BossExclusive && item.RewardBossId == bossId)
                .OrderBy(item => item is SkillBookDefinition).ToArray();
            if (choices.Length != 2 || choices.Count(item => item is SkillBookDefinition) != 1)
                throw new InvalidOperationException($"Missing equipment or skill book reward for {bossId}.");

            bool hunt = BloodMoonHunt.IsBoss(bossId);
            var stock = items.Where(item => item.CanDropInBattle && !item.IsPotion &&
                item.Effect != EquipmentEffect.RecruitmentNotice && item is not SkillBookDefinition &&
                (!hunt || item.Tier <= 2)).ToList();
            int count = hunt ? 3 : 1;
            if (stock.Count < count) throw new InvalidOperationException("Not enough distinct boss reward equipment.");
            var picked = new EquipmentDefinition[count];
            for (int i = 0; i < count; i++)
            {
                int roll = random.Next(100);
                int t0 = retroParty != null ? hunt ? 22 : 16 : hunt ? 20 : 15;
                int tier = roll < t0 ? 0 : roll < t0 + (retroParty != null ? 40 : 30) ? 1 : 2;
                var pool = stock.Where(item => Math.Min(item.Tier, 2) == tier).ToList();
                if (pool.Count == 0) pool = stock;
                picked[i] = retroParty == null ? pool[random.Next(pool.Count)] : RetroLoot.Pick(retroParty, pool, random);
                stock.Remove(picked[i]);
            }
            return (choices, picked);
        }
    }
}
