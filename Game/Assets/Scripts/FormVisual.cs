using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 플레이어 형태 프리미티브 표시와 변신 연출 (착수 값: 0.5~1초 크기·색 보간). 로직은 없고 형태 id를 받아 보여 준다.
    /// 슬라임은 구, 버섯은 캡슐 줄기와 반구 갓, 오리는 캡슐 두 개(몸과 머리)와 부리. 형태가 늘면 형태 오브젝트를 추가한다.
    /// 형태마다 가중치(0~1)를 두고 이전 가중치에서 목표 가중치로 보간한다 (변신 도중에 바꿔도 끊기지 않는다).
    /// </summary>
    public class FormVisual : MonoBehaviour
    {
        public Transform slimeBody;
        public Transform mushroomBody;
        public Transform duckBody;
        public Transform bearBody;
        public Color slimeColor = new Color(0.3f, 0.9f, 0.5f);
        public Color mushroomColor = new Color(0.85f, 0.25f, 0.2f);
        public Color duckColor = new Color(0.97f, 0.88f, 0.35f);
        public Color bearColor = new Color(0.45f, 0.28f, 0.15f);

        /// <summary>모방 시작 동작 중 몸을 떠는 표시.</summary>
        public bool Squish;

        string target = Forms.Slime;
        float progress = 1f;
        float duration = 0.75f;
        // 가중치 순서: 슬라임, 버섯, 오리, 곰
        readonly float[] from = { 1f, 0f, 0f, 0f };
        readonly float[] to = { 1f, 0f, 0f, 0f };
        readonly float[] cur = { 1f, 0f, 0f, 0f };
        Renderer slimeRenderer;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>변신이 끝났는가.</summary>
        public bool Settled => progress >= 1f;
        public string Target => target;

        static int Index(string form) => form == "mushroom" ? 1 : form == "duck" ? 2 : form == "bear" ? 3 : 0;

        void Awake()
        {
            if (slimeBody != null) slimeRenderer = slimeBody.GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            Apply();
        }

        public void SetForm(string form, float seconds)
        {
            for (int i = 0; i < cur.Length; i++) { from[i] = cur[i]; to[i] = 0f; }
            to[Index(form)] = 1f;
            target = form;
            duration = Mathf.Max(0.01f, seconds);
            progress = seconds <= 0f ? 1f : 0f;
            Apply();
        }

        void Update()
        {
            if (progress < 1f) progress = Mathf.Min(1f, progress + Time.deltaTime / duration);
            Apply();
        }

        void Apply()
        {
            float k = Mathf.SmoothStep(0f, 1f, progress);
            for (int i = 0; i < cur.Length; i++) cur[i] = Mathf.Lerp(from[i], to[i], k);
            float slime = cur[0], mush = cur[1], duck = cur[2], bear = cur[3];
            if (slimeBody != null)
            {
                float wobble = Squish ? 1f + 0.12f * Mathf.Sin(Time.time * 24f) : 1f;
                slimeBody.localScale = new Vector3(1f / Mathf.Sqrt(wobble), wobble, 1f / Mathf.Sqrt(wobble)) * slime;
                slimeBody.gameObject.SetActive(slime > 0.01f);
                if (slimeRenderer != null)
                {
                    // 변신 중에는 슬라임 몸이 목표 형태 색으로 물든다 (색 보간)
                    block.SetColor(BaseColor, slimeColor * slime + mushroomColor * mush + duckColor * duck + bearColor * bear);
                    slimeRenderer.SetPropertyBlock(block);
                }
            }
            if (mushroomBody != null)
            {
                mushroomBody.localScale = Vector3.one * mush;
                mushroomBody.gameObject.SetActive(mush > 0.01f);
            }
            if (duckBody != null)
            {
                duckBody.localScale = Vector3.one * duck;
                duckBody.gameObject.SetActive(duck > 0.01f);
            }
            if (bearBody != null)
            {
                bearBody.localScale = Vector3.one * bear;
                bearBody.gameObject.SetActive(bear > 0.01f);
            }
        }
    }
}
