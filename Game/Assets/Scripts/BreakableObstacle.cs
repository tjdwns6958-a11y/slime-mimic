using System.Collections.Generic;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 부서지는 장애물(통나무 더미)을 씬에 연결하는 얇은 MonoBehaviour (04c 4-8). 체력 규칙은 Breakable(순수 C#)에 있다.
    /// 플레이어는 막고(콜라이더) 몬스터의 시야는 막지 않는다 (MonsterBrain.Blocked가 건너뛴다). 피해마다 흔들리고, 월드 공간에 남은 체력을 보이며,
    /// 부서지면 모습과 콜라이더가 사라져 길이 열린다. 체크포인트 복귀 때는 되살리지 않는다.
    /// </summary>
    public class BreakableObstacle : MonoBehaviour
    {
        static readonly List<BreakableObstacle> all = new List<BreakableObstacle>();
        public static IReadOnlyList<BreakableObstacle> All => all;

        /// <summary>눈에 보이는 부분 (부서지면 끈다, 콜라이더는 이 오브젝트 자신에 있다).</summary>
        public Transform visual;
        public Breakable Rules { get; private set; }
        public bool IsBroken => Rules != null && Rules.Broken;
        /// <summary>시험이 보는 상태: 지금까지 받은 흔들림 횟수.</summary>
        public int HitCount { get; private set; }

        Collider col;
        TextMesh hp;
        Vector3 visualHome;
        float shake;
        const float ShakeSeconds = 0.3f;

        void Awake()
        {
            col = GetComponent<Collider>();
            Rules = new Breakable(DataHotReload.Store.Current.Tuning.obstacleHealth);
            Rules.Hurt += () => { shake = ShakeSeconds; HitCount++; };
            Rules.Broke += OnBroke;
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual != null) visualHome = visual.localPosition;
            var go = new GameObject("HP");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            hp = go.AddComponent<TextMesh>();
            var f = KoreanFont.Get();
            hp.font = f;
            hp.fontSize = 48;
            hp.characterSize = 0.08f;
            hp.anchor = TextAnchor.MiddleCenter;
            hp.alignment = TextAlignment.Center;
            hp.color = new Color(1f, 0.95f, 0.7f);
            go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            RefreshText();
        }

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        /// <summary>앞발 등의 피해. 받았으면 true.</summary>
        public bool Hit(float damage)
        {
            bool ok = Rules.Hit(damage);
            if (ok) RefreshText();
            return ok;
        }

        /// <summary>origin에서 이 장애물까지의 수평 거리 (콜라이더 가장 가까운 점 기준, 폭이 넓어 중심 거리로 재면 어긋난다).</summary>
        public float DistanceFrom(Vector3 origin)
        {
            if (col == null) return float.MaxValue;
            Vector3 o = origin; o.y = col.bounds.center.y;
            Vector3 p = col.ClosestPoint(o);
            p.y = o.y;
            return Vector3.Distance(o, p);
        }

        /// <summary>origin에서 radius 안의 가장 가까운 안 부서진 장애물 (없으면 null).</summary>
        public static BreakableObstacle Nearest(Vector3 origin, float radius)
        {
            BreakableObstacle best = null;
            float bestD = radius + 1e-4f;
            foreach (var o in all)
            {
                if (o == null || o.IsBroken) continue;
                float d = o.DistanceFrom(origin);
                if (d <= bestD) { bestD = d; best = o; }
            }
            return best;
        }

        /// <summary>새 판 시작: 깬 장애물을 되살린다 (체력, 콜라이더, 모습, 표시 문구). 체크포인트 복귀에서는 부르지 않는다.</summary>
        public void Revive()
        {
            Rules.Revive();
            shake = 0f;
            HitCount = 0;
            if (col != null) col.enabled = true;
            if (visual != null) { visual.gameObject.SetActive(true); visual.localPosition = visualHome; }
            if (hp != null) hp.gameObject.SetActive(true);
            RefreshText();
        }

        void OnBroke()
        {
            if (col != null) col.enabled = false;
            if (visual != null) visual.gameObject.SetActive(false);
            if (hp != null) hp.gameObject.SetActive(false);
        }

        void RefreshText()
        {
            if (hp != null) hp.text = "통나무 " + Mathf.CeilToInt(Rules.Current) + "/" + Mathf.CeilToInt(Rules.Max);
        }

        void LateUpdate()
        {
            if (visual != null && !IsBroken)
            {
                if (shake > 0f)
                {
                    shake = Mathf.Max(0f, shake - Time.deltaTime);
                    float k = shake / ShakeSeconds;
                    visual.localPosition = visualHome + new Vector3(Mathf.Sin(Time.time * 70f), 0f, Mathf.Cos(Time.time * 53f)) * (0.12f * k);
                }
                else visual.localPosition = visualHome;
            }
            var cam = Camera.main;
            if (cam != null && hp != null) hp.transform.rotation = cam.transform.rotation;
        }
    }
}
