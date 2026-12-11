using UnityEngine;

namespace Slime
{
    /// <summary>몬스터 머리 위 월드 공간 표시 (2-4). 경계 단계 기호를 TextMesh로 보여 주고, 스크립트 이벤트(❓)는 잠시 덮어쓴다.</summary>
    [RequireComponent(typeof(MonsterBrain))]
    public class MonsterIconView : MonoBehaviour
    {
        /// <summary>글자 크기 (후속 PR: 0.08 → 0.15, 글자 높이 약 0.5m → 1.0m. 쿼터뷰에서 1080p 기준 약 25픽셀 → 50픽셀).</summary>
        public const float IconCharacterSize = 0.15f;
        public float height = 2.1f;
        MonsterBrain brain;
        TextMesh tm;
        float overrideUntil;
        string overrideText;
        Color overrideColor;
        static Font font;

        public string CurrentText => tm != null ? tm.text : "";
        public bool ScriptedActive => Time.time < overrideUntil;

        void Awake()
        {
            brain = GetComponent<MonsterBrain>();
            var go = new GameObject("Icon");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            tm = go.AddComponent<TextMesh>();
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 72;
            tm.characterSize = IconCharacterSize;
            tm.anchor = TextAnchor.LowerCenter;   // 글자가 커져도 아래 끝이 몸 위에 머물고 위로만 자란다
            tm.alignment = TextAlignment.Center;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        /// <summary>단계 표시를 seconds 동안 덮어쓴다 (첫 모방 직후 ❓). 의심도 규칙과 무관한 연출이다.</summary>
        public void ShowScripted(string text, Color color, float seconds)
        {
            overrideText = text; overrideColor = color; overrideUntil = Time.time + seconds;
        }

        void LateUpdate()
        {
            if (tm == null || brain.AI == null) return;
            if (ScriptedActive)
            {
                tm.text = overrideText; tm.color = overrideColor;
            }
            else
            {
                var icon = MonsterIcons.For(brain.AI.Stage);
                string text = icon.Text;
                // 평온은 일정 주기로 바뀐다 (2초마다 ~ 와 ...)
                if (brain.AI.Stage == AlertStage.Calm && Mathf.FloorToInt(Time.time / 2f) % 2 == 1) text = "...";
                tm.text = text; tm.color = icon.Color;
            }
            var cam = Camera.main;
            if (cam != null) tm.transform.rotation = cam.transform.rotation;
        }
    }
}
