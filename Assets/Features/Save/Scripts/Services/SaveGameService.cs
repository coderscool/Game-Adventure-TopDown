using UnityEngine;
using Game.Features.Character.Model;
using Game.Features.Crafting.Interfaces;
using Game.Features.Equipment.Interfaces;
using Game.Features.Inventory.Data;
using Game.Features.Inventory.Interfaces;
using Game.Features.Quest.Interfaces;
using Game.Features.Save.Data;
using Game.Features.Save.Interfaces;
using Game.Features.Skills.Interfaces;

namespace Game.Features.Save.Services
{
    public sealed class SaveGameService
    {
        private readonly ISaveStorage _storage;

        public SaveGameService(ISaveStorage storage)
        {
            _storage = storage;
        }

        public bool TrySave(IPlayerState player, IInventoryState inventory, IQuestState quests, ISkillState skills, IRecipeState recipes, IEquipmentState equipment)
        {
            if (player == null)
            {
                Debug.LogWarning("SaveGame: player is null.");
                return false;
            }

            var data = new GameData
            {
                player = new PlayerData(player),
                inventory = inventory != null ? inventory.CaptureInventory() : new InventoryItemData[0],
                quests = quests != null ? quests.CaptureQuests() : null,
                skills = skills != null ? skills.CaptureSkills() : null,
                recipes = recipes != null ? recipes.CaptureRecipes() : null,
                equipped = equipment != null ? equipment.CaptureEquipment() : string.Empty
            };

            return _storage.TrySave(data);
        }
    }
}
