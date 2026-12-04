using System;
using GameFoundation.Combat;
using System.Collections.Generic;
using System.Globalization;
using GameFoundation.Base;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using UnityEngine;

namespace GameFoundation.UI
{
    public enum UnitStat
    {
        Health, PhysicalDamage, FireDamage, IceDamage, MagicDamage, AttackRate, AttackInterval,
        AttackRange, MovementSpeed, DetectionRange, PhysicalResistance, FireResistance,
        IceResistance, MagicResistance, Regeneration, RegenerationDelay, PortalHealing, Retreat, Food, TargetPriority, Defense, Armor, Dps, ElectricDamage, ElectricResistance
    }

    [Serializable]
    public sealed class UnitStatPresentation
    {
        public UnitStat stat;
        public string labelKey;
        public string fallbackLabel;
        public Sprite icon;
        public bool hideWhenZero;
    }

    /// <summary>Shared, inspector-authored unit card. Reads combat components, never owns combat values.</summary>
    public sealed class UnitDescriptionView : MonoBehaviour
    {
        [Header("Данные и порядок характеристик")]
        [SerializeField] private UnitDescriptionDefinition definition;
        [SerializeField] private UnitStatPresentation[] stats;
        [SerializeField] private bool showFoodStat = true;
        [Header("Общая карточка")]
        [SerializeField] private UnityEngine.UI.Text title;
        [SerializeField] private UnityEngine.UI.Text role;
        [SerializeField] private UnityEngine.UI.Text description;
        [SerializeField] private UnityEngine.UI.Text progress;
        [SerializeField] private UnityEngine.UI.Text footer;
        [SerializeField] private UnityEngine.UI.Image portrait;
        [SerializeField] private UnityEngine.UI.ScrollRect scroll;
        [SerializeField] private RectTransform rows;
        [SerializeField] private UnitStatRowView rowTemplate;
        [Header("Цвета")]
        [SerializeField] private Color normalColor = new(.94f, .91f, .82f);
        [SerializeField] private Color positiveColor = new(.55f, .85f, .54f);
        [SerializeField] private Color criticalColor = new(1f, .38f, .37f);
        [SerializeField] private Color mutedColor = new(.66f, .62f, .69f);
        [SerializeField] private Color stripeColor = new(.32f, .27f, .36f, .23f);
        [SerializeField, Min(.05f)] private float refreshInterval = .2f;

        [SerializeField, HideInInspector] private List<UnitStatRowView> rowViews = new();
        [SerializeField] private MilitaryStarsView enemyLevelStars;
        private MilitaryProfile profile;
        private GameObject liveUnit;
        private Health health;
        private Combatant combat;
        private EnemyMovement movement;
        private EnemyAI melee;
        private EnemyAI_Ranged ranged;
        private GlobalStats healthStats, movementStats, damageStats;
        private LocalizationService localization;
        private float nextRefresh;
        private float visibleRowsHeight;
        private float authoredBottomInset = -1;
        [SerializeField] private bool fitHeightToContent = true;
        internal void UseFixedHeight() => fitHeightToContent = false;
        public UnitDescriptionDefinition Definition => definition;

        public Sprite StatIcon(UnitStat stat)
        {
            if (stats != null)
                foreach (var entry in stats)
                    if (entry != null && entry.stat == stat) return entry.icon;
            return null;
        }

        public void PresentStat(UnitStatRowView row, Sprite icon, string label, string value, int index, bool resourceIcon = false)
        {
            row.Present(icon, label, value, normalColor, index % 2 == 0 ? stripeColor : Color.clear, resourceIcon);
        }

        private void OnEnable()
        {
            localization = LocalizationService.Instance;
            if (localization != null) localization.LanguageChanged += Refresh;
            CacheSources();
            Refresh();
            if (scroll != null)
            {
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }
        }
        private void OnDisable()
        {
            if (localization != null) localization.LanguageChanged -= Refresh;
        }
        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshInterval;
            Refresh();
        }
        public void Show(UnitDescriptionDefinition unit, MilitaryProfile warrior = null, GameObject deployedUnit = null)
        {
            definition = unit;
            liveUnit = deployedUnit;
            profile = warrior ?? (liveUnit != null ? liveUnit.GetComponent<MilitaryExperience>()?.Profile : null);
            CacheSources();
            Refresh();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }
        public void Scroll(float delta)
        {
            if (scroll == null || scroll.content == null || scroll.viewport == null) return;
            float excess = scroll.content.rect.height - scroll.viewport.rect.height;
            if (excess > 0f) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta * scroll.scrollSensitivity / excess);
        }
        private void CacheSources()
        {
            GameObject source = liveUnit != null ? liveUnit : definition != null ? definition.unitPrefab : null;
            combat = source != null ? source.GetComponent<Combatant>() : null;
            health = source != null ? source.GetComponent<Health>() : null;
            movement = source != null ? source.GetComponent<EnemyMovement>() : null;
            melee = source != null ? source.GetComponent<EnemyAI>() : null;
            ranged = source != null ? source.GetComponent<EnemyAI_Ranged>() : null;
            healthStats = health != null ? health.Stats : null;
            movementStats = movement != null ? movement.Stats : null;
            damageStats = ranged != null ? ranged.GetStats() : source != null ? source.GetComponent<EnemyVisuals>()?.Stats : null;
        }
        public void Refresh()
        {
            if (definition == null || rows == null || rowTemplate == null || stats == null) return;
            int stars = profile != null ? MilitaryExperienceService.Stars(profile) :
                definition.isEnemy ? 0 : RecruitTraining.StartingLevel(definition.resource);
            int enemyLevel = liveUnit != null ? liveUnit.GetComponent<EnemyLevel>()?.Level ?? 1 : AlarmSystem.Instance != null ? AlarmSystem.Instance.EnemyLevel : 1;
            float multiplier = definition.isEnemy ? EnemyLevel.MultiplierForLevel(enemyLevel) * (liveUnit != null ? EnemyLevel.EliteFactor(liveUnit.transform) : 1f) : MilitaryExperienceService.StatMultiplier(stars);
            if (enemyLevelStars != null) { enemyLevelStars.gameObject.SetActive(definition.isEnemy); enemyLevelStars.SetStars(enemyLevel, AlarmSystem.MaximumEnemyLevel); }
            if (title != null) title.text = definition.Title;
            if (role != null) role.text = definition.Role;
            if (description != null)
            {
                description.text = definition.Description;
                if (combat != null && combat.weapon != null && (combat.weapon.damageType != DamageType.Physical ||
                    combat.weapon.physicalImpact == CombatWeapon.PhysicalImpact.UseDefault))
                    description.text += "\n\n" + GameFoundation.Combat.CombatEffectText.Description(combat.weapon.damageType);
            }
            LayoutDescription();
            if (portrait != null)
            {
                portrait.enabled = definition.Portrait != null;
                ResourceIconSizing.Apply(portrait, definition.Portrait);
            }
            if (progress != null)
            {
                int earned = MilitaryExperienceService.ExperienceForLevel(stars);
                progress.text = definition.isEnemy ? string.Format(UnitDescriptionText.Get("enemy.level.detail", GameFoundation.Localization.GameText.Get("Уровень {0}/50 · без опыта")), enemyLevel) :
                    stars >= 10 ? string.Format(UnitDescriptionText.Get("military.veteran.progress", "Ветеран · уровень {0}/10 · опыт {1}"), MilitaryExperienceService.DisplayLevel(stars),
                        stars >= MilitaryExperienceService.MaximumRank ? T("maximum", "максимум") : ((profile?.experience ?? earned) - earned) + " / " + MilitaryExperienceService.ExperienceForNextStar(stars)) :
                    profile == null && stars > 0 ? string.Format(UnitDescriptionText.Get("military.training.preview", "Новый боец · уровень {0}/10"), stars) :
                    profile == null ? T("recruit", GameFoundation.Localization.GameText.Get("Новобранец · без звёзд")) :
                    string.Format(T("progress", GameFoundation.Localization.GameText.Get("Уровень {0}/10 · опыт {1}")), stars,
                        (profile.experience - earned) + " / " + MilitaryExperienceService.ExperienceForNextStar(stars));
            }
            if (footer != null)
            {
                footer.gameObject.SetActive(!definition.isEnemy);
                footer.text = definition.isEnemy ? string.Empty : UnitDescriptionText.Get("military.combat.experience", "1 опыт за секунду участия в бою с видимым врагом.\nНовый день полностью восстанавливает здоровье.");
            }

            int visible = 0;
            bool damageShown = false;
            visibleRowsHeight = 0;
            foreach (UnitStatPresentation entry in stats)
            {
                if (entry == null || IsLegacyResistance(entry.stat) || entry.stat == UnitStat.PortalHealing || entry.stat == UnitStat.Retreat) continue;
                bool damageRow = IsDamageRow(entry.stat);
                if (damageRow && damageShown) continue;
                if (entry != null && entry.stat == UnitStat.Food && !showFoodStat) continue;
                if (definition.isEnemy && entry != null && (entry.stat == UnitStat.Food || entry.stat == UnitStat.Retreat || entry.stat == UnitStat.PortalHealing)) continue;
                if (entry == null || !TryValue(entry, multiplier, out string value, out Color color)) continue;
                if (visible == rowViews.Count)
                {
                    UnitStatRowView row = Instantiate(rowTemplate, rows);
                    row.name = "Stat " + entry.stat;
                    rowViews.Add(row);
                }
                UnitStatRowView view = rowViews[visible];
                view.gameObject.SetActive(true);
                Sprite icon = entry.stat == UnitStat.Food && definition.food != null ? definition.food.resourceIcon : entry.icon;
                var layout = view.GetComponent<UnityEngine.UI.LayoutElement>();
                float rowHeight = Mathf.Max(34f, icon != null ? icon.rect.height * 2f + 6f : 34f);
                if (layout != null) layout.preferredHeight = rowHeight;
                visibleRowsHeight += rowHeight;
                if (damageRow) damageShown = true;
                string caption = damageRow ? UnitDescriptionText.Get("combat.damage", "Урон") : UnitDescriptionText.Get(entry.labelKey, entry.fallbackLabel);
                Color stripe = visible % 2 == 0 ? stripeColor : Color.clear;
                if (entry.stat == UnitStat.Defense)
                    view.PresentDefense(icon, caption, healthStats, positiveColor, criticalColor, mutedColor, stripe, combat);
                else
                    view.Present(icon, caption, value, color, stripe, entry.stat == UnitStat.Food);
                visible++;
            }
            for (int i = visible; i < rowViews.Count; i++) rowViews[i].gameObject.SetActive(false);
            var rowLayout = rows.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (rowLayout != null) visibleRowsHeight += rowLayout.padding.vertical + Mathf.Max(0, visible - 1) * rowLayout.spacing;
            if (fitHeightToContent)
            {
                var rect = (RectTransform)transform;
                float height = FitTooltipHeight();
                if (!Mathf.Approximately(rect.rect.height, height))
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
        }

        // Description wraps differently per unit and locale; move the table as one block.
        private void LayoutDescription()
        {
            if (description == null || scroll == null) return;
            var rule = transform.Find("Rule") as RectTransform;
            if (rule == null) return;
            var rect = description.rectTransform;
            QuestReadingText.Ensure(description);
            var reading = description.GetComponent<QuestReadingText>();
            reading.Refresh();
            float height = Mathf.Ceil(reading.Display.GetPreferredValues(description.text, rect.rect.width, float.PositiveInfinity).y);
            float top = rect.anchoredPosition.y + rect.rect.height * (1f - rect.pivot.y);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, top - height * (1f - rect.pivot.y));
            float target = top - height - 16f;
            float shift = target - rule.anchoredPosition.y;
            if (Mathf.Abs(shift) < .1f) return;
            rule.anchoredPosition += Vector2.up * shift;
            foreach (string name in new[] { "Table Heading", "Value Heading" })
                if (transform.Find(name) is RectTransform heading) heading.anchoredPosition += Vector2.up * shift;
            var viewport = (RectTransform)scroll.transform;
            viewport.offsetMax += Vector2.up * shift;
        }

        public float FitTooltipHeight()
        {
            if (scroll == null) return ((RectTransform)transform).rect.height;
            var viewport = (RectTransform)scroll.transform;
            if (authoredBottomInset < 0) authoredBottomInset = viewport.offsetMin.y;
            float bottom = footer != null && footer.gameObject.activeSelf ? authoredBottomInset : 26f;
            var offset = viewport.offsetMin;
            if (!Mathf.Approximately(offset.y, bottom)) { offset.y = bottom; viewport.offsetMin = offset; }
            return Mathf.Ceil(Mathf.Max(0, -viewport.offsetMax.y) + visibleRowsHeight + bottom);
        }

        private static bool IsDamageRow(UnitStat stat) => stat == UnitStat.PhysicalDamage || stat == UnitStat.FireDamage ||
            stat == UnitStat.IceDamage || stat == UnitStat.MagicDamage || stat == UnitStat.ElectricDamage;
        private static bool IsLegacyResistance(UnitStat stat) => stat == UnitStat.Defense || stat == UnitStat.PhysicalResistance ||
            stat == UnitStat.FireResistance || stat == UnitStat.IceResistance || stat == UnitStat.MagicResistance || stat == UnitStat.ElectricResistance;

        private bool TryValue(UnitStatPresentation entry, float multiplier, out string value, out Color color)
        {
            value = ""; color = normalColor;
            float number = 0f;
            float damageMultiplier = definition.isEnemy ? multiplier * (AlarmSystem.Instance?.ReinforcementDamageMultiplier ?? 1f) : multiplier;
            switch (entry.stat)
            {
                case UnitStat.Health:
                    float max = (combat!=null?combat.HealthFor(profile):(healthStats != null ? healthStats.TotalMaxHealth : 100f)) * multiplier;
                    if (definition.isEnemy) max *= liveUnit != null ? liveUnit.GetComponent<EnemyLevel>()?.WaveHealthMultiplier ?? 1f : AlarmSystem.Instance?.SpawnHealthMultiplier ?? 1f;
                    float current = liveUnit != null && health != null ? health.CurrentHealth : max * MilitaryExperienceService.HealthPercent(profile);
                    value = N(current) + " / " + N(max);
                    color = current < max * .25f ? criticalColor : current < max ? normalColor : positiveColor;
                    return true;
                case UnitStat.PhysicalDamage: case UnitStat.FireDamage: case UnitStat.IceDamage: case UnitStat.MagicDamage: case UnitStat.ElectricDamage:
                    if (combat != null && combat.weapon != null) number = combat.DamageFor(profile) * damageMultiplier;
                    else number = (damageStats != null ? damageStats.UnifiedDamage : 0) * damageMultiplier;
                    value = N(number); break;
                case UnitStat.AttackRate:
                    // Attacks per second is the reciprocal of the base interval, with the level bonus applied.
                    value = N(1f / Cooldown(multiplier)) + T("per_second", GameFoundation.Localization.GameText.Get(" / с")); return true;
                case UnitStat.AttackInterval:
                    float variation = ranged != null ? ranged.CooldownVariation : melee != null ? melee.CooldownVariation / multiplier : 0f;
                    value = Range(Mathf.Max(.05f, Cooldown(multiplier) - variation), Cooldown(multiplier) + variation) + T("seconds", GameFoundation.Localization.GameText.Get(" с")); return true;
                case UnitStat.AttackRange:
                    number = (combat != null ? combat.RangeBeforeLevel : ranged != null ? ranged.CurrentAttackRange / MilitaryExperience.Multiplier(ranged) : melee != null ? melee.BaseAttackRange : 0f) * multiplier;
                    value = N(number) + T("distance", GameFoundation.Localization.GameText.Get(" ед.")); break;
                case UnitStat.MovementSpeed:
                    float speed = combat!=null?combat.SpeedFor(profile):movementStats != null ? movementStats.TotalSpeed : 3f;
                    float spread = movement != null ? movement.SpeedVariation : 0f;
                    value = (liveUnit != null && movement != null ? N(movement.CombatSpeed) : Range((speed - spread) * multiplier, (speed + spread) * multiplier)) + T("speed_unit", GameFoundation.Localization.GameText.Get(" ед./с")); return true;
                case UnitStat.DetectionRange:
                    number = ranged != null ? ranged.DetectionRange : melee != null ? melee.DetectionRange : 0f;
                    value = N(number) + T("distance", GameFoundation.Localization.GameText.Get(" ед.")); break;
                case UnitStat.PhysicalResistance: case UnitStat.FireResistance: case UnitStat.IceResistance: case UnitStat.MagicResistance: case UnitStat.ElectricResistance:
                    return false;
                case UnitStat.Armor:
                    int rank=definition.isEnemy?(liveUnit!=null?liveUnit.GetComponent<EnemyLevel>()?.Level??1:AlarmSystem.Instance?.EnemyLevel??1):1;
                    number=combat!=null?combat.ArmorFor(profile,rank):0;
                    if (definition.isEnemy && liveUnit != null) number *= EnemyLevel.EliteFactor(liveUnit.transform);
                    if(number<=0)return false;value=N(number);break;
                case UnitStat.Dps:
                    if(combat==null || combat.weapon==null)return false;
                    number=combat.DamageFor(profile)*damageMultiplier*combat.weapon.count/Cooldown(multiplier);value=N(number);break;
                case UnitStat.Defense:
                    return false;
                case UnitStat.Regeneration:
                    number = healthStats != null ? healthStats.TotalRegenAmount * multiplier : 0f;
                    if (number <= 0f) return false;
                    value = number > 0f ? N(number) + T("hp_per_second", GameFoundation.Localization.GameText.Get(" HP/с")) : T("none", GameFoundation.Localization.GameText.Get("Нет")); break;
                case UnitStat.RegenerationDelay:
                    if (healthStats == null || healthStats.TotalRegenAmount <= 0f) return false;
                    value = N(healthStats.TotalRegenDelay / multiplier) + T("seconds", GameFoundation.Localization.GameText.Get(" с")); return true;
                case UnitStat.PortalHealing:
                    number = definition.scientificStats != null ? definition.scientificStats.WarriorBaseRegenPerSecond * 100f : 0f;
                    value = number > 0f ? N(number) + T("percent_per_second", GameFoundation.Localization.GameText.Get("% HP/с")) : T("not_researched", GameFoundation.Localization.GameText.Get("Не изучено"));
                    color = number > 0f ? positiveColor : mutedColor; return true;
                case UnitStat.Retreat:
                    int threshold = ExpeditionRetreatSettings.Percent;
                    value = threshold > 0 ? string.Format(T("retreat_threshold", "При здоровье ≤ {0}%"), threshold) : T("retreat_never", "Никогда");
                    color = threshold > 0 ? positiveColor : mutedColor; return true;
                case UnitStat.Food:
                    value = T("food_amount", GameFoundation.Localization.GameText.Get("1 / день")); return definition.food != null;
                case UnitStat.TargetPriority:
                    if (definition.isEnemy && ranged != null && ranged.GetComponent<EyeHexSealer>() != null)
                    {
                        value = T("explored_hexes", "Открытые гексы");
                        return true;
                    }
                    if (definition.isEnemy && melee != null && melee.PrefersWorkers)
                    {
                        value = T("workers_first", "Рабочие, затем ближайший");
                        return true;
                    }
                    bool weakest = !definition.isEnemy && ranged != null && RoyalDecreeService.IsEnabled(RoyalDecreeService.FinishOffEnemies);
                    value = weakest ? T("weakest", GameFoundation.Localization.GameText.Get("Меньше % HP")) : T("nearest", GameFoundation.Localization.GameText.Get("Ближайший"));
                    color = weakest ? positiveColor : normalColor; return true;
            }
            if (entry.hideWhenZero && Mathf.Approximately(number, 0f)) return false;
            return true;
        }

        private float Cooldown(float multiplier) => Mathf.Max(.05f,
            (combat!=null?combat.IntervalFor(profile):ranged != null ? (ranged.GetStats() != null ? ranged.GetStats().TotalCooldown : 2f) : melee != null ? melee.BaseAttackCooldown : 1.5f) / multiplier);
        private static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Range(float low, float high) => Mathf.Approximately(low, high) ? N(low) : N(low) + "–" + N(high);
        private static string T(string suffix, string fallback) => UnitDescriptionText.Get("unit.details." + suffix, fallback);
    }
}
