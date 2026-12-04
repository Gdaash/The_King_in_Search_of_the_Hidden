using System.Collections.Generic;
using GameFoundation.Audio;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public sealed partial class PortalWeaponController
    {
        [Header("Морозная печать")]
        public Sprite frostSealSprite;
        [SerializeField] private Sprite frostGlowSprite;
        private HexMapGenerator frostGrid;
        private float frostTime;
        private sealed class FrostZone
        {
            public SpriteRenderer renderer, glow;
            public ParticleSystem snow;
            public float exitSlowSeconds;
            public Vector2 center;
            public float age, nextTick, slow;
            public HashSet<EnemyMovement> slowed = new(), inside = new();
        }
        private readonly List<FrostZone> frostSeals = new();
        public int ActiveFrostSealCount => frostSeals.Count;
        public float FrostRadius => frostGrid != null ? frostGrid.TileHalfSize.x * Mathf.Abs(frostGrid.transform.lossyScale.x) : 0;

        public static bool ContainsFrostPoint(Vector2 point, Vector2 center, float radius, float heightRatio = 1)
        {
            Vector2 offset = point - center;
            float x = Mathf.Abs(offset.x) / Mathf.Max(.01f, radius);
            float y = Mathf.Abs(offset.y) / Mathf.Max(.01f, radius * heightRatio);
            return y <= 1 && x + .5f * y <= 1;
        }

        private void UpdateFrostSeals()
        {
            const PortalTowerBalance.Weapon weapon = PortalTowerBalance.Weapon.FrostSeal;
            if (!progression.HasWeapon(weapon)) { ClearFrostSeals(); return; }
            var definition = Def(weapon);
            if (frostGrid == null) return;
            float radius = FrostRadius;
            float ratio = frostGrid.TileHalfSize.y * Mathf.Abs(frostGrid.transform.lossyScale.y) / radius;
            if (Time.time >= frostTime && frostSealSprite != null)
            {
                Health target = null;
                Vector2 tile = default;
                float nearest = Range(weapon) * Range(weapon);
                foreach (var enemy in enemies)
                {
                    if (!Enemy(enemy)) continue;
                    float distance = ((Vector2)enemy.transform.position - (Vector2)tower.transform.position).sqrMagnitude;
                    if (distance < nearest && frostGrid.TryGetTileCenter(enemy.transform.position, out var center))
                    { nearest = distance; target = enemy; tile = center; }
                }
                if (target != null && progression.TrySpendShot(weapon))
                {
                    Vector2 outward = (Vector2)target.transform.position - (Vector2)tower.transform.position;
                    Vector2 step = frostGrid.NeighborStepTowards(outward);
                    int tiles = WeaponRingDiagram.FrostTileCount;
                    for (int n = 0; n < tiles; n++)
                    {
                        if (!frostGrid.TryGetTileCenter(tile + n * step, out var center)) break;
                        SpawnFrostSeal(center);
                    }
                    GameAudioController.PlayAt(GameAudioCue.MagicAttack, tile, .35f, 1.2f, 1.3f);
                    frostTime = Time.time + Cooldown(weapon);
                    progression.ReportReload(weapon, frostTime);
                }
            }
            float lifetime = progression.ScaledRingStat(weapon, "duration", definition.duration, PortalTowerBalance.Effect.Duration, CombatUpgradeCatalog.Stat.Duration);
            float slow = Mathf.Min(.8f, progression.RingStat(weapon, "areaSlow", definition.slowFraction * progression.Multiplier(weapon, PortalTowerBalance.Effect.SlowStrength) * 100) / 100);
            float tick = progression.TickInterval(PortalTowerBalance.Weapon.FrostSeal);
            for (int i = frostSeals.Count - 1; i >= 0; i--)
            {
                var zone = frostSeals[i];
                zone.exitSlowSeconds = progression.RingStat(weapon, "chillDuration", definition.frostExitSeconds);
                zone.slow = slow;
                zone.age += Time.deltaTime;
                if (zone.age >= lifetime) { RemoveFrostSeal(i); continue; }
                bool hit = Time.time >= zone.nextTick;
                zone.inside.Clear();
                foreach (var enemy in enemies)
                {
                    if (!Enemy(enemy) || !ContainsFrostPoint(enemy.transform.position, zone.center, radius, ratio)
                        || !frostGrid.TryGetTileCenter(enemy.transform.position, out var occupied) || occupied != zone.center) continue;
                    if (enemy.TryGetComponent<EnemyMovement>(out var movement))
                    {
                        movement.SetAreaSlow(zone, slow);
                        zone.inside.Add(movement);
                    }
                    if (hit) enemy.TakeDamage(Damage(weapon), definition.damageType, tower.transform, 0, weapon);
                }
                foreach (var movement in zone.slowed)
                    if (movement != null && !zone.inside.Contains(movement)) LeaveFrostSeal(movement, zone);
                (zone.slowed, zone.inside) = (zone.inside, zone.slowed);
                if (hit) zone.nextTick = Time.time + tick;
                if (zone.renderer != null)
                {
                    float alpha = Mathf.Clamp01(zone.age / .12f) * Mathf.Clamp01((lifetime - zone.age) / .35f);
                    zone.renderer.color = new Color(1, 1, 1, alpha);
                    if (zone.glow != null) zone.glow.color = new Color(1, 1, 1, alpha);
                }
            }
        }

        private static void LeaveFrostSeal(EnemyMovement movement, FrostZone zone)
        {
            movement.SetAreaSlow(zone, 0);
            movement.ApplyFrostExitSlow(zone.slow, zone.exitSlowSeconds);
        }

        private void SpawnFrostSeal(Vector2 center)
        {
            foreach (var existing in frostSeals)
                if (existing.center == center) { existing.age = 0; return; }
            var go = new GameObject("Portal Frost Seal", typeof(SpriteRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, tower.gameObject.scene);
            go.transform.position = center;
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = frostSealSprite;
            renderer.color = Color.clear;
            renderer.sharedMaterial = effectMaterial;
            renderer.sortingOrder = -1;
            Vector2 size = Vector2.Scale(frostGrid.TileHalfSize * 2, frostGrid.transform.lossyScale);
            // The artwork shares the 113 x 98 pixel silhouette of the ground tile at 32 PPU.
            go.transform.localScale = frostGrid.transform.lossyScale * frostGrid.hexScale;
            var glow = new GameObject("Frost light shafts").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = Vector3.left * (.5f / 32f);
            glow.sprite = frostGlowSprite;
            glow.color = Color.clear;
            glow.sharedMaterial = effectMaterial;
            glow.sortingLayerName = "OverLight";
            glow.sortingOrder = 1;
            frostSeals.Add(new FrostZone { renderer = renderer, glow = glow, center = center, nextTick = Time.time,
                snow = CreateFrostSnow(center, size.x * .5f, size.y / size.x) });
        }

        private void RemoveFrostSeal(int index)
        {
            var zone = frostSeals[index];
            foreach (var movement in zone.slowed) if (movement != null) LeaveFrostSeal(movement, zone);
            if (zone.renderer != null) Destroy(zone.renderer.gameObject);
            if (zone.snow != null)
            {
                zone.snow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(zone.snow.gameObject, 1.2f);
            }
            frostSeals.RemoveAt(index);
        }
        private void ClearFrostSeals() { while (frostSeals.Count > 0) RemoveFrostSeal(frostSeals.Count - 1); }
        private void OnDisable() { ClearFrostSeals(); ClearPortalProjectiles(); ClearDefenseField(); HideHealingBeam(); }
    }
}
