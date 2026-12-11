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
    /// 4단계 오리 (구역 3): S2 시나리오(11절), 울음 신호, 대화창 읽기, 접촉 공격, 리더 따라가기를 실제 씬에서 시험한다.
    /// 시나리오 시험은 오리의 배회를 끄고 자세를 고정해 결과를 결정적으로 만든다 (행동 모듈은 별도 시험).
    /// 시간 배속(timeScale)을 써 시험 시간을 줄이고, 판정 시간은 Time.deltaTime 누적(시뮬레이션 시간)으로 잰다.
    /// </summary>
    public class DuckScenarioTests
    {
        const float Scale = 3f;
        PlayerActor actor;
        SlimeController slime;
        MonsterBrain[] flock;
        MonsterBrain patrol;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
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
            var ducks = actor.Monsters.Where(m => m.speciesId == "duck").ToList();
            flock = ducks.Where(m => m.GetComponent<DuckBehavior>().flockId == 0).OrderBy(m => m.GetComponent<DuckBehavior>().order).ToArray();
            patrol = ducks.Single(m => m.GetComponent<DuckBehavior>().patrol);
            if (freeze) foreach (var d in ducks) d.GetComponent<DuckBehavior>().enabled = false;
        }

        static void Place(MonsterBrain b, Vector3 pos, float yaw) => b.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

        /// <summary>무리가 구석에 모여 서로를 보는 자세 (S2 B 구간 시험용: 플레이어를 보는 오리는 반드시 다른 오리도 본다).</summary>
        void PoseFlockHuddle()
        {
            Place(flock[0], WorldLayout.DuckFlockSpawns[0], 90f);    // 뒤쪽 오리: 동쪽(플레이어)을 본다. 앞의 두 마리가 시야 안
            Place(flock[1], WorldLayout.DuckFlockSpawns[1], 40f);    // 남쪽 앞 오리: 북동쪽을 본다 (플레이어와 북쪽 오리가 시야 안)
            Place(flock[2], WorldLayout.DuckFlockSpawns[2], 140f);   // 북쪽 앞 오리: 남동쪽을 본다
        }

        /// <summary>모든 오리가 플레이어 쪽을 본다 (A 구간 시험용: 수풀이 없다면 서로 보일 자세).</summary>
        void PoseAllFacing(Vector3 target)
        {
            foreach (var b in flock.Append(patrol))
            {
                Vector3 d = target - b.transform.position; d.y = 0f;
                b.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        /// <summary>플레이어를 오리 형태로 만든다 (이해도 understanding, 오리 뒤쪽에서 모방). 끝나면 모든 오리를 평온으로 되돌린다.</summary>
        IEnumerator BecomeDuck(float understanding)
        {
            actor.Session.Understanding.Add("duck", understanding);
            Place(flock[0], WorldLayout.DuckFlockSpawns[0], 90f);
            slime.Teleport(flock[0].transform.position + new Vector3(-2f, 0f, 0f));   // 서쪽 2m (오리 시야 뒤)
            yield return null;
            Assert.IsTrue(actor.TryMimic(), "오리 모방 시작");
            float t = 0f;
            while (actor.Session.Machine.Form != "duck" && t < 3f) { yield return null; t += Time.deltaTime; }
            Assert.AreEqual("duck", actor.Session.Machine.Form);
            foreach (var b in actor.Monsters) b.AI.ResetToCalm();
        }

        /// <summary>시뮬레이션 시간으로 seconds 동안 돌며 1초마다 한 줄씩 로그를 남긴다. stop이 참이 되면 일찍 끝내고 걸린 시간을 돌려준다.</summary>
        IEnumerator RunLogged(string tag, float seconds, System.Func<bool> stop, System.Action<float> result, StringBuilder log)
        {
            float t = 0f, next = 0f;
            while (t < seconds)
            {
                if (t >= next)
                {
                    foreach (var b in flock.Append(patrol))
                        log.AppendLine($"{tag} t={t:0.0}s {b.Id} suspicion={b.AI.Suspicion:0.0} stage={b.AI.Stage} sight={b.Observed.InSight} other={b.Observed.OtherSameSpeciesInSight} dampened={b.Observed.GainDampened}");
                    next += 1f;
                }
                if (stop != null && stop()) break;
                yield return null;
                t += Time.deltaTime;
            }
            result(t);
        }

        // ---- 배치 ----
        [UnityTest]
        public IEnumerator Zone3_has_flock_of_three_within_6m_and_a_separate_patrol_duck_and_a_blocking_bush()
        {
            yield return Load();
            Assert.AreEqual(3, flock.Length, "호수 앞 무리 3마리");
            for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                    Assert.LessOrEqual(Vector3.Distance(WorldLayout.DuckFlockSpawns[i], WorldLayout.DuckFlockSpawns[j]), 6f, "서로 6m 안");
            foreach (var f in flock) Assert.AreEqual(3f, f.AI.Species.moveSpeed, "이동 속도 3m/초");
            Assert.AreEqual(6f, flock[0].AI.Species.vigilanceRadius, "감시 반경 6m");
            foreach (var f in flock) Assert.Greater(Vector3.Distance(f.transform.position, patrol.transform.position), 8f, "순찰 오리는 무리에서 떨어져 있다");
            foreach (var p in flock) Assert.Less(p.transform.position.x, -4f, "구역 3 서쪽(호수 앞)");
            Assert.GreaterOrEqual(WorldLayout.DuckPatrolA.z, 52f, "순찰 오리는 구역 3 끝 쪽");
            var bush = GameObject.Find("Bush");
            Assert.IsNotNull(bush);
            Assert.IsNotNull(bush.GetComponent<Collider>(), "수풀은 시야 레이캐스트를 막는다");
            Assert.LessOrEqual(bush.GetComponent<Collider>().bounds.size.y, 1.5f, "낮은 장애물");
            Assert.IsNotNull(GameObject.Find("Lake"));
        }

        // ---- S2 ①: B 구간 (무리 안) ----
        [UnityTest]
        public IEnumerator S2_B_section_in_flock_as_duck_stays_calm()
        {
            yield return Load();
            yield return BecomeDuck(10f);
            Time.timeScale = Scale;
            PoseFlockHuddle();
            slime.Teleport(WorldLayout.PathSectionB);
            var log = new StringBuilder();
            float elapsed = 0f;
            yield return RunLogged("S2-B", 20f, null, t => elapsed = t, log);
            Debug.Log(log.ToString());
            foreach (var b in flock) Assert.AreEqual(AlertStage.Calm, b.AI.Stage, b.Id + " 최종 단계 평온");
            Assert.AreEqual(AlertStage.Calm, patrol.AI.Stage);
            int seers = flock.Count(b => b.Observed.InSight && b.Observed.OtherSameSpeciesInSight);
            Assert.GreaterOrEqual(seers, 2, "B 구간: 무리 오리 2마리 이상이 플레이어와 서로를 본다");
        }

        // ---- S2 ②: A 구간 (단독 가중) ----
        [UnityTest]
        public IEnumerator S2_A_section_alone_as_duck_becomes_suspicious_while_the_flock_is_blocked_by_the_bush()
        {
            yield return Load();
            yield return BecomeDuck(10f);
            Time.timeScale = Scale;
            PoseAllFacing(WorldLayout.PathSectionA);
            Place(patrol, new Vector3(0.5f, 0f, 60f), 0f);
            PoseAllFacing(WorldLayout.PathSectionA);
            slime.Teleport(WorldLayout.PathSectionA);
            var log = new StringBuilder();
            float t1 = 0f;
            yield return RunLogged("S2-A", 30f, () => patrol.AI.Stage != AlertStage.Calm, t => t1 = t, log);
            Debug.Log(log.ToString() + $"S2-A 의심까지 {t1:0.0}s");
            Assert.GreaterOrEqual((int)patrol.AI.Stage, (int)AlertStage.Suspicious, "A 구간: 의심 이상");
            Assert.IsTrue(patrol.Observed.InSight, "순찰 오리는 플레이어를 본다");
            Assert.IsFalse(patrol.Observed.OtherSameSpeciesInSight, "순찰 오리의 시야에는 다른 오리가 없다");
            foreach (var b in flock)
            {
                Assert.IsFalse(b.Observed.InSight, b.Id + ": 수풀에 가려 플레이어를 보지 못한다");
                Assert.AreEqual(AlertStage.Calm, b.AI.Stage, b.Id + " 평온");
            }
        }

        [UnityTest]
        public IEnumerator Bush_is_what_hides_the_player_from_the_flock_in_section_A()
        {
            yield return Load();
            yield return BecomeDuck(10f);
            PoseAllFacing(WorldLayout.PathSectionA);
            slime.Teleport(WorldLayout.PathSectionA);
            yield return null; yield return null;
            Assert.IsTrue(flock.All(b => !b.Observed.InSight), "수풀이 있을 때는 무리가 못 본다");
            GameObject.Find("Bush").GetComponent<Collider>().enabled = false;
            yield return null; yield return null;
            Assert.IsTrue(flock.Any(b => b.Observed.InSight), "수풀을 치우면 무리 오리가 플레이어를 본다 (수풀이 가린 것이다)");
        }

        // ---- S2 ③: 울음 신호 ----
        [UnityTest]
        public IEnumerator S2_call_signal_in_section_A_delays_reaching_suspicion()
        {
            yield return Load();
            yield return BecomeDuck(60f);
            Time.timeScale = Scale;
            Place(patrol, new Vector3(0.5f, 0f, 60f), 0f);
            PoseAllFacing(WorldLayout.PathSectionA);
            slime.Teleport(WorldLayout.PathSectionA);
            var log = new StringBuilder();
            float without = 0f;
            yield return RunLogged("S2-A-nosignal", 30f, () => patrol.AI.Stage != AlertStage.Calm, t => without = t, log);
            Assert.GreaterOrEqual((int)patrol.AI.Stage, (int)AlertStage.Suspicious, "신호 없이는 의심에 닿는다");

            foreach (var b in actor.Monsters) b.AI.ResetToCalm();
            slime.Teleport(WorldLayout.PathSectionA);
            PoseAllFacing(WorldLayout.PathSectionA);
            Assert.IsTrue(actor.UseSkill(), "F: 울음 신호 사용");
            Assert.AreEqual(SkillResult.Used, actor.LastSkillResult);
            float with = 0f;
            yield return RunLogged("S2-A-signal", 40f, () => patrol.AI.Stage != AlertStage.Calm, t => with = t, log);
            Debug.Log(log.ToString() + $"S2-A 의심까지: 신호 없음 {without:0.0}s, 울음 신호 {with:0.0}s");
            Assert.Greater(with, without + 2.5f, "울음 신호를 쓰면 의심에 닿는 시간이 늘어난다");
        }

        [UnityTest]
        public IEnumerator Call_signal_marks_only_ducks_within_6m_of_the_player_as_dampened_and_makes_small_noise()
        {
            yield return Load();
            yield return BecomeDuck(60f);
            Place(patrol, new Vector3(0.5f, 0f, 60f), 0f);
            PoseAllFacing(WorldLayout.PathSectionA);
            slime.Teleport(WorldLayout.PathSectionA);   // 순찰 오리 3.5m, 무리는 6m 밖
            Assert.IsTrue(actor.UseSkill());
            yield return null; yield return null;
            Assert.IsTrue(patrol.Observed.GainDampened, "6m 안 오리");
            Assert.AreEqual(NoiseLevel.Small, patrol.Observed.Noise, "소음 작음");
            foreach (var b in flock)
                Assert.AreEqual(Vector3.Distance(b.transform.position, slime.transform.position) <= DataHotReload.Store.Current.Tuning.callSignalRadius, b.Observed.GainDampened, b.Id + ": 반경 6m 안인 오리만 대상 (시야와 무관)");
            Assert.IsFalse(flock[0].Observed.GainDampened, "7.9m 떨어진 오리는 대상이 아니다");
        }

        [UnityTest]
        public IEnumerator Call_signal_is_denied_below_60_percent_with_a_message_and_f4_debug_unlocks_it()
        {
            yield return Load();
            yield return BecomeDuck(10f);
            Assert.IsFalse(actor.UseSkill());
            Assert.AreEqual(SkillResult.Locked, actor.LastSkillResult);
            Assert.Greater(actor.SkillMessageUntil, Time.time, "안내 문구를 보인다");
            actor.DebugDuckUnderstanding();
            Assert.AreEqual(60f, actor.Session.Understanding.Get("duck"), 1e-3f, "F4: 오리 이해도 60%");
            actor.DebugDuckUnderstanding();
            Assert.AreEqual(60f, actor.Session.Understanding.Get("duck"), 1e-3f, "이미 60%면 그대로");
            Assert.IsTrue(actor.UseSkill());
        }

        // ---- 대화창 ----
        [UnityTest]
        public IEnumerator Dialogue_shows_only_for_duck_form_at_30_percent_and_says_the_current_stage()
        {
            yield return Load();
            yield return BecomeDuck(29f);
            slime.Teleport(WorldLayout.PathSectionB);
            foreach (var b in flock) Place(b, b.transform.position, 90f);
            yield return null; yield return null;
            var views = flock.Select(b => b.GetComponent<DuckDialogueView>()).ToArray();
            Assert.IsTrue(views.All(v => !v.Visible), "오리 형태 29%: 보이지 않는다");
            actor.Session.Understanding.Add("duck", 1f);
            yield return null; yield return null;
            Assert.IsTrue(views.All(v => v.Visible), "오리 형태 30%: 보인다");
            Assert.AreEqual("꽥꽥", views[0].CurrentText);
            flock[0].AI.AddSuspicion(35f);
            yield return null; yield return null;
            Assert.AreEqual(DuckDialogue.Line(AlertStage.Suspicious), views[0].CurrentText, "단계가 바뀌면 문구도 바뀐다");
            // 10m 밖
            Place(flock[1], new Vector3(9.5f, 0f, 52f), 90f);
            yield return null; yield return null;
            Assert.IsFalse(views[1].Visible, "10m 밖은 보이지 않는다");
            // 해제하면(슬라임) 사라진다
            actor.ReleaseMimic();
            yield return null; yield return null;
            Assert.IsTrue(views.All(v => !v.Visible), "슬라임 상태: 보이지 않는다");
        }

        [UnityTest]
        public IEnumerator Dialogue_is_hidden_when_the_bush_blocks_the_view()
        {
            yield return Load();
            yield return BecomeDuck(30f);
            Place(patrol, new Vector3(0.5f, 0f, 60f), 0f);
            slime.Teleport(WorldLayout.PathSectionA);
            yield return null; yield return null;
            Assert.IsTrue(patrol.GetComponent<DuckDialogueView>().Visible, "순찰 오리는 시야 안");
            Assert.IsTrue(flock.All(b => !b.GetComponent<DuckDialogueView>().Visible), "수풀 너머 무리는 가려진다 (시야가 막힘)");
        }

        // ---- 접촉 공격, 리더 ----
        [UnityTest]
        public IEnumerator Hostile_duck_in_contact_damages_the_player_every_second()
        {
            yield return Load(freeze: false);
            slime.Teleport(new Vector3(0f, 0f, 58f));
            Place(patrol, new Vector3(0.4f, 0f, 58f), 270f);
            patrol.AI.AddSuspicion(100f);
            float hp0 = actor.Session.Health.Current;
            float t = 0f;
            while (t < 1.5f) { yield return null; t += Time.deltaTime; }
            float lost = hp0 - actor.Session.Health.Current;
            Assert.AreEqual(10f, lost, 0.01f, "접촉 직후 5 + 1초 뒤 5 (0.8m 안, 1초 간격)");
        }

        [UnityTest]
        public IEnumerator Followers_keep_2_to_3m_from_the_leader_and_the_nearest_calm_duck_takes_over_a_hostile_leader()
        {
            yield return Load(freeze: false);
            Assert.AreSame(flock[0].GetComponent<DuckBehavior>(), DuckBehavior.ResolveLeader(0), "첫 마리가 리더");
            Place(flock[1], flock[0].transform.position + new Vector3(5f, 0f, 0f), 0f);
            Place(flock[2], flock[0].transform.position + new Vector3(-0.5f, 0f, 5f), 0f);
            float t = 0f;
            while (t < 6f) { yield return null; t += Time.deltaTime; }
            var lp = flock[0].transform.position;
            foreach (var f in new[] { flock[1], flock[2] })
            {
                float d = Vector3.Distance(f.transform.position, lp);
                Assert.LessOrEqual(d, 3.6f, f.Id + " 리더를 따라와 3m 안팎에 선다");
            }
            // 리더만 적대로 (전파가 안 가게 무리에서 뺀 뒤): 가장 가까운 평온 오리가 리더를 잇는다
            actor.Session.Monsters.Remove(flock[0].AI);
            flock[0].AI.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Hostile, flock[0].AI.Stage);
            Assert.AreEqual(AlertStage.Calm, flock[1].AI.Stage);
            var next = DuckBehavior.ResolveLeader(0);
            var nearest = new[] { flock[1], flock[2] }.OrderBy(b => Vector3.Distance(b.transform.position, flock[0].transform.position)).First();
            Assert.AreSame(nearest.GetComponent<DuckBehavior>(), next, "가장 가까운 평온 오리가 새 리더");
        }

        [UnityTest]
        public IEnumerator Hostile_duck_propagates_to_the_other_ducks_but_not_to_mushrooms()
        {
            yield return Load();
            flock[0].AI.AddSuspicion(100f);
            Assert.IsTrue(flock.All(b => b.AI.Stage == AlertStage.Hostile), "무리 전체");
            Assert.AreEqual(AlertStage.Hostile, patrol.AI.Stage, "순찰 오리도 같은 종이라 받는다");
            Assert.IsTrue(actor.Monsters.Where(m => m.speciesId == "mushroom").All(m => m.AI.Stage == AlertStage.Calm), "버섯에는 가지 않는다");
        }
    }
}
