using UnityEngine;
using Game.Features.Crafting.Data;
using Game.Features.Crafting.Views;
using Game.Shared;

namespace Game.Features.Crafting.Systems
{
    /// <summary>
    /// A workbench, forge, cooking pot... Put it on an object with a trigger collider; the player presses E
    /// near it to open the crafting window with the recipes you list here.
    /// </summary>
    public class CraftingStation : MonoBehaviour
    {
        private const KeyCode InteractKey = KeyCode.E;

        [SerializeField] private string _stationName = "Bàn chế tạo";
        [SerializeField] private RecipeData[] _recipes = new RecipeData[0];

        private bool _isPlayerNear;

        public string StationName => _stationName;
        public RecipeData[] Recipes => _recipes;

        private void Update()
        {
            if (!_isPlayerNear || !Input.GetKeyDown(InteractKey))
                return;

            CraftingView view = CraftingView.Instance;
            if (view == null)
            {
                Debug.LogWarning("CraftingStation: no CraftingView.");
                return;
            }

            if (view.IsOpenFor(this))
                view.Close();
            else
                view.Open(this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag(GameTags.Player))
                _isPlayerNear = true;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!other.CompareTag(GameTags.Player))
                return;

            _isPlayerNear = false;
            CloseIfOpenForThis();
        }

        private void OnDisable()
        {
            _isPlayerNear = false;
            CloseIfOpenForThis();
        }

        private void CloseIfOpenForThis()
        {
            CraftingView view = CraftingView.Instance;
            if (view != null && view.IsOpenFor(this))
                view.Close();
        }
    }
}
