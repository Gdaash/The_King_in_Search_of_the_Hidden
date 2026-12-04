using UnityEngine;

namespace GameFoundation.MetaProgression
{
    [RequireComponent(typeof(Health))]
    public sealed class WorldMilitaryLowHealthRetreat : MonoBehaviour
    {
        private WorldMilitaryDeploymentController deployment;
        private Health health;
        private bool retreatRequested;
        private float threshold;

        public void Initialize(WorldMilitaryDeploymentController owner)
        {
            deployment = owner;
            threshold = ExpeditionRetreatSettings.Percent / 100f;
            health = GetComponent<Health>();
            if (health != null)
            {
                health.OnHealthChanged.RemoveListener(OnHealthChanged);
                health.OnHealthChanged.AddListener(OnHealthChanged);
                CheckHealth(health.NormalizedHealth);
            }
        }

        private void OnDestroy()
        {
            if (health != null) health.OnHealthChanged.RemoveListener(OnHealthChanged);
        }

        private void OnHealthChanged(float normalizedHealth) => CheckHealth(normalizedHealth);

        private void CheckHealth(float normalizedHealth)
        {
            if (retreatRequested || deployment == null || threshold <= 0f || normalizedHealth <= 0f || normalizedHealth >= 1f) return;
            if (normalizedHealth > threshold && !Mathf.Approximately(normalizedHealth, threshold)) return;
            retreatRequested = deployment.RequestLowHealthRetreat(gameObject);
            if (retreatRequested) GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Раненый воин отступает в портал"), GameFoundation.UI.NotificationKind.Negative);
        }
    }
}
