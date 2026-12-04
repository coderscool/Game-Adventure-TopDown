using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Features.Combat.Systems;
using Game.Features.Skills.Data;
using Game.Features.Skills.Systems;
using Game.Shared;

namespace Game.Features.SkillEffects.Views
{
    /// <summary>The four hotbar slots at the bottom of the screen: skill, key, level and cooldown.</summary>
    public class SkillHudView : MonoBehaviour
    {
        private const int CanvasSortOrder = 40;
        private const float SlotSize = 76f;
        private const float SlotSpacing = 8f;

        private static readonly Color SlotColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color CooldownColor = new Color(0f, 0f, 0f, 0.65f);

        private sealed class Slot
        {
            public Image Icon;
            public TMP_Text Name;
            public TMP_Text Level;
            public Image Cooldown;
        }

        private readonly Slot[] _slots = new Slot[SkillManager.HotbarSize];
        private bool _dirty = true;

        private void Awake()
        {
            Build();
        }

        private void OnEnable()
        {
            if (SkillManager.Instance != null)
                SkillManager.Instance.Changed += MarkDirty;

            _dirty = true;
        }

        private void OnDisable()
        {
            if (SkillManager.Instance != null)
                SkillManager.Instance.Changed -= MarkDirty;
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void Update()
        {
            SkillManager manager = SkillManager.Instance;
            if (manager == null)
                return;

            if (_dirty)
            {
                _dirty = false;
                RefreshSlots(manager);
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                SkillData skill = manager.GetSlotSkill(i);
                float total = manager.CooldownTotal(skill);
                float remaining = manager.CooldownRemaining(skill);

                _slots[i].Cooldown.fillAmount = skill != null && total > 0f ? remaining / total : 0f;
            }
        }

        private void RefreshSlots(SkillManager manager)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                SkillData skill = manager.GetSlotSkill(i);
                Slot slot = _slots[i];

                slot.Icon.sprite = skill != null && skill.Icon != null ? skill.Icon : PlaceholderSprites.Square;
                slot.Icon.color = skill == null ? Color.clear : (skill.Icon != null ? Color.white : new Color(0.3f, 0.6f, 0.9f, 1f));
                slot.Name.text = skill != null && skill.Icon == null ? skill.DisplayName : string.Empty;
                slot.Level.text = skill != null ? "Lv" + manager.GetLevel(skill) : string.Empty;
            }
        }

        private void Build()
        {
            Canvas canvas = UiFactory.CreateCanvas(transform, "SkillHudCanvas", CanvasSortOrder);

            RectTransform bar = UiFactory.CreateRect(canvas.transform, "Hotbar");
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 24f);

            float totalWidth = _slots.Length * SlotSize + (_slots.Length - 1) * SlotSpacing;
            bar.sizeDelta = new Vector2(totalWidth, SlotSize);

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = BuildSlot(bar, i);
            }
        }

        private Slot BuildSlot(RectTransform parent, int index)
        {
            Image back = UiFactory.CreateImage(parent, "Slot" + (index + 1), SlotColor, PlaceholderSprites.Square);
            RectTransform rect = back.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            rect.anchoredPosition = new Vector2(index * (SlotSize + SlotSpacing), 0f);

            var slot = new Slot();

            slot.Icon = UiFactory.CreateImage(back.transform, "Icon", Color.clear, PlaceholderSprites.Square);
            UiFactory.Stretch(slot.Icon.rectTransform, 8f, 8f, 8f, 8f);

            slot.Name = UiFactory.CreateText(back.transform, "Name", string.Empty, 15f, TextAlignmentOptions.Center, Color.white);
            UiFactory.Stretch(slot.Name.rectTransform, 4f, 20f, 4f, 4f);

            slot.Cooldown = UiFactory.CreateImage(back.transform, "Cooldown", CooldownColor, PlaceholderSprites.Square);
            UiFactory.Stretch(slot.Cooldown.rectTransform, 0f, 0f, 0f, 0f);
            slot.Cooldown.type = Image.Type.Filled;
            slot.Cooldown.fillMethod = Image.FillMethod.Vertical;
            slot.Cooldown.fillOrigin = (int)Image.OriginVertical.Top;
            slot.Cooldown.fillAmount = 0f;

            TMP_Text key = UiFactory.CreateText(back.transform, "Key", (index + 1).ToString(), 18f, TextAlignmentOptions.TopLeft, Color.white);
            UiFactory.Stretch(key.rectTransform, 5f, 2f, 0f, 0f);

            slot.Level = UiFactory.CreateText(back.transform, "Level", string.Empty, 15f, TextAlignmentOptions.BottomRight, Color.yellow);
            UiFactory.Stretch(slot.Level.rectTransform, 0f, 0f, 5f, 2f);

            return slot;
        }
    }
}
