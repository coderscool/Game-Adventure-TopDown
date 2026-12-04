using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Combat.Model;
using Game.Features.Combat.Systems;
using Game.Features.Skills.Data;
using Game.Features.Skills.Systems;
using Game.Features.SkillEffects.Views;

namespace Game.Features.SkillEffects.Systems
{
    /// <summary>
    /// Connects skills to the game: keys 1-4 use the hotbar skills, and each used skill does its effect.
    /// It creates itself (together with the hotbar and the skill panel), so no scene setup is needed.
    /// </summary>
    public class SkillRunner : MonoBehaviour
    {
        private const float SlashKnockback = 7f;
        private const float SlashFxSeconds = 0.18f;
        private static readonly Color SlashColor = new Color(0.4f, 0.9f, 1f, 0.6f);
        private static readonly Color HealTint = new Color(0.5f, 1f, 0.6f, 1f);

        private static readonly KeyCode[] HotbarKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindFirstObjectByType<SkillRunner>() != null)
                return;

            var root = new GameObject("SkillRuntime");
            DontDestroyOnLoad(root);

            root.AddComponent<SkillRunner>();
            root.AddComponent<SkillHudView>();
            root.AddComponent<SkillPanelView>();
        }

        private void OnEnable()
        {
            if (SkillManager.Instance != null)
                SkillManager.Instance.SkillUsed += OnSkillUsed;
        }

        private void OnDisable()
        {
            if (SkillManager.Instance != null)
                SkillManager.Instance.SkillUsed -= OnSkillUsed;
        }

        private void Update()
        {
            SkillManager manager = SkillManager.Instance;
            if (manager == null)
                return;

            for (int i = 0; i < HotbarKeys.Length; i++)
            {
                if (Input.GetKeyDown(HotbarKeys[i]))
                    manager.TryUseSlot(i);
            }
        }

        private void OnSkillUsed(SkillData skill, int level)
        {
            Player player = Player.Instance;
            if (player == null)
                return;

            SkillLevel numbers = skill.GetLevel(level);

            switch (skill.Effect)
            {
                case SkillEffectKind.WideSlash:
                    DoWideSlash(player, numbers);
                    break;

                case SkillEffectKind.Heal:
                    player.Heal(numbers.Power);
                    SpriteFlasher flasher = player.GetComponent<SpriteFlasher>();
                    if (flasher != null)
                        flasher.Flash(HealTint, 0.3f);
                    break;
            }
        }

        private void DoWideSlash(Player player, SkillLevel numbers)
        {
            var movement = player.GetComponent<Movement>();
            Vector2 direction = movement != null && movement.Facing.sqrMagnitude > 0.01f ? movement.Facing.normalized : Vector2.down;

            float length = Mathf.Max(0.5f, numbers.Range);
            float width = length * 0.9f;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Vector2 center = (Vector2)player.transform.position + direction * (length * 0.5f);

            foreach (Collider2D collider in Physics2D.OverlapBoxAll(center, new Vector2(length, width), angle))
            {
                IDamageable target = collider.GetComponentInParent<IDamageable>();

                if (target == null || target.Team == DamageTeam.Player || !target.IsAlive)
                    continue;

                target.TakeHit(new HitInfo(numbers.Power, direction, SlashKnockback, DamageTeam.Player));
            }

            if (movement != null)
                movement.LockInput(0.2f);

            ShowSlashFx(center, angle, new Vector3(length, width, 1f));
        }

        private static void ShowSlashFx(Vector2 center, float angle, Vector3 scale)
        {
            var fx = new GameObject("SkillSlashFx");
            fx.transform.position = center;
            fx.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            fx.transform.localScale = scale;

            var renderer = fx.AddComponent<SpriteRenderer>();
            renderer.sprite = PlaceholderSprites.Square;
            renderer.color = SlashColor;
            renderer.sortingLayerName = "Characters";
            renderer.sortingOrder = 30000;

            Destroy(fx, SlashFxSeconds);
        }
    }
}
