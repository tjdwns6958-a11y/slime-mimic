using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    /// <summary>
    /// 5단계 곰과 장애물 (구역 4): 배치, 안전 관찰 지점, 앞발 3회로 장애물 파괴와 통과, 앞발 경계값, S1(곰에게 4m에서 버섯 vs 오리 형태),
    /// S3(오리 곁 6m 안 앞발 소음), 곰 접촉 피해 25와 앞마당 이탈 제한, 전파 없음, 종료 지점을 실제 씬에서 시험한다.
    /// 시나리오 시험은 몬스터의 행동 모듈을 끄고 자세를 고정해 결과를 결정적으로 만든다 (행동 모듈은 별도 시험).
    /// 판정 시간은 Time.deltaTime 누적(시뮬레이션 시간)으로 잰다.
    /// </summary>
    public class BearScenarioTests
    {
        PlayerActor actor;
        SlimeController slime;
        MonsterBrain bear;
        BreakableObstacle obstacle;
        MonsterBrain[] flock;
        MonsterBrain duckPatrol;
        MonsterBrain[] mushrooms;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f; Time.captureFramerate = 0;
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        IEnumerator Load(bool freeze = true)
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            actor = Object.FindFirstObjectByType<PlayerActor>();
            slime = actor.GetComponent<SlimeController>();
            actor.GetComponent<SlimeInput>().enabled = false;
            slime.ReturnToCheckpoint();
            bear = actor.Monsters.Single(m => m.speciesId == "bear");
            obstacle = Object.FindFirstObjectByType<BreakableObstacle>();
            var ducks = actor.Monsters.Where(m => m.speciesId == "duck").ToList();
            flock = ducks.Where(m => m.GetComponent<DuckBehavior>().flockId == 0).OrderBy(m => m.GetComponent<DuckBehavior>().order).ToArray();
            duckPatrol = ducks.Single(m => m.GetComponent<DuckBehavior>().patrol);
            mushrooms = actor.Monsters.Where(m => m.speciesId == "mushroom").ToArray();
            if (freeze)
            {
                bear.GetComponent<BearBehavior>().enabled = false;
                foreach (var d in ducks) d.GetComponent<DuckBehavior>().enabled = false;
                foreach (var m in mushrooms) m.GetComponent<MushroomBehavior>().enabled = false;
            }
        }

        static void Place(MonsterBrain b, Vector3 pos, float yaw) => b.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

        void CalmAll() { foreach (var b in actor.Monsters) b.AI.ResetToCalm(); }

        /// <summary>시뮬레이션 시간으로 seconds 동안 흘린다.</summary>
        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.deltaTime; }
        }

        /// <summary>target 종의 형태가 된다: 대상을 자세 고정하고 그 뒤(시야 밖)에서 모방한다. 끝나면 모든 몬스터를 평온으로 되돌린다.</summary>
        IEnumerator BecomeForm(string species, float understanding, MonsterBrain target, Vector3 targetPos, float targetYaw, Vector3 slimePos)
        {
            actor.Session.Understanding.Add(species, understanding);
            float giveUp = Time.time + 20f;
            while (actor.Session.Machine.Form != species && Time.time < giveUp)
            {
                CalmAll();
                Place(target, targetPos, targetYaw);
                slime.Teleport(slimePos);
                yield return null;
                actor.TryMimic();
                float t = 0f;
                while (actor.Session.Machine.Form != species && t < 1.5f) { yield return null; t += Time.deltaTime; }
            }
            Assert.AreEqual(species, actor.Session.Machine.Form, species + " 형태가 되지 못했다");
            CalmAll();
        }

        IEnumerator BecomeBear() =>
            BecomeForm("bear", 10f, bear, new Vector3(0f, 0f, 71f), 90f, new Vector3(0f, 0f, 67.5f));   // 곰은 +x를 본다, 3.5m 남쪽 = 옆(시야 밖)

        // ---- 배치 ----
        [UnityTest]
        public IEnumerator Zone4_has_one_bear_patrolling_z71_and_a_low_breakable_obstacle_closing_the_gap_between_rock_walls()
        {
            yield return Load();
            Assert.AreEqual(1, actor.Monsters.Count(m => m.speciesId == "bear"), "곰 1마리");
            var bb = bear.GetComponent<BearBehavior>();
            Assert.AreEqual(WorldLayout.BearPatrolA, bb.patrolA);
            Assert.AreEqual(WorldLayout.BearPatrolB, bb.patrolB);
            Assert.AreEqual(2f, bear.AI.Species.patrolSpeed, "순찰 2m/초");
            Assert.AreEqual(3f, bear.AI.Species.moveSpeed, "추격 3m/초");
            Assert.AreEqual(8f, bear.AI.Species.vigilanceRadius, "감시 반경 8m");
            Assert.IsNotNull(obstacle);
            Assert.AreEqual(3f, obstacle.Rules.Max, "체력 3 (tuning.json)");
            Assert.AreEqual(WorldLayout.ObstacleCenter, obstacle.transform.position);
            var box = obstacle.GetComponent<BoxCollider>();
            Assert.IsNotNull(box);
            Assert.Less(box.bounds.size.y, 1f, "낮은 장애물");
            Assert.AreEqual(4f, box.bounds.size.x, 1e-3f, "벽 사이 4m를 메운다");
            var walls = GameObject.Find("BearWalls").GetComponentsInChildren<Collider>();
            Assert.AreEqual(2, walls.Length);
            Assert.AreEqual(2f, walls.Min(w => Mathf.Abs(w.bounds.min.x) < Mathf.Abs(w.bounds.max.x) ? Mathf.Abs(w.bounds.min.x) : Mathf.Abs(w.bounds.max.x)), 1e-3f, "벽은 |x| 2부터");
            Assert.AreEqual(20f, walls.Max(w => Mathf.Max(Mathf.Abs(w.bounds.min.x), Mathf.Abs(w.bounds.max.x))), 1e-3f, "벽은 |x| 20까지");
            Assert.IsNotNull(GameObject.Find("BearObservePoint"), "안전 관찰 지점 표시");
            Assert.IsNotNull(GameObject.Find("GoalMarker"), "종료 지점 표시");
            Assert.IsNotNull(GameObject.Find("ObserveCover").GetComponent<Collider>(), "가림 바위는 시야를 막는다");
        }

        [UnityTest]
        public IEnumerator Obstacle_blocks_the_player_and_the_walls_leave_no_way_around_but_does_not_block_sight()
        {
            yield return Load();
            Place(bear, new Vector3(-9f, 0f, 66f), 270f);
            foreach (float x in new[] { 0f, 1.5f, -1.5f, 3.5f, -6f, 12f })
            {
                slime.Teleport(new Vector3(x, 0f, 73.5f));
                yield return null;
                float t = 0f;
                while (t < 2.5f) { slime.SetWorldMove(Vector3.forward); yield return null; t += Time.deltaTime; }
                slime.SetWorldMove(Vector3.zero);
                Assert.Less(slime.transform.position.z, 75.2f, $"x={x}: 장애물과 벽을 못 넘는다");
            }
            // 시야: 장애물은 가리지 않고 바위 벽은 가린다
            Assert.IsFalse(MonsterBrain.Blocked(new Vector3(0f, 1.5f, 73f), new Vector3(0f, 0.5f, 79f), null), "장애물 너머가 보인다");
            Assert.IsFalse(MonsterBrain.Blocked(new Vector3(0f, 0.9f, 73f), new Vector3(0f, 0.5f, 79f), null));
            Assert.IsTrue(MonsterBrain.Blocked(new Vector3(5f, 1.5f, 73f), new Vector3(5f, 0.5f, 79f), null), "바위 벽은 시야를 막는다");
        }

        // ---- 안전 관찰 지점 ----
        [UnityTest]
        public IEnumerator Observation_point_gives_bear_understanding_from_a_click_and_4_seconds_of_observation_without_alerting_ducks_or_the_bear()
        {
            yield return Load(freeze: false);
            Time.timeScale = 3f;
            slime.Teleport(WorldLayout.BearObservePoint);
            yield return null; yield return null;
            Assert.IsTrue(actor.TryClick(bear), "10m 안, 시야 안: 클릭 +5");
            Assert.AreEqual(5f, actor.Session.Understanding.Get("bear"), 1e-3f);
            var log = new StringBuilder();
            float t = 0f, next = 0f;
            while (t < 4.6f)
            {
                if (t >= next) { log.AppendLine($"관찰 t={t:0.0}s bear={bear.transform.position} dist={Vector3.Distance(slime.transform.position, bear.transform.position):0.0} understanding={actor.Session.Understanding.Get("bear"):0.0} bearStage={bear.AI.Stage} duckPatrol={duckPatrol.AI.Stage}/{duckPatrol.AI.Suspicion:0.0}"); next += 1f; }
                yield return null; t += Time.deltaTime;
            }
            Debug.Log(log.ToString());
            Assert.AreEqual(10f, actor.Session.Understanding.Get("bear"), 1e-3f, "클릭 5 + 관찰 5 = 10%");
            Assert.IsTrue(actor.Session.Understanding.IsUnlocked("bear", "mimic"));
            Assert.IsTrue(actor.Session.Understanding.IsUnlocked("bear", "paw_attack"));
            Assert.AreEqual(AlertStage.Calm, bear.AI.Stage, "곰은 감시 반경 밖이라 평온");
            Assert.AreEqual(0f, bear.AI.Suspicion, 1e-3f);
            Assert.AreEqual(AlertStage.Calm, duckPatrol.AI.Stage, "순찰 오리도 평온 (가림 바위)");
        }

        [UnityTest]
        public IEnumerator Cover_rock_hides_the_observation_point_from_the_whole_duck_patrol_line()
        {
            yield return Load();
            var eyeP = WorldLayout.BearObservePoint + Vector3.up * 0.5f;
            for (float z = WorldLayout.DuckPatrolB.z; z <= WorldLayout.DuckPatrolA.z + 1e-4f; z += 0.5f)
                Assert.IsTrue(MonsterBrain.Blocked(new Vector3(WorldLayout.DuckPatrolA.x, 0.9f, z), eyeP, null), $"오리 z={z}: 가려진다");
            GameObject.Find("ObserveCover").GetComponent<Collider>().enabled = false;
            Assert.IsFalse(MonsterBrain.Blocked(new Vector3(WorldLayout.DuckPatrolA.x, 0.9f, WorldLayout.DuckPatrolA.z), eyeP, null), "바위를 치우면 보인다 (바위가 가린 것이다)");
        }

        // ---- 앞발 공격 ----
        [UnityTest]
        public IEnumerator Paw_attack_three_hits_break_the_obstacle_and_open_the_way_and_the_bear_form_is_shown()
        {
            yield return Load();
            Place(bear, new Vector3(-9f, 0f, 66f), 270f);
            yield return BecomeBear();
            yield return Wait(1f);
            var fv = slime.GetComponent<FormVisual>();
            Assert.IsTrue(fv.bearBody.gameObject.activeSelf, "곰 형태가 보인다");
            Assert.IsFalse(fv.slimeBody.gameObject.activeSelf);
            slime.Teleport(new Vector3(0f, 0f, 74f));
            slime.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            var col = obstacle.GetComponent<Collider>();
            var log = new StringBuilder();
            for (int i = 1; i <= 3; i++)
            {
                CalmAll();
                Assert.IsTrue(actor.UseSkill(), $"앞발 {i}회");
                Assert.AreEqual(NoiseLevel.Medium, actor.Session.CurrentNoise, "사용 순간부터 소음 중간");
                Assert.AreSame(obstacle, actor.LastPawTarget);
                Assert.AreEqual(3 - i, obstacle.Rules.Current, 1e-4f, $"{i}회 뒤 체력");
                log.AppendLine($"앞발 {i}회 체력 {obstacle.Rules.Current} 소음 {actor.Session.CurrentNoise} 곰 의심도 {bear.AI.Suspicion:0.0}");
                if (i < 3)
                {
                    Assert.IsFalse(obstacle.IsBroken);
                    Assert.IsTrue(col.enabled, "부서지기 전에는 길이 막혀 있다");
                    yield return Wait(1.05f);
                }
            }
            Debug.Log(log.ToString());
            Assert.IsTrue(obstacle.IsBroken, "3회에 부서진다");
            Assert.IsFalse(col.enabled, "콜라이더가 사라진다");
            Assert.IsFalse(obstacle.visual.gameObject.activeSelf, "모습이 사라진다");
            Assert.AreEqual(3, obstacle.HitCount, "피해마다 흔들림");
            // 통과: 장애물 자리를 지나 z 78 이상으로
            float t = 0f;
            while (t < 3f && slime.transform.position.z < 78f) { slime.SetWorldMove(Vector3.forward); yield return null; t += Time.deltaTime; }
            slime.SetWorldMove(Vector3.zero);
            Assert.Greater(slime.transform.position.z, 77f, "부서진 길로 통과한다");
            // 깬 길은 체크포인트 복귀 때도 되살리지 않는다
            actor.DebugReturn();
            yield return null;
            Assert.IsTrue(obstacle.IsBroken, "복귀해도 깬 길은 유지");
            Assert.IsFalse(obstacle.GetComponent<Collider>().enabled);
        }

        [UnityTest]
        public IEnumerator Paw_attack_range_boundary_air_swing_and_unlock_and_cooldown()
        {
            yield return Load();
            Place(bear, new Vector3(-9f, 0f, 66f), 270f);
            Assert.IsFalse(actor.UseSkill(), "슬라임 상태");
            Assert.AreEqual(SkillResult.NotMimicking, actor.LastSkillResult);
            yield return BecomeBear();
            // 반경 2.5m 밖: 허공 앞발 (소음만, 피해 없음)
            slime.Teleport(new Vector3(0f, 0f, 72.8f));
            yield return null;
            Assert.IsTrue(actor.UseSkill(), "허공 앞발도 쓸 수 있다");
            Assert.IsNull(actor.LastPawTarget, "2.6m: 닿지 않는다");
            Assert.AreEqual(3f, obstacle.Rules.Current);
            Assert.AreEqual(NoiseLevel.Medium, actor.Session.CurrentNoise, "허공이어도 소음은 난다");
            // 재사용 대기 1초 안에는 못 쓴다
            Assert.IsFalse(actor.UseSkill());
            Assert.AreEqual(SkillResult.Active, actor.LastSkillResult);
            yield return Wait(1.1f);
            Assert.AreEqual(NoiseLevel.None, actor.Session.CurrentNoise, "1초 뒤 소음 끝");
            // 반경 안 (2.45m)
            slime.Teleport(new Vector3(0f, 0f, 72.95f));
            yield return null;
            Assert.IsTrue(actor.UseSkill());
            Assert.AreSame(obstacle, actor.LastPawTarget, "2.45m: 닿는다");
            Assert.AreEqual(2f, obstacle.Rules.Current);
            // 장애물이 폭 4m라 옆에서도 닿는다 (중심 거리가 아니라 가장 가까운 점 기준)
            yield return Wait(1.1f);
            slime.Teleport(new Vector3(1.9f, 0f, 73.2f));   // 중심에서 약 3.2m지만 면까지는 2.2m
            yield return null;
            Assert.IsTrue(actor.UseSkill());
            Assert.AreSame(obstacle, actor.LastPawTarget, "중심까지 3m 넘어도 면까지 2.5m 안이면 닿는다");
        }

        // ---- S3 ----
        [UnityTest]
        public IEnumerator S3_paw_noise_raises_a_nearby_duck_that_cannot_see_the_player_by_the_noise_amount()
        {
            yield return Load();
            Place(bear, new Vector3(-9f, 0f, 66f), 270f);
            yield return BecomeBear();
            Time.captureFramerate = 60;   // 프레임 길이 고정: 시간 흔들림 제거 (6단계 후속)
            var d = DataHotReload.Store.Current;
            float expected = d.Noise.ValueOf(NoiseLevel.Medium) * d.Multipliers.Get(d.Reactions.GetLevel("duck", "bear")) * d.Tuning.pawNoiseSeconds;
            var log = new StringBuilder();

            Vector3 duckPos = new Vector3(1.2f, 0f, 60.5f), slimePos = new Vector3(1.2f, 0f, 55.5f);   // 5m, 오리는 북쪽(플레이어 반대)을 본다

            CalmAll();
            Place(duckPatrol, duckPos, 0f);
            slime.Teleport(slimePos);
            yield return null; yield return null;
            Assert.IsFalse(duckPatrol.Observed.InSight, "오리는 플레이어를 보지 못한다");
            Assert.LessOrEqual(Vector3.Distance(duckPos, slimePos), 6f);
            float t0 = 0f;
            while (t0 < 2f) { yield return null; t0 += Time.deltaTime; }
            float without = duckPatrol.AI.Suspicion;
            log.AppendLine($"S3 앞발 없음 2초 의심도 {without:0.0} (감시 반경 가산만)");

            CalmAll();
            Place(duckPatrol, duckPos, 0f);
            slime.Teleport(slimePos);
            yield return null;
            Assert.IsTrue(actor.UseSkill(), "곰 형태 앞발 (허공)");
            float t1 = 0f;
            while (t1 < 2f) { yield return null; t1 += Time.deltaTime; }
            float with = duckPatrol.AI.Suspicion;
            log.AppendLine($"S3 앞발 사용 2초 의심도 {with:0.0} (시야 밖, 소음 기대 +{expected:0.0})");
            Debug.Log(log.ToString());
            Assert.Greater(without, 0f, "감시 반경 가산은 오른다");
            Assert.AreEqual(expected, with - without, 0.5f, "시야와 무관하게 소음만큼 더 오른다");
            Assert.IsFalse(duckPatrol.Observed.InSight);
        }

        // ---- S1 ----
        [UnityTest]
        public IEnumerator S1_bear_at_4m_gains_suspicion_faster_against_duck_form_than_mushroom_form()
        {
            yield return Load();
            Place(bear, new Vector3(0f, 0f, 71f), 90f);   // +x를 본다
            // 버섯 형태 (구역 2 버섯 뒤쪽에서 모방)
            yield return BecomeForm("mushroom", 10f, mushrooms[0], new Vector3(-2.5f, 0f, 18f), 180f, new Vector3(-2.5f, 0f, 20.5f));
            float mush = 0f, duck = 0f;
            var log = new StringBuilder();
            yield return MeasureBear("mushroom", g => mush = g, log);
            actor.ReleaseMimic();
            yield return null;
            // 오리 형태
            yield return BecomeForm("duck", 10f, flock[0], WorldLayout.DuckFlockSpawns[0], 90f, WorldLayout.DuckFlockSpawns[0] + new Vector3(-2f, 0f, 0f));
            Assert.AreEqual("duck", actor.Session.Machine.Form);
            yield return MeasureBear("duck", g => duck = g, log);
            Debug.Log(log.ToString());
            var d = DataHotReload.Store.Current;
            float Rate(string form)
            {
                var t = d.Thresholds;
                float sight = t.sightNearValue * (t.sightFarDistance - 4f) / (t.sightFarDistance - t.sightNearDistance);   // 4m
                return sight * d.Multipliers.Get(d.Reactions.GetLevel("bear", form)) + t.vigilanceBonus - t.naturalDecay;
            }
            float rm = Rate("mushroom");
            float rd = Rate("duck");
            Assert.Greater(duck, mush, "오리 형태가 곰 앞에서 더 빠르게 의심에 닿는다");
            Assert.AreEqual(rm * 1.5f, mush, 1.5f, "버섯 형태 증가율 (x0.5)");
            Assert.AreEqual(rd * 1.5f, duck, 1.5f, "오리 형태 증가율 (x1)");
        }

        /// <summary>곰 정면 4m에 서서 1.5초 동안 곰의 의심도 증가량을 잰다 (시간, 개체, 의심도, 단계를 한 줄씩 로그).</summary>
        IEnumerator MeasureBear(string form, System.Action<float> gain, StringBuilder log)
        {
            CalmAll();
            Place(bear, new Vector3(0f, 0f, 71f), 90f);
            slime.Teleport(new Vector3(4f, 0f, 71f));
            yield return null;
            Assert.AreEqual(form, actor.Session.Machine.Form);
            float t = 0f, next = 0f;
            while (t < 1.5f)
            {
                if (t >= next) { next += 0.5f; log.AppendLine($"S1 t={t:0.0}s bear vs {form} suspicion={bear.AI.Suspicion:0.0} stage={bear.AI.Stage} sight={bear.Observed.InSight} dist={bear.Observed.Distance:0.0}"); }
                yield return null; t += Time.deltaTime;
            }
            log.AppendLine($"S1 {form}: 1.5초 뒤 의심도 {bear.AI.Suspicion:0.0}");
            gain(bear.AI.Suspicion);
            CalmAll();
        }

        // ---- 곰 접촉, 영역성, 전파 ----
        [UnityTest]
        public IEnumerator Hostile_bear_in_contact_hits_25_every_second()
        {
            yield return Load(freeze: false);
            Place(bear, new Vector3(0f, 0f, 71f), 90f);
            slime.Teleport(new Vector3(0.6f, 0f, 71f));
            yield return null;
            float hp0 = actor.Session.Health.Current;
            bear.AI.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Hostile, bear.AI.Stage);
            yield return Wait(1.5f);
            Assert.AreEqual(50f, hp0 - actor.Session.Health.Current, 0.01f, "접촉 직후 25 + 1초 뒤 25");
        }

        [UnityTest]
        public IEnumerator Hostile_bear_never_leaves_its_yard_even_when_chasing()
        {
            yield return Load(freeze: false);
            Time.timeScale = 3f;
            Place(bear, new Vector3(0f, 0f, 66f), 180f);
            slime.Teleport(new Vector3(0f, 0f, 58f));   // 앞마당 밖 남쪽
            yield return null;
            bear.AI.AddSuspicion(100f);
            float t = 0f, minZ = 1e9f;
            while (t < 8f)
            {
                yield return null; t += Time.deltaTime;
                var p = bear.transform.position;
                minZ = Mathf.Min(minZ, p.z);
                Assert.GreaterOrEqual(p.z, WorldLayout.BearMinZ - 1e-3f, "앞마당 남쪽 경계를 넘지 않는다");
                Assert.LessOrEqual(p.z, WorldLayout.BearMaxZ + 1e-3f);
                Assert.LessOrEqual(Mathf.Abs(p.x), WorldLayout.BearMaxX + 1e-3f);
            }
            Assert.AreEqual(WorldLayout.BearMinZ, minZ, 0.05f, "경계까지는 추격한다");
            // 동쪽 바깥으로 도망쳐도
            Place(bear, new Vector3(5f, 0f, 71f), 90f);
            slime.Teleport(new Vector3(16f, 0f, 71f));
            t = 0f;
            while (t < 6f) { yield return null; t += Time.deltaTime; Assert.LessOrEqual(bear.transform.position.x, WorldLayout.BearMaxX + 1e-3f); }
        }

        [UnityTest]
        public IEnumerator Bear_patrols_between_the_two_points_at_2_m_per_second_while_calm()
        {
            yield return Load(freeze: false);
            Time.timeScale = 3f;
            slime.Teleport(new Vector3(0f, 0f, 10f));   // 멀리 (영향 없음)
            yield return null;
            float minX = 1e9f, maxX = -1e9f, t = 0f;
            Vector3 last = bear.transform.position;
            float maxStep = 0f;
            while (t < 14f)
            {
                yield return null; t += Time.deltaTime;
                var p = bear.transform.position;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                maxStep = Mathf.Max(maxStep, Vector3.Distance(p, last) / Time.deltaTime);
                last = p;
                Assert.AreEqual(71f, p.z, 0.01f, "z=71 직선");
            }
            Assert.AreEqual(-5f, minX, 0.2f);
            Assert.AreEqual(5f, maxX, 0.2f);
            Assert.AreEqual(2f, maxStep, 0.15f, "순찰 속도 2m/초");
        }

        [UnityTest]
        public IEnumerator Hostile_bear_does_not_wake_ducks_or_mushrooms()
        {
            yield return Load();
            bear.AI.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Hostile, bear.AI.Stage);
            Assert.IsTrue(actor.Monsters.Where(m => m.speciesId != "bear").All(m => m.AI.Stage == AlertStage.Calm), "곰은 전파를 보내지 않는다");
            flock[0].AI.AddSuspicion(100f);
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Hostile));
            bear.AI.ResetToCalm();
            flock[0].AI.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Calm, bear.AI.Stage, "곰은 전파를 받지도 않는다");
        }

        // ---- 종료 지점 ----
        [UnityTest]
        public IEnumerator Reaching_z_91_ends_the_run_and_a_checkpoint_return_starts_a_new_one()
        {
            yield return Load();
            Assert.IsFalse(actor.Session.GoalReached);
            slime.Teleport(new Vector3(0f, 0f, 90.8f));
            yield return Wait(0.3f);
            Assert.IsFalse(actor.Session.GoalReached, "z 90.8: 아직");
            slime.Teleport(new Vector3(0f, 0f, 91.2f));
            yield return Wait(0.3f);
            Assert.IsTrue(actor.Session.GoalReached, "z 91 이상: 슬라임 상태로도 종료");
            actor.DebugReturn();
            yield return null;
            Assert.IsFalse(actor.Session.GoalReached, "복귀하면 새 판");
        }
    }
}
