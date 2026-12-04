using UnityEngine;

/// <summary>A clearing centred on the foot of a bush, shared by the animals walking around it.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public sealed class HexAnimalClearing : MonoBehaviour
{
    [Tooltip("Полуширина и полувысота поляны вокруг куста.")]
    [SerializeField] private Vector2 clearingHalfSize = new Vector2(.74f, .38f);
    [Tooltip("Полуоси основания куста, которое звери обходят по сторонам.")]
    [SerializeField] private Vector2 bushFootprint = new Vector2(.27f, .14f);
    private SpriteRenderer bush;

    internal Vector2 PickPoint(Vector2 current, bool spawning)
    {
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 point = HexAnimalWander.SampleHex(clearingHalfSize);
            if (ClearsBush(spawning ? point : current, point))
                return point;
        }

        return spawning ? new Vector2(clearingHalfSize.x, 0f) : current;
    }

    private bool ClearsBush(Vector2 from, Vector2 to)
    {
        // In ellipse coordinates the footprint is a unit circle. Test the whole walk.
        Vector2 start = from / bushFootprint;
        Vector2 path = (to - from) / bushFootprint;
        float t = path.sqrMagnitude > 0f ? Mathf.Clamp01(-Vector2.Dot(start, path) / path.sqrMagnitude) : 0f;
        return (start + t * path).sqrMagnitude >= 1f;
    }

    internal int SortingOrderAt(float localY)
    {
        if (bush == null) bush = GetComponent<SpriteRenderer>();
        int depth = 1 + Mathf.FloorToInt(Mathf.Abs(localY) * 10f);
        return localY > 0f ? bush.sortingOrder - depth : bush.sortingOrder + depth;
    }

    private void OnValidate()
    {
        clearingHalfSize = Vector2.Max(clearingHalfSize, new Vector2(.05f, .05f));
        bushFootprint = Vector2.Min(Vector2.Max(bushFootprint, new Vector2(.01f, .01f)), clearingHalfSize * .8f);
    }
}
