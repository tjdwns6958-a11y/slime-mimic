using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 버섯 행동 모듈 (04c 4-7, 몬스터 쪽). MonsterAI 단계에 따라 움직임을 고른다.
    /// 평온 spore_idle: 느린 배회, 가끔 정지해 포자 방출. 의심 freeze_look: 멈추고 플레이어를 본다.
    /// 경계 cringe: 움츠리며 느리게 시야 밖으로. 적대 flee_spread: 도망 (전파는 MonsterGroup이 한다). 수색 look_around: 제자리에서 둘러봄.
    /// 단계 판정은 MonsterAI가 하고 여기에는 이동과 연출만 있다.
    /// </summary>
    [RequireComponent(typeof(MonsterBrain))]
    public class MushroomBehavior : MonoBehaviour
    {
        public Material sporeMaterial;
        /// <summary>배회 반경(시작 위치 기준, m).</summary>
        public float wanderRadius = 3.5f;

        MonsterBrain brain;
        Transform player;
        Vector3 home, wanderTarget;
        float pauseTimer;
        bool paused;
        float lookPhase;
        Vector3 baseScale;

        /// <summary>시험이 볼 수 있는 상태.</summary>
        public bool IsPaused => paused;
        public int SporesEmitted { get; private set; }

        void Start()
        {
            brain = GetComponent<MonsterBrain>();
            home = transform.position;
            baseScale = transform.localScale;
            PickTarget();
            pauseTimer = Random.Range(1f, 3f);
            paused = true;
        }

        Transform Player
        {
            get
            {
                if (player == null)
                {
                    var c = FindFirstObjectByType<SlimeController>();
                    if (c != null) player = c.transform;
                }
                return player;
            }
        }

        void Update()
        {
            if (brain == null || brain.AI == null) return;
            var sp = brain.AI.Species;
            float dt = Time.deltaTime;
            bool cringe = brain.AI.Stage == AlertStage.Alert;
            // 움츠림은 몸을 낮추는 크기 변화로 보인다
            float targetY = cringe ? 0.65f : 1f;
            var s = transform.localScale;
            s.y = Mathf.MoveTowards(s.y, baseScale.y * targetY, dt * 2f);
            transform.localScale = s;

            switch (brain.AI.Stage)
            {
                case AlertStage.Calm: TickCalm(dt, sp.patrolSpeed); break;
                case AlertStage.Suspicious: FacePlayer(dt); break;
                case AlertStage.Alert: MoveAway(sp.patrolSpeed, dt); break;
                case AlertStage.Hostile: MoveAway(sp.moveSpeed, dt); break;
                case AlertStage.Searching: LookAround(dt); break;
            }
        }

        void TickCalm(float dt, float speed)
        {
            if (paused)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f) { paused = false; PickTarget(); }
                return;
            }
            Vector3 to = wanderTarget - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.2f)
            {
                paused = true;
                pauseTimer = Random.Range(2f, 3.5f);
                EmitSpore();   // 가끔 정지해 포자 방출 (무해, 회복용)
                return;
            }
            Step(to.normalized, speed, dt);
        }

        void EmitSpore()
        {
            SporesEmitted++;
            SporePuff.Spawn(transform.position + Vector3.up * 1.0f, sporeMaterial);
        }

        void PickTarget()
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                var p = home + new Vector3(r.x, 0f, r.y);
                p = Clamp(p);
                if ((p - transform.position).magnitude > 1.0f) { wanderTarget = p; return; }
            }
            wanderTarget = home;
        }

        void FacePlayer(float dt)
        {
            if (Player == null) return;
            Vector3 d = Player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) Rotate(d, dt, 360f);
        }

        void MoveAway(float speed, float dt)
        {
            if (Player == null) return;
            Vector3 d = transform.position - Player.position; d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = -transform.forward;
            Step(d.normalized, speed, dt);
        }

        void LookAround(float dt)
        {
            lookPhase += dt;
            var e = transform.eulerAngles;
            e.y += Mathf.Cos(lookPhase * 1.6f) * 70f * dt * 1.6f;   // 제자리에서 좌우로 둘러봄
            transform.eulerAngles = e;
        }

        void Step(Vector3 dir, float speed, float dt)
        {
            Rotate(dir, dt, 240f);
            transform.position = Clamp(transform.position + dir * (speed * dt));
        }

        void Rotate(Vector3 dir, float dt, float degPerSec)
        {
            var want = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degPerSec * dt);
        }

        static Vector3 Clamp(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -WorldLayout.MonsterHalfX, WorldLayout.MonsterHalfX);
            p.z = Mathf.Clamp(p.z, WorldLayout.MonsterMinZ, WorldLayout.MonsterMaxZ);
            p.y = 0f;
            return p;
        }
    }
}
