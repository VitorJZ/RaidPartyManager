using System.Linq;
using RaidPartyManager.Domain;

namespace RaidPartyManager.Presentation
{
    internal sealed partial class RetroScreen
    {
        private int storedCount, usedCount;
        private bool offerIsBook;

        // Only surface facts about this exact item and quality.
        private void CountOwned(EquipmentDefinition offer)
        {
            storedCount = usedCount = 0;
            if (offer == null || AdventureFlow.Active?.Party is not { } party) return;
            offerIsBook = offer is SkillBookDefinition;
            if (offerIsBook)
            {
                storedCount = party.SkillBooks.Count(i => i.Definition.Id == offer.Id);
                usedCount = party.Members.Sum(m => m.LearnedSkills.Count(s => s?.Id == offer.Id));
            }
            else
            {
                usedCount = party.EquippedItems().Count(e => e.Item.Definition.Id == offer.Id);
                storedCount = party.Inventory.Count(i => i.Definition.Id == offer.Id) - usedCount;
            }
        }

        private void DrawOwned(NesCanvas c)
        {
            if (storedCount + usedCount <= 0) return;
            int y = 174;
            c.Window(5, y, 75, 40, 0x11);
            c.Text(13, y + 4, $"背包  {storedCount}", Paper);
            c.Text(13, y + 22, (offerIsBook ? "已学" : "穿戴") + $"  {usedCount}", Cyan);
        }
    }
}
