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
    /// 6단계 통합: 11절 S4(해제 위치), S5(수색 중 숨기), S6(오리 적대 뒤 곰 영역, 곰은 전파를 보내지 않음), 판 흐름(종료 요약, F1 새 판).
    /// 시나리오 시험은 몬스터 행동 모듈을 끄고 자세를 고정해 결과를 결정적으로 만든다 (행동은 4·5단계 시험이 따로 본다).
    /// 프레임 길이를 고정(captureFramerate)해 시간 흔들림을 없앤다. 시간·개체·의심도·단계를 한 줄씩 로그로 남긴다.
    /// </summary>
    public class IntegrationScenarioTests
    {
        PlayerActor actor;
        SlimeController slime;
        MonsterBrain[] flock;
        MonsterBrain patrol, bear;
        MonsterBrain[] mushrooms;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        IEnumerator Load()
        {
            Time.captureFramerate = 60;
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            actor = Object.FindFirstObjectByType<PlayerActor>();
            slime = actor.GetComponent<SlimeController>();
            actor.GetComponent<SlimeInput>().enabled = false;
            slime.ReturnToCheckpoint();
            var ducks = actor.Monsters.Where(m => m.speciesId == "duck").ToList();
            flock = ducks.Where(m => m.GetComponent<DuckBehavior>().flockId == 0).OrderBy(m => m.GetComponent<DuckBehavior>().order).ToArray();
            patrol = ducks.Single(m => m.GetComponent<DuckBehavior>().patrol);
            bear = actor.Monsters.Single(m => m.speciesId == "bear");
            mushrooms = actor.Monsters.Where(m => m.speciesId == "mushroom").ToArray();
            foreach (var d in ducks) d.GetComponent<DuckBehavior>().enabled = false;
            bear.GetComponent<BearBehavior>().enabled = false;
            foreach (var m in mushrooms) m.GetComponent<MushroomBehavior>().enabled = false;
        }

        static void Place(MonsterBrain b, Vector3 pos, float yaw) => b.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

        void CalmAll() { foreach (var b in actor.Monsters) b.AI.ResetToCalm(); }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.deltaTime; }
        }

        /// <summary>순찰 오리는 길에서 멀리 치워 두고 등 돌린 자세로 둔다 (시나리오에 끼어들지 않게).</summary>
        void ParkPatrol() => Place(patrol, new Vector3(8f, 0f, 61f), 0f);

        void PoseFlockFacing(float yaw)
        {
            for (int i = 0; i < 3; i++) Place(flock[i], WorldLayout.DuckFlockSpawns[i], yaw);
        }

        /// <summary>오리 뒤쪽(서쪽 2m, 시야 밖)에서 모방해 오리 형태가 된다. 끝나면 모두 평온으로 되돌린다.</summary>
        IEnumerator BecomeDuck(float understanding)
        {
            actor.Session.Understanding.Add("duck", understanding);
            CalmAll();
            PoseFlockFacing(90f);   // 모두 동쪽을 본다: 서쪽 뒤에서 다가가면 시야 밖
            slime.Teleport(flock[0].transform.position + new Vector3(-2f, 0f, 0f));
            yield return null;
            Assert.IsTrue(actor.TryMimic(), "오리 모방 시작");
            float t = 0f;
            while (actor.Session.Machine.Form != "duck" && t < 3f) { yield return null; t += Time.deltaTime; }
            Assert.AreEqual("duck", actor.Session.Machine.Form);
            CalmAll();
        }

        string Stages(params MonsterBrain[] ms) => string.Join(" ", ms.Select(b => $"{b.Id}:{b.AI.Stage}/{b.AI.Suspicion:0}"));

        IEnumerator LogFor(string tag, float seconds, StringBuilder log, params MonsterBrain[] ms)
        {
            float t = 0f, next = 0f;
            while (t < seconds)
            {
                if (t >= next) { log.AppendLine($"{tag} t={t:0.0}s {Stages(ms)}"); next += 1f; }
                yield return null; t += Time.deltaTime;
            }
            log.AppendLine($"{tag} t={t:0.0}s {Stages(ms)}");
        }

        // =============== S4: 해제 위치 ===============
        [UnityTest]
        public IEnumerator S4_release_in_sight_makes_the_witnesses_hostile_while_a_bush_or_distance_keeps_the_outcome_different()
        {
            yield return Load();
            var log = new StringBuilder();
            var all = flock.Append(patrol).ToArray();
            var d = DataHotReload.Store.Current;

            // 1) 시야 안 (B 구간): 목격 → 무리 전체 적대
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            slime.Teleport(WorldLayout.PathSectionB);
            yield return null; yield return null;
            Assert.IsTrue(flock.Count(b => b.CanSee(actor.Eye, slime.transform)) >= 2, "B 구간: 무리 오리 2마리 이상이 시야에 본다");
            Assert.IsTrue(actor.ReleaseMimic());
            yield return LogFor("S4-1 시야 안", 1f, log, all);
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Hostile), "시야 안 해제: 목격한 무리가 적대");
            Assert.IsTrue(flock.Any(b => b.AI.WitnessedRelease), "목격 표시");

            // 2) 수풀에 가려진 8m 안 (A 구간): 시야가 막혀 의심도 가산만
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            foreach (var b in flock) { Vector3 to = WorldLayout.PathSectionA - b.transform.position; to.y = 0f; b.transform.rotation = Quaternion.LookRotation(to.normalized); }
            slime.Teleport(WorldLayout.PathSectionA);
            yield return null; yield return null;
            Assert.IsTrue(flock.All(b => !b.CanSee(actor.Eye, slime.transform)), "A 구간: 수풀 때문에 무리 오리가 못 본다");
            Assert.IsTrue(flock.All(b => Vector3.Distance(b.transform.position, slime.transform.position) <= d.Tuning.releaseRadius), "해제 반경 8m 안");
            Assert.IsTrue(actor.ReleaseMimic());
            yield return LogFor("S4-2 수풀 뒤 8m 안", 1f, log, all);
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Suspicious), "수풀 뒤 해제: 시야가 막혀 의심 가산(+" + d.Thresholds.releaseBlockedSightBonus + ")만, 적대는 아니다");
            Assert.IsFalse(flock.Any(b => b.AI.WitnessedRelease), "목격자가 아니다");

            // 3) 해제 반경 밖 (수풀 뒤, 8m 넘게): 아무 일 없음
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            var far = new Vector3(3f, 0f, 57f);
            foreach (var b in flock) { Vector3 to = far - b.transform.position; to.y = 0f; b.transform.rotation = Quaternion.LookRotation(to.normalized); }
            slime.Teleport(far);
            yield return null; yield return null;
            Assert.IsTrue(flock.All(b => Vector3.Distance(b.transform.position, slime.transform.position) > d.Tuning.releaseRadius), "해제 반경 8m 밖");
            Assert.IsTrue(actor.ReleaseMimic());
            yield return LogFor("S4-3 8m 밖", 1f, log, all);
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Calm && b.AI.Suspicion < 1f), "반경 밖 해제: 평온 유지");

            // 4) 대조군: 수풀 뒤였던 2)에서 수풀을 치우면 시야가 닿아 적대 (갈림은 수풀이 만든다)
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            foreach (var b in flock) { Vector3 to = WorldLayout.PathSectionA - b.transform.position; to.y = 0f; b.transform.rotation = Quaternion.LookRotation(to.normalized); }
            slime.Teleport(WorldLayout.PathSectionA);
            GameObject.Find("Bush").GetComponent<Collider>().enabled = false;
            yield return null; yield return null;
            Assert.IsTrue(actor.ReleaseMimic());
            yield return LogFor("S4-4 수풀 치움", 1f, log, all);
            Assert.IsTrue(flock.Any(b => b.AI.Stage == AlertStage.Hostile), "수풀을 치우면 같은 자리에서 해제해도 적대 (대조군)");
            Debug.Log(log.ToString());
        }

        // =============== S5: 수색 중 숨기 ===============
        /// <summary>오리 형태로 B 구간에서 해제해 무리를 적대로 만들고, 8m 밖 시야 밖에서 3초 기다려 모두 수색 단계로 만든다.</summary>
        IEnumerator MakeFlockSearching()
        {
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            slime.Teleport(WorldLayout.PathSectionB);
            yield return null; yield return null;
            Assert.IsTrue(actor.ReleaseMimic());
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Hostile));
            slime.Teleport(new Vector3(6f, 0f, 43f));
            float t = 0f;
            while (t < 3.6f && !(flock.Append(patrol).All(b => b.AI.Stage == AlertStage.Searching))) { yield return null; t += Time.deltaTime; }
            Assert.IsTrue(flock.Append(patrol).All(b => b.AI.Stage == AlertStage.Searching), "해제 반경 밖 시야 밖 3초: 수색 단계. " + Stages(flock));
        }

        [UnityTest]
        public IEnumerator S5_hiding_before_the_rediscover_time_ends_the_search_calm_but_staying_exposed_makes_the_flock_hostile_again()
        {
            yield return Load();
            var d = DataHotReload.Store.Current;
            int level = d.Reactions.GetLevel("duck", Forms.Slime) + d.Thresholds.witnessLevelBonus;
            float need = d.Thresholds.rediscoverBaseSeconds / d.Multipliers.Get(level);   // 슬라임 칸 4 + 목격자 1 = 5 (x2.5): 0.4초
            Assert.AreEqual(0.4f, need, 0.01f, "재발견에 필요한 연속 노출 시간 (현재 데이터)");
            var log = new StringBuilder();
            var start = WorldLayout.PathSectionB;    // 오리 시야 안 4~5m (무리 세 마리가 모두 본다)
            var all = flock.Append(patrol).ToArray();

            // 숨기: need의 절반만 노출되고 시야 밖(수풀 뒤)으로
            yield return MakeFlockSearching();
            Assert.GreaterOrEqual(flock.Count(b => b.AI.WitnessedRelease), 2, "목격자 표시가 남아 있다 (재발견 배율 +1단계)");
            foreach (var b in flock) { Vector3 to = start - b.transform.position; to.y = 0f; b.transform.rotation = Quaternion.LookRotation(to.normalized); }
            slime.Teleport(start);
            yield return LogFor("S5-숨기 노출", need * 0.5f, log, all);
            Assert.IsTrue(flock.All(b => b.Observed.InSight), "시작 위치는 오리 시야 안");
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Searching), "need의 절반 동안은 아직 수색");
            slime.Teleport(WorldLayout.PathSectionA);   // 수풀 뒤
            float t = 0f;
            while (t < 14f && flock.Any(b => b.AI.Stage == AlertStage.Searching)) { yield return null; t += Time.deltaTime; }
            log.AppendLine($"S5-숨기 결과 t={t:0.0}s {Stages(all)}");
            Assert.IsTrue(flock.All(b => !b.Observed.InSight), "숨은 뒤에는 무리가 못 본다");
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Calm), "숨기에 성공: 수색이 시간 끝으로 평온이 된다");

            // 노출 유지: need의 2.5배 동안 시야 안에 서 있다
            CalmAll();
            yield return MakeFlockSearching();
            foreach (var b in flock) { Vector3 to = start - b.transform.position; to.y = 0f; b.transform.rotation = Quaternion.LookRotation(to.normalized); }
            slime.Teleport(start);
            yield return LogFor("S5-노출 유지", need * 2.5f, log, all);
            Debug.Log(log.ToString());
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Hostile), "노출 유지: 재발견되어 적대. " + Stages(flock));
        }

        [UnityTest]
        public IEnumerator S5_mimic_cannot_start_while_a_duck_in_range_is_searching()
        {
            yield return Load();
            yield return MakeFlockSearching();
            slime.Teleport(new Vector3(-2f, 0f, 49f));   // 4m 안이지만 flock[1](-5,50.3)은 3.3m, 시야 밖 방향으로 둔다
            foreach (var b in flock) Place(b, b.transform.position, 270f);   // 서쪽을 본다 (플레이어는 동쪽 = 시야 밖)
            yield return null;
            Assert.AreEqual(AlertStage.Searching, flock[1].AI.Stage);
            Assert.IsTrue(actor.Session.Understanding.CanMimic("duck"), "이해도는 충분하다");
            Assert.IsNotNull(actor.NearestInMimicRange, "모방 범위 4m 안에 오리");
            Assert.IsFalse(actor.TryMimic(), "수색 중에는 모방을 시작할 수 없다 (평온만)");
            Assert.AreEqual(Forms.Slime, actor.Session.Machine.Form);
            // 수색이 끝나 평온이 되면 시작할 수 있다
            float t = 0f;
            while (t < 14f && flock.Any(b => b.AI.Stage != AlertStage.Calm)) { yield return null; t += Time.deltaTime; }
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Calm));
            yield return null;
            Assert.IsTrue(actor.TryMimic(), "평온이 되면 모방을 시작할 수 있다");
        }

        // =============== S6: 오리와 곰은 따로 연결된다 ===============
        /// <summary>곰을 자세 고정으로 두고 (x, z, yaw).</summary>
        void PoseBear(Vector3 pos, float yaw) => Place(bear, pos, yaw);

        [UnityTest]
        public IEnumerator S6_ducks_follow_each_other_but_a_hostile_bear_does_not_wake_the_ducks_and_a_hostile_duck_does_not_wake_the_bear()
        {
            yield return Load();
            var log = new StringBuilder();
            var ducks = flock.Append(patrol).ToArray();
            var all = ducks.Append(bear).ToArray();

            // (a) 오리가 적대: 무리 전체가 따라 적대, 곰 영역으로 도주하면 오리는 수색, 곰은 평온
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            PoseBear(new Vector3(5f, 0f, 71f), 90f);   // 곰은 동쪽을 보고 서 있다 (플레이어는 시야 밖)
            slime.Teleport(WorldLayout.PathSectionB);
            yield return null; yield return null;
            Assert.IsTrue(actor.ReleaseMimic());
            yield return LogFor("S6a 해제 직후", 0.2f, log, all);
            Assert.IsTrue(ducks.All(b => b.AI.Stage == AlertStage.Hostile), "오리 한 마리가 적대가 되면 무리 전체(순찰 오리 포함)가 적대 (전파)");
            Assert.AreEqual(AlertStage.Calm, bear.AI.Stage, "곰은 오리의 전파를 받지 않는다");
            slime.Teleport(new Vector3(0f, 0f, 64.5f));
            float t = 0f;
            while (t < 3.6f && !ducks.All(b => b.AI.Stage == AlertStage.Searching)) { yield return null; t += Time.deltaTime; }
            yield return LogFor("S6a 곰 영역으로 도주", 1f, log, all);
            Assert.IsTrue(ducks.All(b => b.AI.Stage == AlertStage.Searching), "곰 영역으로 도주해 시야 밖 8m 밖 3초: 오리는 수색");
            Assert.AreEqual(AlertStage.Calm, bear.AI.Stage, "곰은 조용하다");
            var finalA = (Duck: ducks[0].AI.Stage, Bear: bear.AI.Stage);

            // (b) 곰에게 먼저 들킴: 곰만 적대, 오리는 평온
            CalmAll();
            slime.ReturnToCheckpoint();
            PoseFlockFacing(90f); ParkPatrol();
            PoseBear(new Vector3(0f, 0f, 71f), 180f);   // 남쪽(플레이어 쪽)을 본다
            slime.Teleport(new Vector3(0f, 0f, 67.5f));
            t = 0f;
            while (t < 14f && bear.AI.Stage != AlertStage.Hostile) { yield return null; t += Time.deltaTime; }
            yield return LogFor("S6b 곰에게 들킴", 0.5f, log, all);
            Assert.AreEqual(AlertStage.Hostile, bear.AI.Stage, "곰은 슬라임을 봐서 적대");
            Assert.IsTrue(ducks.All(b => b.AI.Stage == AlertStage.Calm), "곰은 전파를 보내지 않는다: 오리는 평온");
            var finalB = (Duck: ducks[0].AI.Stage, Bear: bear.AI.Stage);

            // (c) 오리를 피해 수색 중인데 곰에게 들킴: 곰만 쫓고 오리는 수색 그대로
            CalmAll();
            slime.ReturnToCheckpoint();
            yield return BecomeDuck(10f);
            PoseFlockFacing(90f); ParkPatrol();
            PoseBear(new Vector3(5f, 0f, 71f), 90f);
            slime.Teleport(WorldLayout.PathSectionB);
            yield return null; yield return null;
            Assert.IsTrue(actor.ReleaseMimic());
            slime.Teleport(new Vector3(0f, 0f, 67.5f));
            t = 0f;
            while (t < 3.6f && !ducks.All(b => b.AI.Stage == AlertStage.Searching)) { yield return null; t += Time.deltaTime; }
            Assert.IsTrue(ducks.All(b => b.AI.Stage == AlertStage.Searching), "오리는 수색 단계. " + Stages(ducks));
            PoseBear(new Vector3(0f, 0f, 71f), 180f);   // 곰이 플레이어 쪽을 본다
            t = 0f;
            while (t < 8f && bear.AI.Stage != AlertStage.Hostile) { yield return null; t += Time.deltaTime; }
            yield return LogFor("S6c 오리 수색 중 곰에게 들킴", 1f, log, all);
            Assert.AreEqual(AlertStage.Hostile, bear.AI.Stage, "곰이 적대");
            Assert.IsTrue(ducks.All(b => b.AI.Stage == AlertStage.Searching), "오리 쪽 단계는 곰의 적대와 무관하다 (수색 그대로). " + Stages(ducks));
            var finalC = (Duck: ducks[0].AI.Stage, Bear: bear.AI.Stage);

            Debug.Log(log.ToString() + $"S6 최종 (오리, 곰): a={finalA} b={finalB} c={finalC}");
            Assert.AreNotEqual(finalA, finalB);
            Assert.AreNotEqual(finalB, finalC);
            Assert.AreNotEqual(finalA, finalC, "세 시나리오의 최종 단계가 서로 다르다");
        }

        // =============== 판 흐름 ===============
        [UnityTest]
        public IEnumerator Run_ends_at_the_goal_shows_the_summary_and_f1_starts_a_new_run_with_revived_obstacle_and_kept_understanding()
        {
            yield return Load();
            var obstacle = Object.FindFirstObjectByType<BreakableObstacle>();
            actor.Session.Understanding.Add("duck", 30f);
            obstacle.Hit(3f);
            Assert.IsTrue(obstacle.IsBroken);
            yield return Wait(2f);
            actor.Session.Health.Damage(100f);   // 사망 1회 (판은 끝나지 않는다)
            Assert.AreEqual(1, actor.Metrics.Deaths);
            Assert.IsFalse(actor.Metrics.Ended, "사망으로는 판이 끝나지 않는다");
            Assert.IsTrue(obstacle.IsBroken, "사망 복귀에서는 깬 길 유지");
            slime.Teleport(new Vector3(0f, 0f, WorldLayout.GoalZ + 0.5f));
            yield return Wait(0.3f);
            Assert.IsTrue(actor.Metrics.Ended);
            Assert.IsTrue(actor.Session.GoalReached);
            float elapsed = actor.Metrics.Elapsed;
            yield return Wait(1f);
            Assert.AreEqual(elapsed, actor.Metrics.Elapsed, 1e-4f, "종료 뒤 시간이 늘지 않는다");
            var lines = GameHud.SummaryLines(actor.Metrics);
            Assert.AreEqual(7, lines.Length);
            StringAssert.Contains("소요 시간", lines[1]);
            StringAssert.Contains("사망   1회", lines[4]);
            StringAssert.Contains("F1", lines[6]);
            // 판 중이 아닌 종료 뒤의 F1 = 새 판
            actor.DebugReturn();
            yield return null;
            Assert.IsFalse(actor.Metrics.Ended);
            Assert.IsFalse(actor.Session.GoalReached);
            Assert.AreEqual(0, actor.Metrics.Deaths);
            Assert.Less(actor.Metrics.Elapsed, 0.2f);
            Assert.IsFalse(obstacle.IsBroken, "새 판: 깬 장애물이 되살아난다");
            Assert.IsTrue(obstacle.GetComponent<Collider>().enabled);
            Assert.IsTrue(obstacle.visual.gameObject.activeSelf);
            Assert.AreEqual(3f, obstacle.Rules.Current);
            Assert.AreEqual(30f, actor.Session.Understanding.Get("duck"), 1e-3f, "이해도는 유지");
            Assert.IsTrue(actor.Monsters.All(b => b.AI.Stage == AlertStage.Calm), "몬스터 초기화");
            Assert.AreEqual(WorldLayout.Checkpoint.z, slime.transform.position.z, 0.1f, "시작은 동굴(체크포인트)");
            // 되살아난 장애물은 다시 앞발로 부술 수 있고, 판이 끝나기 전의 F1은 깬 길을 유지한다
            obstacle.Hit(3f);
            Assert.IsTrue(obstacle.IsBroken);
            actor.DebugReturn();
            yield return null;
            Assert.IsTrue(obstacle.IsBroken, "판 중 F1: 깬 길 유지");
        }

        [UnityTest]
        public IEnumerator Dying_on_the_summary_screen_starts_a_new_run_instead_of_leaving_the_summary_over_the_cave()
        {
            yield return Load();
            var obstacle = Object.FindFirstObjectByType<BreakableObstacle>();
            actor.Session.Understanding.Add("duck", 30f);
            obstacle.Hit(3f);
            slime.Teleport(new Vector3(0f, 0f, WorldLayout.GoalZ + 0.5f));
            yield return Wait(0.3f);
            Assert.IsTrue(actor.Metrics.Ended, "판이 끝나 요약 화면");
            actor.Session.Health.Damage(100f);   // 요약 중 사망 (몬스터 접촉 등)
            yield return null;
            Assert.IsFalse(actor.Metrics.Ended, "요약 중 사망 = 새 판 (요약 화면이 동굴 위에 남지 않는다)");
            Assert.AreEqual(0, actor.Metrics.Deaths, "새 판의 사망 수는 0 (요약 중 사망이 새 판에 세지 않는다)");
            Assert.IsFalse(actor.Session.GoalReached);
            Assert.IsFalse(obstacle.IsBroken, "새 판: 깬 장애물이 되살아난다");
            Assert.AreEqual(30f, actor.Session.Understanding.Get("duck"), 1e-3f, "이해도는 유지");
            Assert.AreEqual(WorldLayout.Checkpoint.z, slime.transform.position.z, 0.1f, "시작은 동굴(체크포인트)");
            yield return Wait(0.5f);
            Assert.IsFalse(actor.Metrics.Ended, "동굴에서 다시 끝나지 않는다");
            Assert.Greater(actor.Metrics.Elapsed, 0.3f, "새 판의 시간이 흐른다");
        }
    }
}
