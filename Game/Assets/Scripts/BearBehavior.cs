using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 곰 행동 모듈 (04c 4-7, 몬스터 쪽). MonsterAI 단계에 따라 움직임을 고르고 단계 판정은 하지 않는다 (DuckBehavior와 같은 구조).
    /// 평온 territory_patrol: 앞마당 안 두 점 사이를 왕복 순찰. 의심 freeze_look: 멈추고 플레이어를 본다. 경계 approach_check: 접근해 확인(전파 없음).
    /// 적대 chase_alone: 단독 추격하고 접촉(bearContactRange)하면 bearAttackInterval마다 bearDamage. 수색 patrol_border: 앞마당 안에서 둘러본다.
    /// 영역성: 어느 단계에서도 앞마당(WorldLayout.BearMin/Max) 밖으로 나가지 않는다. 곰은 전파를 보내지도 받지도 않는다 (종 데이터).
    /// </summary>
    [RequireComponent(typeof(MonsterBrain))]
    public class BearBehavior : MonoBehaviour
    {
        public Vector3 patrolA, patrolB;

        MonsterBrain brain;
        Transform player;
        PlayerActor actor;
        Vector3 searchTarget;
        float pauseTimer, lookPhase;
        bool paused, goingToB = true, searchActive;
        readonly ContactAttack attack = new ContactAttack();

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
            var t = DataHotReload.Store.Current.Tuning;
            switch (stage)
            {
                case AlertStage.Calm: Patrol(sp.patrolSpeed, dt, t); break;
                case AlertStage.Suspicious: FacePlayer(dt); break;
                case AlertStage.Alert: Approach(sp.patrolSpeed, dt, t); break;
                case AlertStage.Hostile: Chase(sp.moveSpeed, dt, t); break;
                case AlertStage.Searching: Search(sp.patrolSpeed * t.bearSearchSpeedScale, dt, t); break;
            }
        }

        // ---- 평온 ----
        void Patrol(float speed, float dt, Tuning t)
        {
            if (paused)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f) paused = false;
                return;
            }
            Vector3 goal = goingToB ? patrolB : patrolA;
            Vector3 to = goal - transform.position; to.y = 0f;
            if (to.magnitude < 0.15f) { goingToB = !goingToB; paused = true; pauseTimer = t.bearPauseSeconds; return; }
            Step(to.normalized, speed, dt);
        }

        // ---- 의심, 경계, 적대, 수색 ----
        void FacePlayer(float dt)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
        }

        void Approach(float speed, float dt, Tuning t)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            if (d.magnitude > t.bearAlertStopDistance) Step(d.normalized, speed, dt);
            else if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
        }

        void Chase(float speed, float dt, Tuning t)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > t.bearContactRange * 0.9f) Step(d.normalized, speed, dt);
            else if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
            if (actor != null && actor.Session != null)
            {
                float dmg = attack.Tick(dt, dist, t.bearContactRange, t.bearAttackInterval, t.bearDamage);
                if (dmg > 0f) actor.Session.Health.Damage(dmg);
            }
        }

        void Search(float speed, float dt, Tuning t)
        {
            lookPhase += dt;
            if (!searchActive) { searchActive = true; PickSearchTarget(t.bearSearchRadius); }
            Vector3 to = searchTarget - transform.position; to.y = 0f;
            if (to.magnitude < 0.3f)
            {
                var e = transform.eulerAngles;
                e.y += Mathf.Cos(lookPhase * 1.6f) * 70f * dt * 1.6f;   // 도착하면 제자리에서 둘러본다
                transform.eulerAngles = e;
                if (Mathf.Repeat(lookPhase, 3f) < dt) PickSearchTarget(t.bearSearchRadius);
            }
            else Step(to.normalized, speed, dt);
        }

        void PickSearchTarget(float radius)
        {
            Vector2 r = Random.insideUnitCircle * radius;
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

        /// <summary>영역성: 앞마당 밖으로 나가지 않는다.</summary>
        public static Vector3 Clamp(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, WorldLayout.BearMinX, WorldLayout.BearMaxX);
            p.z = Mathf.Clamp(p.z, WorldLayout.BearMinZ, WorldLayout.BearMaxZ);
            p.y = 0f;
            return p;
        }
    }
}
