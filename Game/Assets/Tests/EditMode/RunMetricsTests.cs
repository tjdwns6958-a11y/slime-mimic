using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>6단계 한 판 지표 수집기(RunMetrics, 11-6): 이벤트 구독만으로 센다 (규칙 코드는 건드리지 않는다).</summary>
    public class RunMetricsTests
    {
        DataStore store;
        GameData d;
        GameSession s;
        RunMetrics m;
        MonsterAI duck, duck2, mush;
        readonly List<MonsterAI> inRange = new List<MonsterAI>();

        [SetUp]
        public void SetUp()
        {
            store = NewStore();
            d = store.Current;
            s = new GameSession(store);
            m = new RunMetrics(s);
            duck = new MonsterAI("duck", store);
            duck2 = new MonsterAI("duck", store);
            mush = new MonsterAI("mushroom", store);
            foreach (var a in new[] { duck, duck2, mush }) { s.AddMonster(a); m.Track(a); }
            inRange.Clear();
            inRange.Add(mush);
        }

        void Run(float seconds, float dt = 0.01f)
        {
            int n = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++) { s.Tick(dt, inRange); m.Tick(dt); }
        }

        static Observation Hidden() => new Observation { PlayerForm = Forms.Slime, InSight = false, Distance = 20f };

        [Test]
        public void Counts_each_calm_to_suspicious_entry_per_individual_and_counts_re_entries()
        {
            duck.AddSuspicion(d.Thresholds.suspicious + 1f);
            Assert.AreEqual(1, m.SuspicionEntries);
            duck.AddSuspicion(d.Thresholds.alert - d.Thresholds.suspicious);   // 의심 → 경계는 새 진입이 아니다
            Assert.AreEqual(AlertStage.Alert, duck.Stage);
            Assert.AreEqual(1, m.SuspicionEntries, "의심 → 경계는 세지 않는다");
            duck.ResetToCalm();
            duck.AddSuspicion(d.Thresholds.suspicious + 1f);
            Assert.AreEqual(2, m.SuspicionEntries, "평온으로 돌아간 뒤 다시 들어가면 센다");
            duck2.AddSuspicion(d.Thresholds.suspicious + 1f);
            Assert.AreEqual(3, m.SuspicionEntries, "개체마다 센다");
        }

        [Test]
        public void Witnessed_release_counts_as_an_entry_but_propagated_hostility_does_not()
        {
            duck.OnMimicReleased(3f, true);   // 목격: 평온 → 적대 직행, 전파로 duck2도 적대
            Assert.AreEqual(AlertStage.Hostile, duck.Stage);
            Assert.AreEqual(AlertStage.Hostile, duck2.Stage);
            Assert.AreEqual(1, m.SuspicionEntries, "목격 개체만 센다, 전파로 적대가 된 개체는 세지 않는다");
        }

        [Test]
        public void The_scripted_first_mimic_question_is_not_a_suspicion_entry()
        {
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(mush, inRange));
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual("mushroom", s.Machine.Form);
            Assert.AreEqual(0, m.SuspicionEntries);
        }

        [Test]
        public void First_mimic_time_is_the_first_mimic_start_of_the_run_and_minus_one_before_that()
        {
            Assert.AreEqual(-1f, m.FirstMimicSeconds);
            Run(5f);
            s.Understanding.Add("mushroom", 10f);
            s.TryStartMimic(mush, inRange);
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            float first = m.FirstMimicSeconds;
            Assert.AreEqual(5f + d.Tuning.mimicStartSeconds, first, 0.1f);
            s.Release();
            Run(2f);
            s.TryStartMimic(mush, inRange);
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual(first, m.FirstMimicSeconds, "두 번째 모방은 덮어쓰지 않는다");
        }

        [Test]
        public void First_mimic_is_measured_again_in_a_restarted_run_even_though_the_session_event_fires_once()
        {
            s.Understanding.Add("mushroom", 10f);
            s.TryStartMimic(mush, inRange);
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            s.Release();
            m.StartRun();
            Assert.AreEqual(-1f, m.FirstMimicSeconds);
            Run(3f);
            s.TryStartMimic(mush, inRange);
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual(3f + d.Tuning.mimicStartSeconds, m.FirstMimicSeconds, 0.1f);
        }

        [Test]
        public void Loop_is_experienced_when_a_release_made_hostile_monster_reaches_searching()
        {
            duck.OnMimicReleased(3f, true);
            Assert.IsFalse(m.LoopExperienced, "적대만으로는 아직");
            var away = new Observation { PlayerForm = Forms.Slime, InSight = false, Distance = 20f, HostileReleaseMet = true };
            duck.Tick(0.1f, away);
            Assert.AreEqual(AlertStage.Searching, duck.Stage);
            Assert.IsTrue(m.LoopExperienced);
        }

        [Test]
        public void Loop_needs_the_release_hostile_individual_itself_to_search_not_a_propagated_neighbour()
        {
            duck.OnMimicReleased(3f, true);   // duck: 해제 목격 적대, duck2: 전파로 적대 (목격자가 아니다)
            Assert.AreEqual(AlertStage.Hostile, duck2.Stage);
            var away = new Observation { PlayerForm = Forms.Slime, InSight = false, Distance = 20f, HostileReleaseMet = true };
            duck2.Tick(0.1f, away);
            Assert.AreEqual(AlertStage.Searching, duck2.Stage);
            Assert.AreEqual(AlertStage.Hostile, duck.Stage, "해제 목격 개체는 아직 적대");
            Assert.IsFalse(m.LoopExperienced, "전파로 적대가 된 이웃의 수색은 루프로 세지 않는다");
            duck.Tick(0.1f, away);
            Assert.AreEqual(AlertStage.Searching, duck.Stage);
            Assert.IsTrue(m.LoopExperienced, "해제 목격으로 적대가 된 바로 그 개체가 수색까지 가면 센다");
        }

        [Test]
        public void Loop_ignores_an_individual_made_hostile_by_suspicion_while_another_one_is_release_hostile()
        {
            duck.OnMimicReleased(3f, true);
            mush.AddSuspicion(100f);   // 해제와 무관한 적대
            Assert.AreEqual(AlertStage.Hostile, mush.Stage);
            mush.Tick(0.1f, new Observation { PlayerForm = Forms.Slime, Distance = 20f, HostileReleaseMet = true });
            Assert.AreEqual(AlertStage.Searching, mush.Stage);
            Assert.IsFalse(m.LoopExperienced);
        }

        [Test]
        public void A_new_run_forgets_which_individuals_were_release_hostile()
        {
            duck.OnMimicReleased(3f, true);
            s.ReturnToCheckpoint();
            m.StartRun();
            duck.AddSuspicion(100f);   // 새 판: 해제와 무관한 적대
            duck.Tick(0.1f, new Observation { PlayerForm = Forms.Slime, Distance = 20f, HostileReleaseMet = true });
            Assert.AreEqual(AlertStage.Searching, duck.Stage);
            Assert.IsFalse(m.LoopExperienced);
        }

        [Test]
        public void Hostile_without_a_release_does_not_count_as_the_loop()
        {
            duck.AddSuspicion(100f);
            duck.Tick(0.1f, new Observation { PlayerForm = Forms.Slime, Distance = 20f, HostileReleaseMet = true });
            Assert.AreEqual(AlertStage.Searching, duck.Stage);
            Assert.IsFalse(m.LoopExperienced, "해제가 아닌 적대는 루프가 아니다");
        }

        [Test]
        public void Rediscovery_after_a_search_is_counted_when_searching_turns_back_into_hostile()
        {
            duck.OnMimicReleased(3f, true);
            duck.Tick(0.1f, new Observation { PlayerForm = Forms.Slime, Distance = 20f, HostileReleaseMet = true });
            Assert.AreEqual(0, m.RehostileAfterSearch);
            var seen = new Observation { PlayerForm = Forms.Slime, InSight = true, Distance = 4f };
            for (int i = 0; i < 200 && duck.Stage == AlertStage.Searching; i++) duck.Tick(0.01f, seen);
            Assert.AreEqual(AlertStage.Hostile, duck.Stage);
            Assert.AreEqual(1, m.RehostileAfterSearch);
            Assert.AreEqual(0, m.SearchesEndedCalm);
        }

        [Test]
        public void A_search_that_runs_out_is_counted_separately_from_rediscovery()
        {
            duck.OnMimicReleased(3f, true);
            duck.Tick(0.1f, new Observation { PlayerForm = Forms.Slime, Distance = 20f, HostileReleaseMet = true });
            for (int i = 0; i < 1500 && duck.Stage == AlertStage.Searching; i++) duck.Tick(0.01f, Hidden());
            Assert.AreEqual(AlertStage.Calm, duck.Stage);
            Assert.AreEqual(1, m.SearchesEndedCalm);
            Assert.AreEqual(0, m.RehostileAfterSearch);
        }

        [Test]
        public void Deaths_count_only_zero_health_not_checkpoint_returns()
        {
            s.ReturnToCheckpoint();
            Assert.AreEqual(0, m.Deaths, "F1 복귀는 사망이 아니다");
            s.Health.Damage(d.Tuning.maxHealth);
            Assert.AreEqual(1, m.Deaths);
            Assert.IsFalse(m.Ended, "사망으로 판이 끝나지 않는다");
        }

        [Test]
        public void Elapsed_time_runs_until_the_goal_then_stops_and_the_end_event_fires_once()
        {
            int ended = 0;
            m.RunEnded += () => ended++;
            Run(12f);
            Assert.AreEqual(12f, m.Elapsed, 0.05f);
            s.CheckGoal(WorldLayout.GoalZ + 1f, WorldLayout.GoalZ);
            Assert.IsTrue(m.Ended);
            Assert.AreEqual(1, ended);
            Run(5f);
            Assert.AreEqual(12f, m.Elapsed, 0.05f, "끝난 뒤에는 시간이 늘지 않는다");
            s.CheckGoal(WorldLayout.GoalZ + 2f, WorldLayout.GoalZ);
            Assert.AreEqual(1, ended);
        }

        [Test]
        public void Understanding_change_is_the_difference_between_run_start_and_run_end()
        {
            s.Understanding.Add("duck", 20f);
            m.StartRun();
            s.Understanding.Add("duck", 15f);
            s.Understanding.Add("bear", 10f);
            Assert.AreEqual(15f, m.UnderstandingGain("duck"), 1e-3f);
            Assert.AreEqual(10f, m.UnderstandingGain("bear"), 1e-3f);
            Assert.AreEqual(0f, m.UnderstandingGain("mushroom"), 1e-3f);
        }

        [Test]
        public void Start_run_resets_every_counter_and_keeps_tracking_monsters()
        {
            duck.AddSuspicion(100f);
            s.Health.Damage(d.Tuning.maxHealth);
            Run(3f);
            s.CheckGoal(WorldLayout.GoalZ + 1f, WorldLayout.GoalZ);
            s.ReturnToCheckpoint();
            m.StartRun();
            Assert.AreEqual(0, m.SuspicionEntries);
            Assert.AreEqual(0, m.Deaths);
            Assert.AreEqual(0f, m.Elapsed);
            Assert.IsFalse(m.Ended);
            Assert.IsFalse(m.LoopExperienced);
            duck.AddSuspicion(d.Thresholds.suspicious + 1f);
            Assert.AreEqual(1, m.SuspicionEntries, "새 판에서도 개체를 계속 센다");
        }

        [Test]
        public void Csv_line_has_one_value_per_header_column()
        {
            Run(1f);
            var header = RunMetrics.CsvHeader.Split(',');
            var line = m.CsvLine("seed7").Split(',');
            Assert.AreEqual(header.Length, line.Length);
            Assert.AreEqual("seed7", line[0]);
        }
    }
}
