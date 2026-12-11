using System.Collections.Generic;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 오리 행동 모듈 (04c 4-7, 몬스터 쪽). MonsterAI 단계에 따라 움직임을 고르고 단계 판정은 하지 않는다 (MushroomBehavior와 같은 구조).
    /// 평온 follow_flock: 무리는 리더(무리 첫 마리)가 호수 앞 반경 flockLeaderRadius 안에서 느리게 배회·정지하고 나머지는 리더에게서 flockFollowMin~Max m를 유지하며 따라간다.
    /// 순찰 오리(patrol)는 무리에 속하지 않고 두 점 사이를 왕복한다. 의심 freeze_look: 멈추고 플레이어를 본다. 경계 approach_check: 접근해 확인.
    /// 적대 chase_spread: 추격하고 접촉(duckContactRange)하면 duckAttackInterval마다 duckDamage. 수색 scatter_search: 흩어져 둘러본다. 전파는 MonsterGroup(같은 종)이 한다.
    /// 리더가 적대·수색이 되면 가장 가까운 평온 오리가 리더를 잇는다 (FlockLeader).
    /// </summary>
    [RequireComponent(typeof(MonsterBrain))]
    public class DuckBehavior : MonoBehaviour
    {
        /// <summary>무리 번호. 순찰 오리는 -1.</summary>
        public int flockId = 0;
        /// <summary>무리 안 순서 (작을수록 먼저 리더). 슬롯 위치 계산에도 쓴다.</summary>
        public int order;
        public bool patrol;
        public Vector3 patrolA, patrolB;
        /// <summary>리더가 배회하는 중심 (호수 앞).</summary>
        public Vector3 flockHome;


        static readonly List<DuckBehavior> All = new List<DuckBehavior>();
        static readonly Dictionary<int, DuckBehavior> Leaders = new Dictionary<int, DuckBehavior>();

        MonsterBrain brain;
        Transform player;
        PlayerActor actor;
        Vector3 wanderTarget, searchTarget;
        float pauseTimer, lookPhase;
        bool paused = true, goingToB = true, searchActive;
        readonly ContactAttack attack = new ContactAttack();

        public bool IsLeader => !patrol && Leaders.TryGetValue(flockId, out var l) && l == this;
        /// <summary>이 무리의 현재 리더 (순찰 오리나 무리가 없으면 null).</summary>
        public DuckBehavior Leader => patrol ? null : ResolveLeader(flockId);

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); foreach (var kv in new List<KeyValuePair<int, DuckBehavior>>(Leaders)) if (kv.Value == this) Leaders.Remove(kv.Key); }

        void Start()
        {
            brain = GetComponent<MonsterBrain>();
            if (flockHome == Vector3.zero) flockHome = transform.position;
            pauseTimer = Random.Range(0.5f, 2f);
            if (patrol) transform.position = patrolA;
        }

        void Awake() { brain = GetComponent<MonsterBrain>(); }

        Transform Player
        {
            get
            {
                if (player == null)
                {
                    var c = FindFirstObjectByType<SlimeController>();
                    if (c != null) { player = c.transform; actor = c.GetComponent<PlayerActor>(); }
                }
                return player;
            }
        }

        void Update()
        {
            if (brain == null || brain.AI == null) return;
            var sp = brain.AI.Species;
            float dt = Time.deltaTime;
            var stage = brain.AI.Stage;
            if (stage != AlertStage.Hostile) attack.Reset();
            if (stage != AlertStage.Searching) searchActive = false;
            switch (stage)
            {
                case AlertStage.Calm: TickCalm(dt, sp.patrolSpeed); break;
                case AlertStage.Suspicious: FacePlayer(dt); break;
                case AlertStage.Alert: Approach(sp.patrolSpeed, dt); break;
                case AlertStage.Hostile: Chase(sp.moveSpeed, dt); break;
                case AlertStage.Searching: Search(sp.patrolSpeed * DataHotReload.Store.Current.Tuning.duckSearchSpeedScale, dt); break;
            }
        }

        // ---- 평온 ----
        void TickCalm(float dt, float speed)
        {
            var t = DataHotReload.Store.Current.Tuning;
            if (patrol) { Patrol(speed * t.duckPatrolSpeedScale, dt); return; }
            var leader = ResolveLeader(flockId);
            if (leader == null || leader == this) LeaderWander(speed * t.duckLeaderSpeedScale, dt);
            else Follow(leader, speed, dt);
        }

        void LeaderWander(float speed, float dt)
        {
            var t = DataHotReload.Store.Current.Tuning;
            if (paused)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f) { paused = false; PickWanderTarget(t.flockLeaderRadius); }
                return;
            }
            Vector3 to = wanderTarget - transform.position; to.y = 0f;
            if (to.magnitude < 0.2f) { paused = true; pauseTimer = Random.Range(t.duckWanderPauseMin, t.duckWanderPauseMax); return; }
            Step(to.normalized, speed, dt);
        }

        void PickWanderTarget(float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                var p = Clamp(flockHome + new Vector3(r.x, 0f, r.y));
                if ((p - transform.position).magnitude > 1.0f) { wanderTarget = p; return; }
            }
            wanderTarget = flockHome;
        }

        void Follow(DuckBehavior leader, float speed, float dt)
        {
            var t = DataHotReload.Store.Current.Tuning;
            Vector3 lp = leader.transform.position;
            Vector3 off = transform.position - lp; off.y = 0f;
            float dist = off.magnitude;
            if (dist > t.flockFollowMax || dist < t.flockFollowMin)
            {
                // 리더 둘레의 자기 자리(순서마다 각도가 다르다)로 간다
                float mid = (t.flockFollowMin + t.flockFollowMax) * 0.5f;
                float ang = (order * 130f + 40f) * Mathf.Deg2Rad;
                Vector3 slot = Clamp(lp + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * mid);
                Vector3 to = slot - transform.position; to.y = 0f;
                if (to.magnitude > 0.3f) { Step(to.normalized, speed, dt); return; }
            }
            // 자리에 있으면 리더 쪽을 본다 (무리끼리 서로 보인다)
            Vector3 face = lp - transform.position; face.y = 0f;
            if (face.sqrMagnitude > 1e-4f) Rotate(face, dt, 200f);
        }

        void Patrol(float speed, float dt)
        {
            if (paused)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f) paused = false;
                return;
            }
            Vector3 goal = goingToB ? patrolB : patrolA;
            Vector3 to = goal - transform.position; to.y = 0f;
            if (to.magnitude < 0.15f) { goingToB = !goingToB; paused = true; pauseTimer = DataHotReload.Store.Current.Tuning.duckPatrolPauseSeconds; return; }
            Step(to.normalized, speed, dt);
        }

        // ---- 의심, 경계, 적대, 수색 ----
        void FacePlayer(float dt)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
        }

        void Approach(float speed, float dt)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            if (d.magnitude > DataHotReload.Store.Current.Tuning.duckAlertStopDistance) Step(d.normalized, speed, dt);
            else if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
        }

        void Chase(float speed, float dt)
        {
            if (Player == null) return;
            var t = DataHotReload.Store.Current.Tuning;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > t.duckContactRange * 0.9f) Step(d.normalized, speed, dt);
            else if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
            if (actor != null && actor.Session != null)
            {
                float dmg = attack.Tick(dt, dist, t.duckContactRange, t.duckAttackInterval, t.duckDamage);
                if (dmg > 0f) actor.Session.Health.Damage(dmg);
            }
        }

        void Search(float speed, float dt)
        {
            lookPhase += dt;
            if (!searchActive) { searchActive = true; PickSearchTarget(); }
            Vector3 to = searchTarget - transform.position; to.y = 0f;
            if (to.magnitude < 0.3f)
            {
                var e = transform.eulerAngles;
                e.y += Mathf.Cos(lookPhase * 1.6f) * 70f * dt * 1.6f;   // 도착하면 제자리에서 둘러본다
                transform.eulerAngles = e;
                if (Mathf.Repeat(lookPhase, 3f) < dt) PickSearchTarget();
            }
            else Step(to.normalized, speed, dt);
        }

        void PickSearchTarget()
        {
            Vector2 r = Random.insideUnitCircle * DataHotReload.Store.Current.Tuning.duckSearchRadius;
            searchTarget = Clamp(transform.position + new Vector3(r.x, 0f, r.y));
        }

        // ---- 이동 ----
        void Step(Vector3 dir, float speed, float dt)
        {
            Rotate(dir, dt, 300f);
            transform.position = Clamp(transform.position + dir * (speed * dt));
        }

        void Rotate(Vector3 dir, float dt, float degPerSec)
        {
            var want = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degPerSec * dt);
        }

        static Vector3 Clamp(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, WorldLayout.DuckMinX, WorldLayout.DuckMaxX);
            p.z = Mathf.Clamp(p.z, WorldLayout.DuckMinZ, WorldLayout.DuckMaxZ);
            p.y = 0f;
            return p;
        }

        // ---- 리더 ----
        /// <summary>무리의 현재 리더를 정한다 (처음에는 order가 가장 작은 오리, 리더가 적대·수색이 되면 FlockLeader.Succeed).</summary>
        public static DuckBehavior ResolveLeader(int flockId)
        {
            var members = new List<DuckBehavior>();
            foreach (var b in All) if (b != null && !b.patrol && b.flockId == flockId && b.brain != null && b.brain.AI != null) members.Add(b);
            if (members.Count == 0) return null;
            members.Sort((a, b) => a.order.CompareTo(b.order));
            int cur = 0;
            if (Leaders.TryGetValue(flockId, out var l)) { int i = members.IndexOf(l); if (i >= 0) cur = i; }
            var pos = new Vector3[members.Count];
            var st = new AlertStage[members.Count];
            for (int i = 0; i < members.Count; i++) { pos[i] = members[i].transform.position; st[i] = members[i].brain.AI.Stage; }
            int next = FlockLeader.Succeed(cur, pos, st);
            Leaders[flockId] = members[next];
            return members[next];
        }
    }
}
