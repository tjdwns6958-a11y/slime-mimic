using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>4단계 오리: S2 시나리오(무리 안 vs 단독), 울음 신호, 대화창 읽기, 접촉 공격, 리더 잇기, 종별 전파 (순수 C# 규칙).</summary>
    public class DuckTests
    {
        DataStore store;
        GameData d;
        GameSession s;
        MonsterAI duck;
        readonly List<MonsterAI> inRange = new List<MonsterAI>();

        [SetUp]
        public void SetUp()
        {
            store = NewStore();
            d = store.Current;
            s = new GameSession(store);
            duck = new MonsterAI("duck", store);
            s.AddMonster(duck);
            inRange.Clear();
            inRange.Add(duck);
        }

        void Run(float seconds, float dt = 0.01f)
        {
            int n = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++) s.Tick(dt, inRange);
        }

        void BecomeDuck(float understanding = 10f)
        {
            s.Understanding.Add("duck", understanding);
            Assert.IsTrue(s.TryStartMimic(duck, inRange));
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual("duck", s.Machine.Form);
        }

        /// <summary>S2 시나리오 한 줄 로그: 시간, 개체, 의심도, 단계.</summary>
        static string Line(string name, float t, MonsterAI m) => $"S2 t={t:0.0}s {name} suspicion={m.Suspicion:0.0} stage={m.Stage}";

        // ---- S2: 무리 안 vs 단독 ----
        [Test]
        public void S2_in_flock_duck_form_stays_calm_but_alone_becomes_suspicious()
        {
            var inFlock = new MonsterAI("duck", store);
            var alone = new MonsterAI("duck", store);
            var log = new StringBuilder();
            const float dt = 0.05f;
            var obsFlock = Near("duck", otherSameSpeciesInSight: true, distance: 3f);
            var obsAlone = Near("duck", otherSameSpeciesInSight: false, distance: 3f);
            float suspiciousAt = -1f;
            for (float t = 0f; t < 20f; t += dt)
            {
                inFlock.Tick(dt, obsFlock);
                alone.Tick(dt, obsAlone);
                if (suspiciousAt < 0f && alone.Stage != AlertStage.Calm) suspiciousAt = t;
                if (Mathf.Abs(t - Mathf.Round(t)) < dt / 2f) { log.AppendLine(Line("flock", t, inFlock)); log.AppendLine(Line("alone", t, alone)); }
            }
            Debug.Log(log.ToString());
            Assert.AreEqual(AlertStage.Calm, inFlock.Stage, "무리 안: 평온");
            Assert.AreEqual(0f, inFlock.Suspicion, 1e-4f);
            Assert.GreaterOrEqual((int)alone.Stage, (int)AlertStage.Suspicious, "단독: 의심 이상");
            Assert.Greater(suspiciousAt, 0f);
        }

        [Test]
        public void Call_signal_halves_suspicion_gain_and_delays_suspicion()
        {
            float TimeToSuspicious(bool signal)
            {
                var m = new MonsterAI("duck", store);
                var obs = Near("duck", false, 3f);
                float t = 0f;
                const float dt = 0.01f;
                while (m.Stage == AlertStage.Calm && t < 60f)
                {
                    obs.GainDampened = signal && t < d.Tuning.callSignalSeconds;
                    if (signal) obs.Noise = obs.GainDampened ? NoiseLevel.Small : NoiseLevel.None;
                    m.Tick(dt, obs);
                    t += dt;
                }
                return t;
            }
            float without = TimeToSuspicious(false);
            float with = TimeToSuspicious(true);
            Debug.Log($"S2 단독 의심까지 신호 없음 {without:0.0}s, 울음 신호 {with:0.0}s");
            Assert.Less(without, 8f);
            Assert.Greater(with, without + 2.5f, "울음 신호가 의심에 닿는 시간을 늘린다");
        }

        [Test]
        public void Dampened_gain_is_scaled_but_natural_decay_is_not()
        {
            var obs = Near("duck", false, 3f);
            obs.GainDampened = true;
            var m = new MonsterAI("duck", store);
            float gain = ExpectedRate(d, "duck", "duck", 3f, false, true) + d.Thresholds.naturalDecay;   // 증가분 (감소 더하기 전)
            float expected = gain * d.Tuning.callSignalGainScale - d.Thresholds.naturalDecay;
            TestData.Run(m, obs, 2f);
            Assert.AreEqual(expected * 2f, m.Suspicion, 0.1f);
            // 의심도가 있을 때 신호 중 무리 안이면 자연 감소는 그대로
            var inFlock = new MonsterAI("duck", store);
            inFlock.AddSuspicion(20f);
            var o2 = Near("duck", true, 3f); o2.GainDampened = true;
            float sightGain = ExpectedRate(d, "duck", "duck", 3f, false, false) + d.Thresholds.naturalDecay;
            TestData.Run(inFlock, o2, 1f);
            Assert.AreEqual(20f + sightGain * d.Tuning.callSignalGainScale - d.Thresholds.naturalDecay, inFlock.Suspicion, 0.1f);
        }

        // ---- 울음 신호 스킬 ----
        [Test]
        public void Call_signal_is_denied_below_60_percent_and_works_at_60_percent_boundary()
        {
            BecomeDuck(10f);
            Assert.AreEqual(SkillResult.Locked, s.UseSkill());
            s.Understanding.Add("duck", 49.9f);   // 59.9
            Assert.AreEqual(SkillResult.Locked, s.UseSkill(), "59.9% 는 사용 불가");
            s.Understanding.Add("duck", 0.1f);    // 60
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.IsTrue(s.CallSignal.Active);
        }

        [Test]
        public void Call_signal_lasts_5_seconds_makes_small_noise_then_cools_down_8_seconds_from_use()
        {
            BecomeDuck(60f);
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.AreEqual(NoiseLevel.Small, s.CurrentNoise, "사용 중 소음 작음");
            Assert.AreEqual(SkillResult.Active, s.UseSkill(), "사용 중에는 다시 못 쓴다");
            Run(4.9f);
            Assert.IsTrue(s.CallSignal.Active);
            Run(0.2f);
            Assert.IsFalse(s.CallSignal.Active, "5초 뒤 끝");
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise);
            Assert.AreEqual(SkillResult.Cooldown, s.UseSkill(), "재사용 대기 중");
            Run(2.8f);   // 사용 후 7.9초
            Assert.AreEqual(SkillResult.Cooldown, s.UseSkill());
            Run(0.3f);   // 8.2초
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
        }

        [Test]
        public void Call_signal_needs_duck_form_and_release_cancels_it_and_return_resets_cooldown()
        {
            s.Understanding.Add("duck", 60f);
            Assert.AreEqual(SkillResult.NotMimicking, s.UseSkill(), "슬라임 상태");
            BecomeDuck(0f);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            s.Release();
            Assert.IsFalse(s.CallSignal.Active, "해제하면 효과 취소");
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise);
            s.ReturnToCheckpoint();
            Assert.AreEqual(0f, s.CallSignal.CooldownRemaining, "복귀하면 대기 초기화");
        }

        [Test]
        public void Call_signal_used_with_no_ducks_in_range_still_works_with_no_effect()
        {
            inRange.Clear();
            BecomeDuckWithoutTargets();
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.IsTrue(s.CallSignal.Active);
            Run(1f);   // 오리가 없어도 오류 없이 진행
            Assert.AreEqual(AlertStage.Calm, duck.Stage);
        }

        void BecomeDuckWithoutTargets()
        {
            s.Understanding.Add("duck", 60f);
            Assert.IsTrue(s.TryStartMimic(duck, new List<MonsterAI>()));
            Run(d.Tuning.mimicStartSeconds + 0.05f, 0.01f);
            Assert.AreEqual("duck", s.Machine.Form);
        }

        [Test]
        public void Spore_skill_path_is_unchanged_when_mushroom_form()
        {
            var mush = new MonsterAI("mushroom", store);
            s.AddMonster(mush);
            var r = new List<MonsterAI> { mush };
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(mush, r));
            for (int i = 0; i < 110; i++) s.Tick(0.01f, r);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.IsTrue(s.Spore.Active);
            Assert.IsFalse(s.CallSignal.Active);
        }

        // ---- 접촉 공격 ----
        [Test]
        public void Contact_attack_hits_within_0_8m_every_second_and_never_out_of_range()
        {
            Assert.AreEqual(0.8f, d.Tuning.duckContactRange, 1e-4f);
            Assert.AreEqual(5f, d.Tuning.duckDamage);
            var a = new ContactAttack();
            float total = 0f;
            for (int i = 0; i < 205; i++) total += a.Tick(0.01f, 0.8f, d.Tuning.duckContactRange, d.Tuning.duckAttackInterval, d.Tuning.duckDamage);
            Assert.AreEqual(15f, total, 1e-3f, "접촉 직후, 1초, 2초에 한 번씩 3번");
            var b = new ContactAttack();
            float none = 0f;
            for (int i = 0; i < 500; i++) none += b.Tick(0.01f, 0.81f, d.Tuning.duckContactRange, d.Tuning.duckAttackInterval, d.Tuning.duckDamage);
            Assert.AreEqual(0f, none, "0.8m 밖에서는 공격하지 않는다");
        }

        [Test]
        public void Contact_attack_cooldown_keeps_running_when_target_steps_away()
        {
            var a = new ContactAttack();
            Assert.AreEqual(5f, a.Tick(0.01f, 0.5f, 0.8f, 1f, 5f));
            for (int i = 0; i < 50; i++) a.Tick(0.01f, 3f, 0.8f, 1f, 5f);   // 0.5초 떨어져 있음
            Assert.AreEqual(0f, a.Tick(0.01f, 0.5f, 0.8f, 1f, 5f), "대기가 남아 있어 바로 때리지 못한다");
            for (int i = 0; i < 48; i++) a.Tick(0.01f, 3f, 0.8f, 1f, 5f);
            Assert.AreEqual(5f, a.Tick(0.01f, 0.5f, 0.8f, 1f, 5f), "1초 지나면 다시 맞는다");
        }

        [Test]
        public void Duck_damage_hits_player_health_and_below_30_percent_forces_release_of_duck_form()
        {
            BecomeDuck(10f);
            for (int i = 0; i < 15; i++) s.Health.Damage(d.Tuning.duckDamage);   // 100 - 75 = 25 (25%)
            Run(0.05f);
            Assert.AreEqual(SlimeState.Slime, s.Machine.State);
        }

        // ---- 리더 ----
        [Test]
        public void Leader_stays_while_not_hostile_or_searching()
        {
            var pos = new[] { Vector3.zero, new Vector3(2, 0, 0), new Vector3(4, 0, 0) };
            var st = new[] { AlertStage.Calm, AlertStage.Calm, AlertStage.Calm };
            Assert.AreEqual(0, FlockLeader.Succeed(0, pos, st));
            st[0] = AlertStage.Alert;
            Assert.AreEqual(0, FlockLeader.Succeed(0, pos, st), "경계까지는 리더 유지");
        }

        [TestCase(AlertStage.Hostile)]
        [TestCase(AlertStage.Searching)]
        public void Leader_hands_over_to_the_nearest_calm_duck(AlertStage leaderStage)
        {
            var pos = new[] { Vector3.zero, new Vector3(5, 0, 0), new Vector3(2, 0, 0), new Vector3(1, 0, 0) };
            var st = new[] { leaderStage, AlertStage.Calm, AlertStage.Calm, AlertStage.Suspicious };
            Assert.AreEqual(2, FlockLeader.Succeed(0, pos, st), "가장 가까운 평온 오리(의심 오리는 제외)");
        }

        [Test]
        public void Leader_stays_when_no_calm_duck_exists()
        {
            var pos = new[] { Vector3.zero, new Vector3(2, 0, 0) };
            var st = new[] { AlertStage.Hostile, AlertStage.Hostile };
            Assert.AreEqual(0, FlockLeader.Succeed(0, pos, st));
        }

        // ---- 대화창 읽기 ----
        [Test]
        public void Dialogue_is_visible_only_for_duck_form_with_30_percent_or_more_within_10m_in_clear_view()
        {
            var u = new UnderstandingStore(store);
            Assert.IsFalse(DuckDialogue.CanRead("duck", u, d.Tuning, 5f, true), "이해도 0%");
            u.Add("duck", 29f);
            Assert.IsFalse(DuckDialogue.CanRead("duck", u, d.Tuning, 5f, true), "29%");
            u.Add("duck", 1f);
            Assert.IsTrue(DuckDialogue.CanRead("duck", u, d.Tuning, 5f, true), "30%");
            Assert.IsFalse(DuckDialogue.CanRead(Forms.Slime, u, d.Tuning, 5f, true), "슬라임 상태");
            Assert.IsFalse(DuckDialogue.CanRead("mushroom", u, d.Tuning, 5f, true), "다른 형태");
            Assert.IsTrue(DuckDialogue.CanRead("duck", u, d.Tuning, 10f, true), "10m 경계");
            Assert.IsFalse(DuckDialogue.CanRead("duck", u, d.Tuning, 10.01f, true), "10m 밖");
            Assert.IsFalse(DuckDialogue.CanRead("duck", u, d.Tuning, 5f, false), "시야가 막힘");
        }

        [Test]
        public void Dialogue_has_a_korean_line_for_every_stage_and_distinct_text()
        {
            var seen = new HashSet<string>();
            foreach (AlertStage st in System.Enum.GetValues(typeof(AlertStage)))
            {
                string line = DuckDialogue.Line(st);
                Assert.IsFalse(string.IsNullOrEmpty(line), st.ToString());
                Assert.IsTrue(seen.Add(line), "단계마다 다른 문구: " + st);
            }
            Assert.AreEqual("꽥꽥", DuckDialogue.Line(AlertStage.Calm));
            Assert.AreEqual("다들 모여! 침입자다", DuckDialogue.Line(AlertStage.Hostile));
        }

        // ---- 전파 ----
        [Test]
        public void Propagation_stays_within_the_same_species()
        {
            var duck2 = new MonsterAI("duck", store);
            var mush = new MonsterAI("mushroom", store);
            s.AddMonster(duck2);
            s.AddMonster(mush);
            duck.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, duck2.Stage, "오리끼리 전파");
            Assert.AreEqual(AlertStage.Calm, mush.Stage, "다른 종에게는 가지 않는다");
            var m2 = new MonsterAI("mushroom", store);
            s.AddMonster(m2);
            mush.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, m2.Stage);
            Assert.AreEqual(AlertStage.Calm, new MonsterAI("duck", store).Stage);
        }

        [Test]
        public void Duck_tuning_values_come_from_data()
        {
            var t = d.Tuning;
            Assert.AreEqual(5f, t.callSignalSeconds);
            Assert.AreEqual(0.5f, t.callSignalGainScale);
            Assert.AreEqual(6f, t.callSignalRadius);
            Assert.AreEqual(8f, t.callSignalCooldown);
            Assert.AreEqual(10f, t.dialogueReadDistance);
            Assert.AreEqual(4f, t.flockLeaderRadius);
            Assert.AreEqual(2f, t.flockFollowMin);
            Assert.AreEqual(3f, t.flockFollowMax);
            Assert.AreEqual(NoiseLevel.Small, d.GetSpecies("duck").SkillNoise("call_signal"));
            Assert.AreEqual(NoiseLevel.None, d.GetSpecies("mushroom").SkillNoise("spore_heal"));
        }
    }
}
