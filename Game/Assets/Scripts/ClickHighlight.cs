using System.Collections.Generic;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 클릭할 수 있는 몬스터의 윤곽선 강조 (11-2, 3단계 후속 PR). 프리미티브 수준: 몬스터의 각 메시를 조금 키워 앞면 컬링으로 뒤집어 겹치면
    /// 몸 둘레에 밝은 테두리가 보인다. PlayerActor가 매 프레임 켜고 끈다 (슬라임 형태, 10m 안, 시야가 닿음, 아직 안 클릭한 개체).
    /// 몬스터 프리팹에 따로 붙이지 않아도 PlayerActor.Register가 런타임에 붙인다 (씬을 고치지 않는다).
    /// </summary>
    public class ClickHighlight : MonoBehaviour
    {
        /// <summary>윤곽선 두께 (메시를 키우는 배율). 카메라가 먼 쿼터뷰라 얇으면 안 보여 1.25로 했다.</summary>
        public const float HullScale = 1.25f;
        public static readonly Color OutlineColor = new Color(0.75f, 1f, 1f);

        readonly List<Renderer> hulls = new List<Renderer>();
        Material hullMaterial;
        bool built;

        public bool Active { get; private set; }
        /// <summary>윤곽선 메시 수 (시험용).</summary>
        public int HullCount { get { Build(); return hulls.Count; } }

        public void Set(bool on)
        {
            Build();
            if (on == Active) return;
            Active = on;
            foreach (var h in hulls) if (h != null) h.enabled = on;
        }

        void Build()
        {
            if (built) return;
            built = true;
            var sources = new List<MeshRenderer>(GetComponentsInChildren<MeshRenderer>(true));
            foreach (var r in sources)
            {
                if (r.GetComponent<TextMesh>() != null || r.name == "Outline") continue;   // 머리 위 표시와 윤곽선 자체는 제외
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.sharedMaterial == null) continue;
                if (hullMaterial == null) hullMaterial = MakeMaterial(r.sharedMaterial);
                var go = new GameObject("Outline");
                go.transform.SetParent(r.transform, false);
                go.transform.localScale = Vector3.one * HullScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var hr = go.AddComponent<MeshRenderer>();
                hr.sharedMaterial = hullMaterial;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hr.receiveShadows = false;
                hr.enabled = false;
                hulls.Add(hr);
            }
        }

        /// <summary>몬스터가 쓰는 재질(URP Lit)을 복사해 앞면을 그리지 않고(뒷면만) 밝은 색과 발광을 준다. 셰이더를 따로 찾지 않아 빌드에서도 빠지지 않는다.</summary>
        static Material MakeMaterial(Material source)
        {
            var m = new Material(source) { name = "ClickOutline" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", OutlineColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", OutlineColor);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f);   // 1 = 앞면 제거 (뒷면만 그려 몸 뒤로 테두리가 보인다)
            if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", OutlineColor * 3f); m.EnableKeyword("_EMISSION"); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            return m;
        }
    }
}
