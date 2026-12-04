using UnityEngine;

namespace GameFoundation.MetaProgression
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class WorldMilitaryArrivalMover : MonoBehaviour
    {
        private Vector2 destination;
        private float speed;
        private Rigidbody2D body;
        private EnemyAI melee;
        private EnemyAI_Ranged ranged;
        private EnemyMovement movement;
        private EnemyVisuals meleeVisuals;
        private EnemyVisuals_Ranged rangedVisuals;
        private float initialScaleX;
        private Health watchedHealth;
        private bool interrupted;

        public void Begin(Vector2 target)
        {
            if (watchedHealth != null) watchedHealth.Damaged -= OnDamaged;
            watchedHealth = GetComponent<Health>();
            if (watchedHealth != null) watchedHealth.Damaged += OnDamaged;
            interrupted = false;
            destination = target;
            body = GetComponent<Rigidbody2D>();
            initialScaleX = Mathf.Abs(transform.localScale.x);
            melee = GetComponent<EnemyAI>();
            ranged = GetComponent<EnemyAI_Ranged>();
            movement = GetComponent<EnemyMovement>();
            speed = movement != null ? movement.CurrentSpeed : 3f;
            meleeVisuals = GetComponent<EnemyVisuals>();
            rangedVisuals = GetComponent<EnemyVisuals_Ranged>();
            if (melee != null) melee.enabled = false;
            if (ranged != null) ranged.enabled = false;
            if (melee != null) melee.SetHomePoint(destination);
            if (ranged != null) ranged.SetHomePoint(destination);
            if (movement != null) movement.enabled = false;
            if (meleeVisuals != null) meleeVisuals.BeginTravel();
            if (rangedVisuals != null) rangedVisuals.BeginTravel();
        }

        private void OnDamaged(Transform attacker)
        {
            if (interrupted || attacker == null || watchedHealth == null || watchedHealth.IsDead) return;
            interrupted = true;
            if (body != null) body.linearVelocity = Vector2.zero;
            if (melee != null) { melee.CancelArrivalOrder(); melee.enabled = true; }
            if (ranged != null) { ranged.CancelArrivalOrder(); ranged.enabled = true; }
            if (movement != null) movement.enabled = true;
            Destroy(this);
        }
        private void OnDestroy() { if (watchedHealth != null) watchedHealth.Damaged -= OnDamaged; }

        private void FixedUpdate()
        {
            if (body == null || !body.simulated || interrupted) return;
            if (TryGetComponent<Health>(out var health) && (health.IsDead || health.IsStunned))
            { body.linearVelocity = Vector2.zero; return; }
            Vector2 delta = destination - body.position;
            if (delta.sqrMagnitude <= 0.0064f)
            {
                body.linearVelocity = Vector2.zero;
                if (meleeVisuals != null) meleeVisuals.SetMoving(false);
                if (rangedVisuals != null) rangedVisuals.SetMoving(false);
                if (melee != null) melee.enabled = true;
                if (ranged != null) ranged.enabled = true;
                if (movement != null) movement.enabled = true;
                Destroy(this);
                return;
            }

            Vector2 direction = delta.normalized;
            body.linearVelocity = PlayerHexNavigation.ResolveDirection(body.position, direction) * Mathf.Min(movement != null ? movement.CurrentSpeed : speed, delta.magnitude / Time.fixedDeltaTime);
            if (Mathf.Abs(direction.x) > 0.05f)
                transform.localScale = new Vector3(initialScaleX * Mathf.Sign(direction.x), transform.localScale.y, transform.localScale.z);
        }
    }
}
