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
    public sealed class GameLoadService
    {
        private readonly ISaveStorage _storage;

        public GameLoadService(ISaveStorage storage)
        {
            _storage = storage;
        }

        /// <summary>Restores player and inventory from the save file. Returns false when there is no usable save.</summary>
        public bool TryRestoreFromSave(IPlayerState player, IInventoryState inventory, IQuestState quests, ISkillState skills, IRecipeState recipes, IEquipmentState equipment)
        {
            if (!_storage.TryLoad(out GameData data))
            {
                Debug.LogWarning("No save file or invalid data; using scene defaults.");
                // Still build the (empty) inventory so a new game can receive items.
                RestoreInventory(inventory, null);
                quests?.RestoreQuests(null);
                skills?.RestoreSkills(null);
                recipes?.RestoreRecipes(null);
                equipment?.RestoreEquipment(null);
                return false;
            }

            RestorePlayer(player, data.player);
            RestoreInventory(inventory, data.inventory);
            quests?.RestoreQuests(data.quests);
            skills?.RestoreSkills(data.skills);
            recipes?.RestoreRecipes(data.recipes);
            equipment?.RestoreEquipment(data.equipped);
            return true;
        }

        private static void RestorePlayer(IPlayerState player, PlayerData playerData)
        {
            if (player == null)
            {
                Debug.LogWarning("LoadGame: player is null.");
                return;
            }

            playerData.ApplyTo(player);
        }

        private static void RestoreInventory(IInventoryState inventory, InventoryItemData[] inventoryData)
        {
            if (inventory == null)
            {
                Debug.LogWarning("LoadGame: inventory is null; inventory not restored.");
                return;
            }

            inventory.RestoreInventory(inventoryData);
        }
    }
}
