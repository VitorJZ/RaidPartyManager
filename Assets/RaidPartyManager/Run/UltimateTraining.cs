using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Run
{
    public sealed partial class PartyRun
    {
        public static bool TrainingPair(MemberView first, MemberView second) =>
            first != null && second != null && first.Id != second.Id && !first.IsAway && !second.IsAway &&
            first.Character.CanSuperTrain && second.Character.CanSuperTrain && first.Character.Id == second.Character.Id;

        public static SkillBookDefinition[] TrainingSkills(IEnumerable<SkillBookDefinition> first,
            IEnumerable<SkillBookDefinition> second) => first.Concat(second).Where(skill => skill != null)
            .GroupBy(skill => skill.CatalogId).Select(group => group.OrderByDescending(skill => skill.Quality).First()).ToArray();

        private string EquippedSeal(Member member) => member?.Slots.FirstOrDefault(id => id != null &&
            inventory.TryGetValue(id, out var item) && item.Definition.Effect == EquipmentEffect.TwinSeal);

        public bool CanTrainWithSeal(MemberView member) => member != null && member.Character.Stage is 1 or 2 &&
            !member.IsAway && EquippedSeal(FindMember(member.Id)) != null;

        public bool TrySuperTrain(string firstId, string secondId, IReadOnlyList<string> skills)
        {
            var a = FindMember(firstId);
            var b = FindMember(secondId);
            bool solo = a != null && a == b;
            string seal = solo ? EquippedSeal(a) : null;
            if (activeBattle != null || a == null || b == null || solo && seal == null || a.IsAway || b.IsAway ||
                a.Character.IsSuper || !solo && (!a.Character.CanSuperTrain || !b.Character.CanSuperTrain) || a.Character.Id != b.Character.Id || Gold < SuperTraining.Fee)
                return false;
            var pool = TrainingSkills(a.LearnedSkills, b.LearnedSkills);
            int count = Math.Min(2, pool.Length);
            if (skills == null || skills.Count != count || skills.Distinct().Count() != count ||
                skills.Any(id => !pool.Any(book => book.Id == id))) return false;
            var chosen = skills.Select(id => pool.First(book => book.Id == id)).ToArray();

            // Keep permanent gains. Equipment, position and other members' auras are reapplied by the normal loadout.
            var left = a.Attributes;
            var right = b.Attributes;
            var highest = new EmployeeAttributes {
                Loyalty = Math.Max(left.Loyalty, right.Loyalty), Obedience = Math.Max(left.Obedience, right.Obedience),
                PayPreference = Math.Max(left.PayPreference, right.PayPreference), PlayingTime = Math.Max(left.PlayingTime, right.PlayingTime),
                Satisfaction = Math.Max(left.Satisfaction, right.Satisfaction), Hardiness = Math.Max(left.Hardiness, right.Hardiness)
            };
            var both = left.Bonus + right.Bonus;
            var once = highest.Bonus;
            var baseStats = a.Character.BaseStats + b.Character.BaseStats + b.Training.Bonus +
                new Stats(both.Attack - once.Attack, both.Defense - once.Defense, both.SpecialDefense - once.SpecialDefense, both.Health - once.Health);
            var product = SuperTraining.Form(a.Character, baseStats);
            if (!TrySpendGold(SuperTraining.Fee, "终极训练 · " + product.Name)) return false;
            a.Character = product;
            a.PermanentAttack += b.PermanentAttack;
            a.PermanentHealth += b.PermanentHealth;
            a.InheritedEnergy += b.Training.Energy + left.BonusEnergy + right.BonusEnergy - highest.BonusEnergy;
            a.Attributes = highest;
            a.SecondTrait = b.Trait;
            a.Position ??= b.Position;
            if (solo)
            {
                a.Slots[Array.IndexOf(a.Slots, seal)] = null;
                inventory.Remove(seal);
            }
            else
            {
                long donorWages = WageBalance(b);
                PayrollDebt += donorWages - b.UnpaidWages - (b.Contract?.Arrears ?? 0);
                a.UnpaidWages += donorWages;
                members.Remove(b);
            }
            Array.Clear(a.LearnedSkills, 0, a.LearnedSkills.Length);
            Array.Copy(chosen, a.LearnedSkills, chosen.Length);
            RefreshEquipmentSlots();
            a.Health = PersonalStats(a).Health;
            Remember(a, EmployeeThought.Promotion, product.Name);
            RefreshEmployeeGoals(a);
            return true;
        }
    }
}
