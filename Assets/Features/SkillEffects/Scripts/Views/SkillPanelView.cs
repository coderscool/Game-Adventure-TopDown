using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Features.Character.Model;
using Game.Features.Character.Systems;
using Game.Features.Combat.Systems;
using Game.Features.Skills.Data;
using Game.Features.Skills.Systems;
using Game.Shared;

namespace Game.Features.SkillEffects.Views
{
    /// <summary>
    /// The skill window (press K): lists every skill with buttons to unlock it, upgrade it, and move it
    /// between hotbar slots. Built in code, so it needs no prefab.
    /// </summary>
    public class SkillPanelView : MonoBehaviour
    {
        private const KeyCode ToggleKey = KeyCode.K;
        private const int CanvasSortOrder = 45;

        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.94f);
        private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color ButtonColor = new Color(0.2f, 0.45f, 0.7f, 1f);
        private static readonly Color DisabledColor = new Color(0.3f, 0.3f, 0.3f, 1f);

        private GameObject _panel;
        private RectTransform _content;
        private TMP_Text _levelText;
        private TMP_Text _pointsText;
        private readonly TMP_Text[] _statLabels = new TMP_Text[3];
        private readonly Button[] _statButtons = new Button[3];
        private TMP_Text _messageText;
        private bool _dirty = true;
        private string _shownStats = string.Empty;

        private void Awake()
        {
            Build();
            _panel.SetActive(false);
        }

        private void OnEnable()
        {
            SkillManager manager = SkillManager.Instance;
            if (manager == null)
                return;

            manager.Changed += MarkDirty;
            manager.MessageRaised += ShowMessage;

            if (Player.Instance != null)
                Player.Instance.LeveledUp += OnLeveledUp;
        }

        private void OnDisable()
        {
            SkillManager manager = SkillManager.Instance;
            if (manager == null)
                return;

            manager.Changed -= MarkDirty;
            manager.MessageRaised -= ShowMessage;

            if (Player.Instance != null)
                Player.Instance.LeveledUp -= OnLeveledUp;
        }

        private void OnLeveledUp(int level)
        {
            ShowMessage($"Lên cấp {level}!");
            _dirty = true;
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                _panel.SetActive(!_panel.activeSelf);
                _dirty = true;
            }

            if (!_panel.activeSelf)
                return;

            Player player = Player.Instance;
            if (player != null && StatsKey(player) != _shownStats)
                _dirty = true;

            if (_dirty)
            {
                _dirty = false;
                Rebuild(player);
            }
        }

        private static string StatsKey(Player player)
        {
            return $"{player.Level}|{player.Exp}|{player.UnlockPoints}|{player.UpgradePoints}|{player.MaxHp}|{player.MaxEnergy}|{player.MaxSpirit}";
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void ShowMessage(string message)
        {
            if (_messageText != null)
                _messageText.text = message;
        }

        private void Rebuild(Player player)
        {
            if (player != null)
            {
                _shownStats = StatsKey(player);

                string expText = player.ExpToNextLevel > 0 ? $"{player.Exp}/{player.ExpToNextLevel}" : "tối đa";
                _levelText.text = $"Cấp {player.Level}      Kinh nghiệm: {expText}";
                _pointsText.text = $"Điểm mở khóa (kỹ năng): {player.UnlockPoints}      Điểm nâng cấp (chỉ số): {player.UpgradePoints}";

                RefreshStatButton(0, "Máu", player.MaxHp, player, PlayerStat.Hp);
                RefreshStatButton(1, "Năng lượng", player.MaxEnergy, player, PlayerStat.Energy);
                RefreshStatButton(2, "Tinh thần", player.MaxSpirit, player, PlayerStat.Spirit);
            }

            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            SkillManager manager = SkillManager.Instance;
            if (manager == null)
                return;

            foreach (SkillData skill in manager.Catalog)
                BuildRow(manager, skill);
        }

        private void RefreshStatButton(int index, string name, float value, Player player, PlayerStat stat)
        {
            _statLabels[index].text = $"+ {name}  ({value:0} → {value + player.GainPerPoint(stat):0})";
            SetEnabled(_statButtons[index], player.UpgradePoints > 0);
        }

        private void BuildRow(SkillManager manager, SkillData skill)
        {
            Image row = UiFactory.CreateImage(_content, "Row_" + skill.SkillId, RowColor, PlaceholderSprites.Square);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;

            int level = manager.GetLevel(skill);
            bool unlocked = level > 0;

            TMP_Text info = UiFactory.CreateText(row.transform, "Info", BuildInfo(manager, skill, level), 22f, TextAlignmentOptions.TopLeft, Color.white);
            UiFactory.Stretch(info.rectTransform, 14f, 8f, 250f, 8f);

            // Main button: unlock, upgrade or maxed.
            TextMeshProUGUI label;
            Button main = UiFactory.CreateButton(row.transform, "Main", string.Empty, ButtonColor, PlaceholderSprites.Square, out label);
            PlaceRight(main.GetComponent<RectTransform>(), 0);

            if (!unlocked)
            {
                label.text = $"Mở khóa ({skill.UnlockCost})";
                SetEnabled(main, manager.CanUnlock(skill));
                main.onClick.AddListener(() => manager.TryUnlock(skill));
            }
            else if (manager.NextUpgradeCost(skill) < 0)
            {
                label.text = "Tối đa";
                SetEnabled(main, false);
            }
            else
            {
                label.text = $"Nâng cấp ({manager.NextUpgradeCost(skill)})";
                SetEnabled(main, manager.CanUpgrade(skill));
                main.onClick.AddListener(() => manager.TryUpgrade(skill));
            }

            // Hotbar button.
            if (unlocked)
            {
                int slot = manager.GetSlotOf(skill);
                TextMeshProUGUI slotLabel;
                Button slotButton = UiFactory.CreateButton(row.transform, "Slot", slot >= 0 ? $"Phím {slot + 1}" : "Không gán", ButtonColor, PlaceholderSprites.Square, out slotLabel);
                PlaceRight(slotButton.GetComponent<RectTransform>(), 1);
                slotButton.onClick.AddListener(() => manager.CycleSlot(skill));
            }
        }

        private static string BuildInfo(SkillManager manager, SkillData skill, int level)
        {
            var builder = new StringBuilder();
            builder.Append(skill.DisplayName);
            builder.Append(level > 0 ? $"   Cấp {level}/{skill.MaxLevel}" : "   (chưa mở khóa)");

            if (!string.IsNullOrEmpty(skill.Description))
                builder.Append("\n<size=18><color=#B8C0CC>").Append(skill.Description).Append("</color></size>");

            SkillLevel numbers = skill.GetLevel(Mathf.Max(1, level));
            string resource = skill.Resource == SkillResource.Energy ? "Năng lượng" : "Tinh thần";
            builder.Append($"\n<size=18>Sức mạnh {numbers.Power:0.#}  |  {resource} {numbers.ResourceCost:0.#}  |  Hồi {numbers.CooldownSeconds:0.#}s</size>");
            return builder.ToString();
        }

        private static void PlaceRight(RectTransform rect, int index)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 44f);
            rect.anchoredPosition = new Vector2(-14f, index == 0 ? 26f : -26f);
        }

        private static void SetEnabled(Button button, bool enabled)
        {
            button.interactable = enabled;
            button.targetGraphic.color = enabled ? ButtonColor : DisabledColor;
        }

        private void Build()
        {
            Canvas canvas = UiFactory.CreateCanvas(transform, "SkillPanelCanvas", CanvasSortOrder);

            Image panel = UiFactory.CreateImage(canvas.transform, "Panel", PanelColor, PlaceholderSprites.Square);
            panel.raycastTarget = true;
            _panel = panel.gameObject;

            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(900f, 700f);

            TMP_Text title = UiFactory.CreateText(panel.transform, "Title", "Kỹ năng   (K để đóng)", 32f, TextAlignmentOptions.TopLeft, Color.white);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(-40f, 44f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -16f);

            _levelText = UiFactory.CreateText(panel.transform, "Level", string.Empty, 26f, TextAlignmentOptions.TopLeft, new Color(0.6f, 0.9f, 1f));
            _levelText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _levelText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _levelText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _levelText.rectTransform.sizeDelta = new Vector2(-40f, 34f);
            _levelText.rectTransform.anchoredPosition = new Vector2(0f, -62f);

            _pointsText = UiFactory.CreateText(panel.transform, "Points", string.Empty, 22f, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.5f));
            _pointsText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _pointsText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _pointsText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _pointsText.rectTransform.sizeDelta = new Vector2(-40f, 32f);
            _pointsText.rectTransform.anchoredPosition = new Vector2(0f, -98f);

            // Three buttons that spend upgrade points on maximum health, energy and spirit.
            PlayerStat[] stats = { PlayerStat.Hp, PlayerStat.Energy, PlayerStat.Spirit };
            for (int i = 0; i < stats.Length; i++)
            {
                PlayerStat stat = stats[i];

                TextMeshProUGUI statLabel;
                Button statButton = UiFactory.CreateButton(panel.transform, "Stat" + stat, string.Empty, ButtonColor, PlaceholderSprites.Square, out statLabel);
                statLabel.fontSize = 20f;

                RectTransform statRect = statButton.GetComponent<RectTransform>();
                statRect.anchorMin = statRect.anchorMax = new Vector2(0f, 1f);
                statRect.pivot = new Vector2(0f, 1f);
                statRect.sizeDelta = new Vector2(270f, 44f);
                statRect.anchoredPosition = new Vector2(20f + i * 285f, -136f);

                statButton.onClick.AddListener(() =>
                {
                    Player player = Player.Instance;
                    if (player != null && player.TryUpgradeStat(stat))
                        _dirty = true;
                });

                _statLabels[i] = statLabel;
                _statButtons[i] = statButton;
            }

            _messageText = UiFactory.CreateText(panel.transform, "Message", string.Empty, 20f, TextAlignmentOptions.BottomLeft, new Color(0.7f, 1f, 0.7f));
            _messageText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _messageText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _messageText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _messageText.rectTransform.sizeDelta = new Vector2(-40f, 32f);
            _messageText.rectTransform.anchoredPosition = new Vector2(0f, 10f);

            // Scrolling list.
            RectTransform viewport = UiFactory.CreateRect(panel.transform, "Viewport");
            UiFactory.Stretch(viewport, 20f, 192f, 20f, 50f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = Color.clear;

            _content = UiFactory.CreateRect(viewport, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
        }
    }
}
