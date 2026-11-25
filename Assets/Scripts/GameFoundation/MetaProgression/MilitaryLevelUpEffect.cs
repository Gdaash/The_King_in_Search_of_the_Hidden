using GameFoundation.Audio;
using UnityEngine;
using UnityEngine.Sprites;

namespace GameFoundation.MetaProgression
{
    /// <summary>One mesh for the rising stars, plus a prominent central rank badge.</summary>
    public sealed class MilitaryLevelUpEffect : MonoBehaviour
    {
        [SerializeField] private Sprite experienceStar, veteranStar;
        [SerializeField] private Material particleMaterial;
        [SerializeField] private SpriteRenderer badge;
        [SerializeField, Min(.3f)] private float duration = 1.5f;
        private const int Count = 36;
        private static MilitaryLevelUpEffect prefab;
        private Mesh mesh;
        private MeshRenderer particles;
        private readonly Vector3[] vertices = new Vector3[Count * 4];
        private readonly Color[] colors = new Color[Count * 4];
        private readonly Vector2[] origins = new Vector2[Count];
        private readonly Vector2[] velocities = new Vector2[Count];
        private readonly float[] delays = new float[Count];
        private readonly float[] sizes = new float[Count];
        private float age;
        private Transform source;
        private Vector3 offset;

        public static void Play(Transform unit, bool veteran)
        {
            if (unit == null) return;
            if (prefab == null) prefab = Resources.Load<MilitaryLevelUpEffect>("Effects/Military Level Up");
            if (prefab == null) return;
            var effect = Instantiate(prefab, unit.position, Quaternion.identity);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect.gameObject, unit.gameObject.scene);
            effect.source = unit;
            var body = unit.GetComponent<Health>()?.BodyRenderer;
            effect.offset = body != null ? body.bounds.center - unit.position : Vector3.up * .4f;
            effect.badge.sprite = veteran ? effect.veteranStar : effect.experienceStar;
            effect.badge.transform.localScale = Vector3.one * (veteran ? 1.4f : 2f);
            GameAudioController.PlayAt(GameAudioCue.MilitaryLevelUp, unit.position, .85f, .98f, 1.02f, .12f);
        }
        private void Awake()
        {
            mesh = new Mesh { name = "Rising military stars" };
            var filter = gameObject.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
            particles = gameObject.AddComponent<MeshRenderer>(); particles.sharedMaterial = particleMaterial;
            particles.sortingLayerName = "OverLight"; particles.sortingOrder = 95;
            badge.sortingLayerName = "OverLight"; badge.sortingOrder = 96;
            Vector4 uv = DataUtility.GetOuterUV(experienceStar);
            var uvs = new Vector2[Count * 4]; var triangles = new int[Count * 6];
            for (int i = 0; i < Count; i++)
            {
                origins[i] = new Vector2(Random.Range(-.7f, .7f), Random.Range(-.12f, .12f));
                velocities[i] = new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.1f, 2.2f));
                delays[i] = i * .013f; sizes[i] = Random.Range(.10f, .20f);
                int v = i * 4, t = i * 6;
                uvs[v] = new Vector2(uv.x, uv.y); uvs[v+1] = new Vector2(uv.x,uv.w);
                uvs[v+2] = new Vector2(uv.z,uv.w); uvs[v+3] = new Vector2(uv.z,uv.y);
                triangles[t]=v; triangles[t+1]=v+1; triangles[t+2]=v+2;
                triangles[t+3]=v; triangles[t+4]=v+2; triangles[t+5]=v+3;
            }
            mesh.vertices = vertices; mesh.uv = uvs; mesh.triangles = triangles;
        }
        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age >= duration) { Destroy(gameObject); return; }
            if (source != null) transform.position = source.position + offset;
            for (int i = 0; i < Count; i++)
            {
                float t = age - delays[i];
                float alpha = t < 0 ? 0 : Mathf.Min(1, t * 14) * Mathf.Clamp01((duration - age) * 3);
                Vector2 p = origins[i] + velocities[i] * Mathf.Max(0,t);
                p.x = Mathf.Round(p.x * 32) / 32; p.y = Mathf.Round(p.y * 32) / 32;
                float half = sizes[i] * .5f * (1 + Mathf.Clamp01(t) * .35f);
                int v = i * 4;
                vertices[v] = p + new Vector2(-half,-half); vertices[v+1] = p + new Vector2(-half,half);
                vertices[v+2] = p + new Vector2(half,half); vertices[v+3] = p + new Vector2(half,-half);
                Color color = new(1,1,1,alpha);
                colors[v] = colors[v+1] = colors[v+2] = colors[v+3] = color;
            }
            mesh.vertices = vertices; mesh.colors = colors; mesh.RecalculateBounds();
            badge.transform.localPosition = Vector3.up * (1f + Mathf.Min(age,1) * .4f);
            badge.color = new Color(1,1,1,Mathf.Clamp01(age * 12) * Mathf.Clamp01((duration - age) * 3));
        }
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
