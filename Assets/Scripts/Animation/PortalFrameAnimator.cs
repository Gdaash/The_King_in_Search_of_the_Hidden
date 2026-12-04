using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class PortalFrameAnimator : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 12f;

    [SerializeField] private bool useSimulationTime;

    private SpriteRenderer _spriteRenderer;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        UpdateFrame();
    }

    private void Update()
    {
        UpdateFrame();
    }

    private void UpdateFrame()
    {
        if (_spriteRenderer == null || frames == null || frames.Length == 0)
            return;

        double cycleTime = frames.Length / (double)framesPerSecond;
        double clock = useSimulationTime ? Time.timeAsDouble : Time.unscaledTimeAsDouble;
        int frameIndex = (int)((clock % cycleTime) * framesPerSecond) % frames.Length;
        Sprite frame = frames[frameIndex];
        if (_spriteRenderer.sprite != frame) _spriteRenderer.sprite = frame;
    }
}
