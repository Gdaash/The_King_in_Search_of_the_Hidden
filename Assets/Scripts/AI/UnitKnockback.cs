using UnityEngine;

/// <summary>Overrides normal movement for the shove and the recovery immediately following it.</summary>
[DefaultExecutionOrder(200)]
public sealed class UnitKnockback : MonoBehaviour
{
    public enum Weight { Medium = 0, Light = 1, Heavy = 2 }
    private Rigidbody2D body;
    private Vector2 pushVelocity;
    private float pushRemaining;
    private float recoveryRemaining;

    public static void Push(Rigidbody2D body, Vector2 direction, float distance, float duration, float recovery)
    {
        if (!body.TryGetComponent<UnitKnockback>(out var motion))
            motion = body.gameObject.AddComponent<UnitKnockback>();
        motion.body = body;
        motion.pushRemaining = Mathf.Max(.01f, duration);
        motion.pushVelocity = direction * (distance / motion.pushRemaining);
        motion.recoveryRemaining = recovery;
        motion.enabled = true;
    }

    private void FixedUpdate()
    {
        if (pushRemaining > .00001f)
        {
            float step = Mathf.Min(Time.fixedDeltaTime, pushRemaining);
            body.MovePosition(body.position + pushVelocity * step);
            pushRemaining -= step;
            return;
        }

        if (recoveryRemaining > .00001f)
        {
            body.linearVelocity = Vector2.zero;
            recoveryRemaining -= Time.fixedDeltaTime;
        }
        if (recoveryRemaining <= .00001f) enabled = false;
    }

    private void OnDisable()
    {
        pushRemaining = recoveryRemaining = 0f;
    }
}
