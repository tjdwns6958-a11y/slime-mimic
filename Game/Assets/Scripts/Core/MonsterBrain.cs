using System.Collections.Generic;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// MonsterAI를 씬에 연결하는 얇은 MonoBehaviour. 감지(Sense)로 Observation을 만들고 Update에서 Tick한다.
    /// 시야는 시야각 120도와 거리 8m(thresholds)에 레이캐스트 가림 판정을 더해 정한다. 로직은 MonsterAI와 Detection에 있다.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class MonsterBrain : MonoBehaviour
    {
        public string speciesId = "duck";
        /// <summary>이해도 클릭과 관찰에서 개체를 구분하는 id (비면 오브젝트 이름).</summary>
        public string individualId;
        public Observation Observed;

        public MonsterAI AI { get; private set; }
        public string Id => string.IsNullOrEmpty(individualId) ? name : individualId;
        /// <summary>머리 높이. 시야 레이의 출발점과 표시 위치 기준.</summary>
        public float eyeHeight = 0.9f;
        public Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        HostileReleaseTracker release;

        void Awake()
        {
            AI = new MonsterAI(speciesId, DataHotReload.Store);
            release = new HostileReleaseTracker();
        }

        // ---- 처리 순서 고정 (후속 PR 2) ----
        // 유니티는 같은 컴포넌트끼리의 Update 순서를 보장하지 않는다. 한 프레임에 여러 개체가 전파를 주고받으면 순서에 따라 의심 진입 수가 판마다 달라졌다.
        // 그래서 개체마다 따로 Tick하지 않고, 그 프레임에 처음 Update된 개체가 id 순서로 모두 Tick한다.
        static readonly List<MonsterBrain> active = new List<MonsterBrain>();
        static bool orderDirty;
        static int tickedFrame = -1;

        /// <summary>켜져 있는 개체를 Tick하는 순서 (id 순, 같으면 이름 순). PlayerActor의 몬스터 등록 순서도 같은 규칙이라 둘은 함께 바꾼다.</summary>
        public static IReadOnlyList<MonsterBrain> TickOrder
        {
            get
            {
                if (orderDirty) { active.Sort(CompareById); orderDirty = false; }
                return active;
            }
        }

        static int CompareById(MonsterBrain a, MonsterBrain b)
        {
            int c = string.CompareOrdinal(a.Id, b.Id);
            return c != 0 ? c : string.CompareOrdinal(a.name, b.name);
        }

        void OnEnable() { active.Add(this); orderDirty = true; }
        void OnDisable() { active.Remove(this); }

        void Update()
        {
            if (tickedFrame == Time.frameCount) return;
            tickedFrame = Time.frameCount;
            float dt = Time.deltaTime;
            var order = TickOrder;
            for (int i = 0; i < order.Count; i++) if (order[i].AI != null) order[i].AI.Tick(dt, order[i].Observed);
        }

        /// <summary>체크포인트 복귀 때 호출 (추적 시간 초기화).</summary>
        public void ResetSenses() { release?.Reset(); Observed = default; }

        /// <summary>이 몬스터의 시야가 target(월드 위치)에 닿는가: 시야각, 거리, 가림.</summary>
        public bool CanSee(Vector3 target, Transform ignoreRoot = null)
        {
            var th = DataHotReload.Store.Current.Thresholds;
            var sp = AI.Species;   // 종 값이 우선, 없으면 thresholds 기본값
            if (!Detection.InCone(transform.position, transform.forward, target, sp.SightAngle(th), sp.SightRange(th))) return false;
            return !Blocked(Eye, target, ignoreRoot);
        }

        /// <summary>두 점 사이를 벽(몬스터와 플레이어가 아닌 콜라이더)이 막는가.</summary>
        public static bool Blocked(Vector3 from, Vector3 to, Transform ignoreRoot)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-4f) return false;
            var hits = Physics.RaycastAll(from, d / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c.GetComponentInParent<MonsterBrain>() != null) continue;
                if (c.GetComponentInParent<SlimeController>() != null) continue;
                if (c.GetComponentInParent<BreakableObstacle>() != null) continue;   // 장애물은 낮아 시야를 막지 않는다 (플레이어 이동만 막는다)
                if (ignoreRoot != null && c.transform.IsChildOf(ignoreRoot)) continue;
                return true;
            }
            return false;
        }

        /// <summary>플레이어 위치와 형태, 소음으로 Observation을 만든다. others는 같은 종 다른 개체 판정용.</summary>
        public void Sense(Transform player, string playerForm, NoiseLevel noise, IReadOnlyList<MonsterBrain> others, float dt, bool callSignal = false)
        {
            Vector3 target = player.position + Vector3.up * 0.5f;
            bool inCave = WorldLayout.InCave(player.position);
            bool sight = !inCave && CanSee(target, player);
            float dist = Vector3.Distance(transform.position, player.position);

            bool other = false;
            if (sight && others != null)
            {
                foreach (var o in others)
                {
                    if (o == this || o.speciesId != speciesId) continue;
                    if (CanSee(o.Eye)) { other = true; break; }
                }
            }
            bool releaseMet = AI.Stage == AlertStage.Hostile && release.Tick(dt, sight, dist, DataHotReload.Store.Current.Tuning.hostileReleaseDistance, DataHotReload.Store.Current.Tuning.hostileReleaseSeconds);
            if (AI.Stage != AlertStage.Hostile) release.Reset();

            Observed = new Observation
            {
                PlayerForm = playerForm,
                InSight = sight,
                Distance = dist,
                Noise = inCave ? NoiseLevel.None : noise,
                OtherSameSpeciesInSight = other,
                HostileReleaseMet = releaseMet,
                // 울음 신호: 사용 중이고 같은 종(오리 형태 vs 오리)이 반경 안일 때 증가분 x0.5
                GainDampened = callSignal && speciesId == playerForm && dist <= DataHotReload.Store.Current.Tuning.callSignalRadius,
            };
        }
    }
}
