using UnityEngine;

namespace Slime
{
    /// <summary>버섯의 포자 방출 표시 (프리미티브 구가 떠올랐다 사라진다). 무해하고 소음 없음.</summary>
    public class SporePuff : MonoBehaviour
    {
        const float Life = 1.6f;
        const int Count = 7;
        Transform[] spores;
        Vector3[] vel;
        float age;

        public static void Spawn(Vector3 position, Material material, float radius = 0.7f)
        {
            var go = new GameObject("SporePuff");
            go.transform.position = position;
            var p = go.AddComponent<SporePuff>();
            p.spores = new Transform[Count];
            p.vel = new Vector3[Count];
            for (int i = 0; i < Count; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(go.transform, false);
                s.transform.localPosition = new Vector3(Random.Range(-radius, radius) * 0.4f, 0f, Random.Range(-radius, radius) * 0.4f);
                s.transform.localScale = Vector3.one * Random.Range(0.12f, 0.22f);
                if (material != null) s.GetComponent<Renderer>().sharedMaterial = material;
                p.spores[i] = s.transform;
                p.vel[i] = new Vector3(Random.Range(-radius, radius), Random.Range(0.5f, 1.1f), Random.Range(-radius, radius)) * 0.5f;
            }
            Destroy(go, Life + 0.1f);
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(1f - age / Life);
            for (int i = 0; i < spores.Length; i++)
            {
                if (spores[i] == null) continue;
                spores[i].localPosition += vel[i] * Time.deltaTime;
                spores[i].localScale = Vector3.one * (0.2f * k);
            }
        }
    }
}
