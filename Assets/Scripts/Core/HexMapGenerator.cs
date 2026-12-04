using UnityEngine;
using System.Collections.Generic;

public class HexMapGenerator : MonoBehaviour
{
    [System.Serializable]
    public class PrefabWeight
    {
        public GameObject prefab;
        [Min(0)] public int count = 1;
    }

    [System.Serializable]
    public class RingConfig
    {
        public List<PrefabWeight> prefabs = new List<PrefabWeight>();
    }

    [Header("Настройки карты")]
    [Tooltip("Префаб центрального шестиугольника. Оставьте пустым, если центр не нужно генерировать.")]
    public GameObject centerPrefab;

    [Tooltip("Каждый элемент списка = одно кольцо (1-е, 2-е, 3-е...)")]
    public List<RingConfig> rings = new List<RingConfig>();

    [Header("Параметры 2D сетки")]
    [Tooltip("Координаты центра. Обычно (0, 0, 0) для 2D.")]
    public Vector3 centerPosition = Vector3.zero;

    [Tooltip("Множитель размера сетки. 1 = использовать ваши базовые координаты (3, 2.5, 1.5).")]
    public float hexScale = 1f;

    private static readonly Vector3[] RingDirections =
    {
        new Vector3( 0f,    3f, 0f),
        new Vector3( 2.5f,  1.5f, 0f),
        new Vector3( 2.5f, -1.5f, 0f),
        new Vector3( 0f,   -3f, 0f),
        new Vector3(-2.5f, -1.5f, 0f),
        new Vector3(-2.5f,  1.5f, 0f)
    };

    [ContextMenu("🔨 Сгенерировать карту")]
    public void GenerateMap()
    {
        ClearMap(); // Сначала очищаем старое

        if (centerPrefab != null)
        {
            CreateHex(centerPrefab, centerPosition, "Center_Hex", false);
        }

        for (int r = 0; r < rings.Count; r++)
        {
            var ring = rings[r];
            if (ring == null || ring.prefabs == null || ring.prefabs.Count == 0) continue;

            int ringNumber = r + 1;
            List<Vector3> positions = GetRingPositions(ringNumber);
            List<GameObject> pool = BuildPrefabPool(ring);
            Shuffle(pool);

            int expectedCount = 6 * ringNumber;
            if (pool.Count != expectedCount)
            {
                Debug.LogWarning($"Кольцо {ringNumber}: Ожидается {expectedCount} префабов, а настроено {pool.Count}.");
            }

            int count = Mathf.Min(positions.Count, pool.Count);
            for (int i = 0; i < count; i++)
            {
                CreateHex(pool[i], positions[i], $"Ring{ringNumber}_Hex{i}", ringNumber == 1);
            }
        }

        Debug.Log($"✅ Генерация завершена! Создано колец: {rings.Count}");
    }

    /// <summary>
    /// Метод для очистки карты (вызывается кнопкой или перед генерацией)
    /// </summary>
    public void ClearMap()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            #if UNITY_EDITOR
                DestroyImmediate(transform.GetChild(i).gameObject);
            #else
                Destroy(transform.GetChild(i).gameObject);
            #endif
        }
        Debug.Log("🗑️ Карта очищена!");
    }

    private List<Vector3> GetRingPositions(int ringNumber)
    {
        var positions = new List<Vector3>(6 * ringNumber);

        for (int side = 0; side < 6; side++)
        {
            Vector3 cornerA = RingDirections[side] * ringNumber * hexScale;
            Vector3 cornerB = RingDirections[(side + 1) % 6] * ringNumber * hexScale;

            for (int step = 0; step < ringNumber; step++)
            {
                float t = (float)step / ringNumber;
                Vector3 pos = centerPosition + Vector3.Lerp(cornerA, cornerB, t);
                pos.z = 0f; 
                positions.Add(pos);
            }
        }
        return positions;
    }

    internal HexBlocker[] OrderedRingHexes(HexBlocker[] hexes, int ringNumber)
    {
        var positions = GetRingPositions(ringNumber);
        var ordered = new HexBlocker[positions.Count];
        foreach (var hex in hexes)
        {
            Transform root = hex.transform;
            while (root.parent != null && root.parent != transform) root = root.parent;
            if (root.parent != transform) continue;
            Vector3 point = root.localPosition;
            int index = positions.FindIndex(position => ((Vector2)(position - point)).sqrMagnitude < .01f);
            if (index >= 0) ordered[index] = hex;
        }
        return ordered;
    }

    private List<GameObject> BuildPrefabPool(RingConfig ring)
    {
        var pool = new List<GameObject>();
        foreach (var pw in ring.prefabs)
        {
            if (pw.prefab == null) continue;
            for (int i = 0; i < pw.count; i++) pool.Add(pw.prefab);
        }
        return pool;
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // Coordinates use the same two basis vectors as the generated rings.
    public Vector2 TileHalfSize => new Vector2(RingDirections[1].x * 2f / 3f, RingDirections[0].y / 2f) * hexScale;

    public Vector2 NeighborStepTowards(Vector2 direction)
    {
        Vector2 best = default;
        float alignment = float.NegativeInfinity;
        foreach (var local in RingDirections)
        {
            Vector2 step = transform.TransformVector(local * hexScale);
            float score = Vector2.Dot(step.normalized, direction);
            if (score <= alignment) continue;
            best = step;
            alignment = score;
        }
        return best;
    }

    public bool TryGetTileCenter(Vector2 point, out Vector2 center)
    {
        center = default;
        if (hexScale <= 0) return false;
        Vector2 local = ((Vector2)transform.InverseTransformPoint(point) - (Vector2)centerPosition) / hexScale;
        float q = local.x / RingDirections[1].x;
        float r = (local.y - q * RingDirections[1].y) / RingDirections[0].y;
        float s = -q - r;
        int iq = Mathf.RoundToInt(q), ir = Mathf.RoundToInt(r), iz = Mathf.RoundToInt(s);
        float dq = Mathf.Abs(q - iq), dr = Mathf.Abs(r - ir), ds = Mathf.Abs(s - iz);
        if (dq > dr && dq > ds) iq = -ir - iz;
        else if (dr > ds) ir = -iq - iz;
        int ring = Mathf.Max(Mathf.Abs(iq), Mathf.Max(Mathf.Abs(ir), Mathf.Abs(iq + ir)));
        if (ring > rings.Count) return false;
        center = transform.TransformPoint(centerPosition + (RingDirections[1] * iq + RingDirections[0] * ir) * hexScale);
        return true;
    }

    internal bool ContainsStartingHex(Vector2 point)
    {
        // World can leave the central tile empty so that the portal supplies its artwork.
        if (hexScale <= 0) return false;
        Vector2 offset = point - (Vector2)centerPosition;
        foreach (var direction in RingDirections)
        {
            Vector2 neighbor = (Vector2)direction * hexScale;
            if (Vector2.Dot(offset, neighbor) > neighbor.sqrMagnitude * .5f) return false;
        }
        return true;
    }

    public bool IsFirstRingHex(Transform hexTransform)
    {
        if (hexTransform == null) return false;

        // Use the generated hex root, not an inner component whose offset varies by prefab.
        while (hexTransform.parent != null && hexTransform.parent != transform)
            hexTransform = hexTransform.parent;
        if (hexTransform.parent != transform) return false;

        float tolerance = Mathf.Max(0.1f, Mathf.Abs(hexScale) * 0.1f);
        float toleranceSquared = tolerance * tolerance;
        for (int i = 0; i < RingDirections.Length; i++)
        {
            Vector3 firstRingPosition = centerPosition + RingDirections[i] * hexScale;
            if (((Vector2)(hexTransform.localPosition - firstRingPosition)).sqrMagnitude <= toleranceSquared)
                return true;
        }
        return false;
    }

    public bool IsRingHex(Transform hexTransform, int ringNumber)
    {
        if (hexTransform == null || ringNumber < 1) return false;
        while (hexTransform.parent != null && hexTransform.parent != transform)
            hexTransform = hexTransform.parent;
        if (hexTransform.parent != transform) return false;
        float tolerance = Mathf.Max(0.1f, Mathf.Abs(hexScale) * 0.1f);
        foreach (var position in GetRingPositions(ringNumber))
            if (((Vector2)(hexTransform.localPosition - position)).sqrMagnitude <= tolerance * tolerance)
                return true;
        return false;
    }

    private void CreateHex(GameObject prefab, Vector3 position, string objectName, bool firstRing)
    {
        GameObject go;
#if UNITY_EDITOR
        go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, transform);
#else
        go = Instantiate(prefab, transform);
#endif
        go.name = objectName;
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.identity;
        if (firstRing)
        {
            foreach (var blocker in go.GetComponentsInChildren<HexBlocker>(true))
            {
                blocker.SetUnlockedAtStart(true);
#if UNITY_EDITOR
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(blocker);
#endif
            }
        }
    }

    #if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0f, 0.3f);
        if (centerPrefab != null) Gizmos.DrawWireSphere(centerPosition, 0.2f);

        for (int r = 0; r < rings.Count; r++)
        {
            var positions = GetRingPositions(r + 1);
            foreach (var pos in positions)
            {
                Gizmos.DrawWireSphere(pos, 0.15f);
            }
        }
    }
    #endif
}
