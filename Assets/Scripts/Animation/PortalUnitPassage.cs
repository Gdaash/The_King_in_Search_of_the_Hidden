using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Animates the traveller's visible sprites together at the portal threshold.</summary>
public sealed class PortalUnitPassage : MonoBehaviour
{
    public const float ArrivalTolerance = .06f;
    private const float Beat = .1f;
    private static readonly int Strength = Shader.PropertyToID("_Strength");
    private static readonly int Opacity = Shader.PropertyToID("_Opacity");
    private MaterialPropertyBlock properties;
    private readonly List<SpriteRenderer> copies = new();
    private readonly List<SpriteRenderer> originals = new();
    private Rigidbody2D emergingBody;
    private bool entering;
    private Vector3 restScale;
    private double started;

    private void Awake() => properties = new MaterialPropertyBlock();

    public static void Play(GameObject unit, Transform doorway, Material material, bool entering)
    {
        if (material == null) return;
        var figure = new GameObject("Portal traveller");
        figure.transform.position = doorway.position;
        figure.transform.SetParent(doorway, true);
        // Keep all parts together in front of the tower's spiral and arrival overlay.
        figure.AddComponent<SortingGroup>().sortingOrder = 4;
        var passage = figure.AddComponent<PortalUnitPassage>();
        passage.entering = entering;
        passage.restScale = figure.transform.localScale;
        passage.started = Time.unscaledTimeAsDouble;
        foreach (var source in unit.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!source.enabled || source.forceRenderingOff || source.sprite == null) continue;
            var part = new GameObject(source.name);
            part.layer = source.gameObject.layer;
            var pose = part.transform;
            pose.SetPositionAndRotation(doorway.position + source.transform.position - unit.transform.position, source.transform.rotation);
            pose.localScale = source.transform.lossyScale;
            pose.SetParent(figure.transform, true);
            var copy = part.AddComponent<SpriteRenderer>();
            copy.sprite = source.sprite;
            copy.flipX = source.flipX;
            copy.flipY = source.flipY;
            copy.color = source.color;
            copy.sortingLayerID = source.sortingLayerID;
            copy.sortingOrder = source.sortingOrder;
            copy.sharedMaterial = material;
            passage.copies.Add(copy);
            source.forceRenderingOff = true;
            if (!entering) passage.originals.Add(source);
        }
        if (!entering && unit.TryGetComponent<Rigidbody2D>(out var body) && body.simulated)
        {
            passage.emergingBody = body;
            body.simulated = false;
        }
        passage.Apply(0f);
    }

    private void Update()
    {
        float elapsed = (float)(Time.unscaledTimeAsDouble - started);
        Apply(Mathf.Min(elapsed, 3f * Beat));
        if (elapsed >= 3f * Beat) Destroy(gameObject);
    }

    private void Apply(float time)
    {
        float phase = (entering ? time : 3f * Beat - time) / Beat;
        float shrink = Mathf.Clamp01((phase - 1f) * .5f);
        float scale = phase < 1f ? Mathf.Lerp(1f, 1.1f, phase) : Mathf.Lerp(1.1f, .8f, shrink);
        transform.localScale = restScale * scale;
        float angle = phase < 1f ? Mathf.SmoothStep(0f, 15f, phase)
            : phase < 2f ? Mathf.SmoothStep(15f, -15f, phase - 1f) : Mathf.SmoothStep(-15f, 15f, phase - 2f);
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        properties.SetFloat(Opacity, 1f - shrink);
        properties.SetFloat(Strength, entering ? 1f : Mathf.Clamp01(phase));
        foreach (var sprite in copies) sprite.SetPropertyBlock(properties);
    }

    private void OnDestroy()
    {
        foreach (var source in originals)
            if (source != null) source.forceRenderingOff = false;
        if (emergingBody != null) emergingBody.simulated = true;
    }
}
