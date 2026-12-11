using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 오리 머리 위 대화창 (월드 공간 말풍선, 4-7 대화창 읽기). 플레이어가 오리 형태이고 오리 이해도 30% 이상이며
    /// 오리가 10m 안에 있고 시야가 막히지 않았을 때만 그 오리의 현재 단계를 한국어 한 줄로 말한다 (표시 조건과 문구는 DuckDialogue).
    /// </summary>
    [RequireComponent(typeof(MonsterBrain))]
    public class DuckDialogueView : MonoBehaviour
    {
        public float height = 2.9f;
        /// <summary>말풍선 배경 재질 (씬 생성기가 채운다, 없으면 글자만).</summary>
        public Material bubbleMaterial;

        MonsterBrain brain;
        PlayerActor actor;
        TextMesh tm;
        Transform root, bg;
        string shown;

        /// <summary>시험이 보는 상태.</summary>
        public bool Visible => root != null && root.gameObject.activeSelf;
        public string CurrentText => tm != null ? tm.text : "";

        void Awake()
        {
            brain = GetComponent<MonsterBrain>();
            var go = new GameObject("Dialogue");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            root = go.transform;
            var text = new GameObject("Text");
            text.transform.SetParent(root, false);
            tm = text.AddComponent<TextMesh>();
            var f = KoreanFont.Get();
            tm.font = f;
            tm.fontSize = 48;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            text.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            if (bubbleMaterial != null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Bubble";
                q.transform.SetParent(root, false);
                q.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                q.GetComponent<Renderer>().sharedMaterial = bubbleMaterial;
                bg = q.transform;
            }
            root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (brain.AI == null) return;
            if (actor == null) actor = FindFirstObjectByType<PlayerActor>();
            bool show = false;
            if (actor != null && actor.Session != null)
            {
                float dist = Vector3.Distance(actor.transform.position, transform.position);
                bool clear = dist <= DataHotReload.Store.Current.Tuning.dialogueReadDistance && !MonsterBrain.Blocked(actor.Eye, brain.Eye, actor.transform);
                show = DuckDialogue.CanRead(actor.Session.Machine.Form, actor.Session.Understanding, DataHotReload.Store.Current.Tuning, dist, clear);
            }
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            string line = DuckDialogue.Line(brain.AI.Stage);
            if (line != shown)
            {
                shown = line;
                tm.text = line;
                if (bg != null)
                {
                    var b = tm.GetComponent<MeshRenderer>().localBounds.size;
                    bg.localScale = new Vector3(Mathf.Max(0.6f, b.x + 0.3f), Mathf.Max(0.3f, b.y + 0.2f), 1f);
                }
            }
            var cam = Camera.main;
            if (cam != null) root.rotation = cam.transform.rotation;
        }
    }
}
