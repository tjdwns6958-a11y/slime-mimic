using System.Collections.Generic;
using NUnit.Framework;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>docs/기획/02-핵심규칙.md 2-4a 수락 조건 AC-1~13, 15~17 (AC-14는 DataTests). 기대값은 데이터 파일로 계산한다.</summary>
    public class AlertAcceptanceTests
    {
        const float Dt = 0.01f;
        const float Tol = 0.05f;   // 시간 비교 허용 오차(초)

        DataStore store;
        GameData d;

        [SetUp]
        public void SetUp() { store = NewStore(); d = store.Current; }

        MonsterAI Make(string species) => new MonsterAI(species, store);

        /// <summary>실제 흐름으로 개체를 수색 상태로 만든다 (적대 → 해제 조건). witness면 해제를 직접 목격시킨다.</summary>
        MonsterAI MakeSearching(string species, bool witness)
        {
            var m = Make(species);
            if (witness) m.OnMimicReleased(1f, true);
            else m.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
            var obs = Near(Forms.Slime, true); obs.HostileReleaseMet = true; obs.InSight = false;
            m.Tick(Dt, obs);
            Assert.AreEqual(AlertStage.Searching, m.Stage);
            return m;
        }

        // ---- AC-1 ~ 4: 의심도 계산 ----
        [Test]
        public void AC1_duck_vs_duck_form_in_flock_stays_at_zero()
        {
            var m = Make("duck");
            float rate = ExpectedRate(d, "duck", "duck", 2f, vigilance: false, lone: false);   // 같은 종 형태(값 0)는 감시 반경 가산 면제
            Assert.Less(rate, 0f);
            Run(m, Near("duck", otherSameSpeciesInSight: true), 1f);
            Assert.AreEqual(0f, m.Suspicion, 1e-4f, "0 아래로 내려가지 않고 0에 머문다");
            Assert.AreEqual(AlertStage.Calm, m.Stage);
        }

        [Test]
        public void AC1_net_rate_matches_formula_when_suspicion_is_above_zero()
        {
            var m = Make("duck");
            m.AddSuspicion(10f);
            float rate = ExpectedRate(d, "duck", "duck", 2f, false, false);
            Run(m, Near("duck", true), 1f);
            Assert.AreEqual(10f + rate, m.Suspicion, 0.05f);
        }

        [Test]
        public void AC2_lone_duck_form_becomes_suspicious_at_computed_time()
        {
            var m = Make("duck");
            float rate = ExpectedRate(d, "duck", "duck", 2f, vigilance: false, lone: true);
            Assert.Greater(rate, 0f);
            float t = RunUntil(m, Near("duck", otherSameSpeciesInSight: false), () => m.Stage == AlertStage.Suspicious, 30f);
            Assert.Greater(t, 0f, "의심 단계에 이르지 못함");
            Assert.AreEqual(d.Thresholds.suspicious / rate, t, Tol);
        }

        [Test]
        public void AC3_slime_near_duck_becomes_suspicious_then_hostile()
        {
            var m = Make("duck");
            float rate = ExpectedRate(d, "duck", Forms.Slime, 2f, vigilance: true, lone: false);
            var obs = Near(Forms.Slime, otherSameSpeciesInSight: true);
            float tSus = RunUntil(m, obs, () => m.Stage == AlertStage.Suspicious, 30f);
            Assert.AreEqual(d.Thresholds.suspicious / rate, tSus, Tol);
            float tAlert = RunUntil(m, obs, () => m.Stage == AlertStage.Alert, 30f);
            Assert.Greater(tAlert, 0f);
            float tHostile = RunUntil(m, obs, () => m.Stage == AlertStage.Hostile, 30f);
            Assert.Greater(tHostile, 0f);
            Assert.AreEqual(d.Thresholds.hostile / rate, tSus + tAlert + tHostile, Tol);
        }

        [Test]
        public void AC4_suspicion_is_capped_at_hundred()
        {
            var m = Make("duck");
            var obs = Near(Forms.Slime, true);
            Run(m, obs, 10f);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
            Run(m, obs, 1f);
            Assert.AreEqual(d.Thresholds.hostile, m.Suspicion, 1e-4f);
            m.AddSuspicion(50f);
            Assert.AreEqual(d.Thresholds.hostile, m.Suspicion, 1e-4f);
        }

        // ---- AC-5 ~ 10: 수색 ----
        [Test]
        public void AC5_search_starts_at_55_and_decays_3_per_second()
        {
            var m = MakeSearching("duck", witness: false);
            // 전환 순간 시작값
            Assert.AreEqual(d.Thresholds.searchStartSuspicion, m.Suspicion, 1e-3f);
            Run(m, Hide(Near(Forms.Slime, true)), 1f);
            Assert.AreEqual(d.Thresholds.searchStartSuspicion - d.Thresholds.naturalDecay, m.Suspicion, 0.05f);
        }

        static Observation Hide(Observation o) { o.InSight = false; return o; }

        [Test]
        public void AC6_witness_duck_rediscovers_slime_after_exposure_scaled_by_level_plus_one()
        {
            var m = MakeSearching("duck", witness: true);
            Assert.IsTrue(m.WitnessedRelease);
            int level = d.Reactions.GetLevel("duck", Forms.Slime) + d.Thresholds.witnessLevelBonus;
            float need = d.Thresholds.rediscoverBaseSeconds / d.Multipliers.Get(level);
            var obs = Near(Forms.Slime, true);
            Run(m, obs, need - 0.05f);
            Assert.AreEqual(AlertStage.Searching, m.Stage, "필요 시간 직전에는 전환하지 않는다");
            Run(m, obs, 0.06f);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC7_non_witness_duck_rediscovers_slime_without_level_bonus()
        {
            var m = MakeSearching("duck", witness: false);
            Assert.IsFalse(m.WitnessedRelease);
            float need = d.Thresholds.rediscoverBaseSeconds / d.Multipliers.Get(d.Reactions.GetLevel("duck", Forms.Slime));
            var obs = Near(Forms.Slime, true);
            Run(m, obs, need - 0.05f);
            Assert.AreEqual(AlertStage.Searching, m.Stage, "미만이면 전환하지 않는다");
            Run(m, obs, 0.06f);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC8_mushroom_form_seen_by_non_witness_mushroom_takes_longest()
        {
            var m = MakeSearching("mushroom", witness: false);
            float need = d.Thresholds.rediscoverBaseSeconds / d.Multipliers.Get(d.Reactions.GetLevel("mushroom", "mushroom"));
            var obs = Near("mushroom", true);
            Run(m, obs, need - 0.05f);
            Assert.AreEqual(AlertStage.Searching, m.Stage);
            Run(m, obs, 0.06f);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC9_exposure_resets_to_zero_when_sight_breaks()
        {
            var m = MakeSearching("duck", witness: false);
            var obs = Near(Forms.Slime, true);
            float need = d.Thresholds.rediscoverBaseSeconds / d.Multipliers.Get(d.Reactions.GetLevel("duck", Forms.Slime));
            Run(m, obs, need * 0.6f);
            Assert.Greater(m.RediscoverExposure, 0f);
            Run(m, Hide(obs), Dt);
            Assert.AreEqual(0f, m.RediscoverExposure);
            // 끊긴 뒤 다시 보여도 처음부터 센다
            Run(m, obs, need * 0.6f);
            Assert.AreEqual(AlertStage.Searching, m.Stage);
        }

        [Test]
        public void AC10_searching_has_no_transition_when_suspicion_falls_below_30()
        {
            var m = MakeSearching("duck", witness: false);
            var hidden = Hide(Near(Forms.Slime, true));
            float toBelow = (d.Thresholds.searchStartSuspicion - d.Thresholds.suspicious) / d.Thresholds.naturalDecay + 0.5f;
            Assert.Less(toBelow, d.Thresholds.searchSeconds, "전제: 30 아래로 내려간 뒤에도 탐색 시간이 남아 있다");
            Run(m, hidden, toBelow);
            Assert.Less(m.Suspicion, d.Thresholds.suspicious);
            Assert.AreEqual(AlertStage.Searching, m.Stage);
        }

        [Test]
        public void Search_time_expires_into_calm_and_clears_witness_flag()
        {
            var m = MakeSearching("duck", witness: true);
            var hidden = Hide(Near(Forms.Slime, true));
            Run(m, hidden, d.Thresholds.searchSeconds - 0.2f);
            Assert.AreEqual(AlertStage.Searching, m.Stage);
            Run(m, hidden, 0.3f);
            Assert.AreEqual(AlertStage.Calm, m.Stage);
            Assert.IsFalse(m.WitnessedRelease, "표시는 평온으로 돌아올 때까지 유지");
        }

        // ---- 상태 전이표 나머지 ----
        [Test]
        public void Suspicious_returns_to_calm_after_hold_time_below_threshold()
        {
            var m = Make("duck");
            m.AddSuspicion(d.Thresholds.suspicious + 1f);
            Assert.AreEqual(AlertStage.Suspicious, m.Stage);
            var quiet = Hide(Near("duck", true)); quiet.Distance = 100f;   // 요인 없음, 자연 감소만
            Run(m, quiet, 1f / d.Thresholds.naturalDecay + 0.05f);          // 30 미만으로 내려감
            Assert.Less(m.Suspicion, d.Thresholds.suspicious);
            Assert.AreEqual(AlertStage.Suspicious, m.Stage, "유지 시간이 지나기 전에는 의심 유지");
            Run(m, quiet, d.Thresholds.calmHoldSeconds - 0.2f);
            Assert.AreEqual(AlertStage.Suspicious, m.Stage);
            Run(m, quiet, 0.3f);
            Assert.AreEqual(AlertStage.Calm, m.Stage);
        }

        [Test]
        public void Suspicious_to_alert_at_60_and_alert_back_to_suspicious_when_nothing_wrong()
        {
            var m = Make("bear");
            m.AddSuspicion(d.Thresholds.suspicious + 1f);
            m.AddSuspicion(d.Thresholds.alert - d.Thresholds.suspicious);   // 60 이상
            Assert.AreEqual(AlertStage.Alert, m.Stage);
            var quiet = Hide(Near("bear", true)); quiet.Distance = 100f;
            // 의심도가 오르지 않는 채 확인 시간이 지나고 60 미만이면 의심으로
            Run(m, quiet, d.Thresholds.alertConfirmSeconds + 0.1f);
            Assert.AreEqual(AlertStage.Suspicious, m.Stage);
        }

        [Test]
        public void Alert_stays_while_suspicion_keeps_rising()
        {
            var m = Make("bear");
            m.AddSuspicion(d.Thresholds.alert + 1f);
            Assert.AreEqual(AlertStage.Alert, m.Stage);
            Run(m, Near(Forms.Slime, true), d.Thresholds.alertConfirmSeconds + 0.5f);
            Assert.AreNotEqual(AlertStage.Suspicious, m.Stage, "의심도가 계속 오르면 경계에서 내려오지 않는다");
        }

        // ---- AC-11 ~ 12: 전파 ----
        [TestCase(0f)]
        [TestCase(31f)]
        [TestCase(61f)]
        public void AC11_duck_receives_propagation_from_hostile_duck_in_any_of_calm_suspicious_alert(float startSuspicion)
        {
            var a = Make("duck"); var b = Make("duck");
            var g = new MonsterGroup(); g.Add(a); g.Add(b);
            if (startSuspicion > 0) b.AddSuspicion(startSuspicion);
            a.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, a.Stage);
            Assert.AreEqual(AlertStage.Hostile, b.Stage);
        }

        [Test]
        public void AC11_propagation_chains_to_all_group_members()
        {
            var ms = new[] { Make("duck"), Make("duck"), Make("duck") };
            var g = new MonsterGroup(); foreach (var m in ms) g.Add(m);
            ms[0].AddSuspicion(100f);
            foreach (var m in ms) Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        // 02-핵심규칙 2-4: 수색 중인 몬스터도 동료의 적대 전파를 받으면 적대가 된다 (수색은 전파를 막지 않는다)
        [Test]
        public void Propagation_reaches_a_searching_member_and_turns_it_hostile()
        {
            var a = Make("duck"); var b = MakeSearching("duck", witness: false);
            var g = new MonsterGroup(); g.Add(a); g.Add(b);
            a.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, a.Stage);
            Assert.AreEqual(AlertStage.Hostile, b.Stage, "수색 중이던 동료가 전파로 적대가 된다");
        }

        [Test]
        public void A_searching_member_that_became_hostile_by_propagation_can_search_again_but_does_not_inherit_the_witness_mark()
        {
            var a = Make("duck"); var b = MakeSearching("duck", witness: false);
            var g = new MonsterGroup(); g.Add(a); g.Add(b);
            a.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, b.Stage, "수색 중이던 개체가 전파로 다시 적대 (이 줄이 없으면 처음부터 수색이라 시험이 아무것도 못 잡는다)");
            Assert.IsFalse(b.WitnessedRelease, "전파는 목격 표시를 만들지 않는다");
            var away = Near(Forms.Slime, true); away.HostileReleaseMet = true; away.InSight = false;
            b.Tick(Dt, away);
            Assert.AreEqual(AlertStage.Searching, b.Stage, "전파로 다시 적대가 된 개체도 해제 조건이 차면 다시 수색으로 간다");
        }

        [Test]
        public void AC12_bear_does_not_send_propagation()
        {
            var bear = Make("bear"); var duck = Make("duck");
            var g = new MonsterGroup(); g.Add(bear); g.Add(duck);
            bear.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Hostile, bear.Stage);
            Assert.AreEqual(AlertStage.Calm, duck.Stage);
            Assert.AreEqual(0f, duck.Suspicion);
        }

        [Test]
        public void Bear_does_not_receive_propagation_either()
        {
            var bear = Make("bear"); var duck = Make("duck");
            var g = new MonsterGroup(); g.Add(bear); g.Add(duck);
            duck.AddSuspicion(100f);
            Assert.AreEqual(AlertStage.Hostile, duck.Stage);
            Assert.AreEqual(AlertStage.Calm, bear.Stage, "전파 플래그 없는 종은 받지도 않는다 (05절 결정)");
        }

        [Test]
        public void Propagation_follows_species_flags_in_data_not_species_names()
        {
            // 데이터의 플래그를 바꾸면 동작이 바뀐다 (곰에게 플래그를 주면 받는다)
            var bear = new MonsterAI("bear", store);
            var bearData = store.Current.GetSpecies("bear");
            bearData.sendsPropagation = true; bearData.receivesPropagation = true;
            try
            {
                var duck = Make("duck");
                var g = new MonsterGroup(); g.Add(bear); g.Add(duck);
                duck.AddSuspicion(100f);
                Assert.AreEqual(AlertStage.Hostile, bear.Stage);
            }
            finally { bearData.sendsPropagation = false; bearData.receivesPropagation = false; }
        }

        // ---- AC-13, 15 ~ 17: 해제 ----
        [Test]
        public void AC13_alert_monster_that_witnesses_release_becomes_hostile_regardless_of_suspicion()
        {
            var m = Make("bear");
            m.AddSuspicion(d.Thresholds.alert);
            Assert.AreEqual(AlertStage.Alert, m.Stage);
            Assert.Less(m.Suspicion, d.Thresholds.hostile);
            m.OnMimicReleased(1f, true);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
            Assert.IsTrue(m.WitnessedRelease);
        }

        [TestCase(0f)]
        [TestCase(31f)]
        public void AC15_calm_or_suspicious_in_radius_with_sight_becomes_hostile(float startSuspicion)
        {
            var m = Make("duck");
            if (startSuspicion > 0) m.AddSuspicion(startSuspicion);
            m.OnMimicReleased(d.Tuning.releaseRadius - 0.1f, true);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC15_release_radius_boundary_is_inclusive()
        {
            var m = Make("duck");
            m.OnMimicReleased(d.Tuning.releaseRadius, true);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC15_bear_witness_is_hostile_even_without_propagation_flag()
        {
            var m = Make("bear");
            m.OnMimicReleased(d.Tuning.releaseRadius - 1f, true);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
        }

        [Test]
        public void AC16_in_radius_but_blocked_sight_adds_forty_suspicion_not_hostile()
        {
            var m = Make("duck");
            m.OnMimicReleased(d.Tuning.releaseRadius - 1f, false);
            Assert.AreEqual(d.Thresholds.releaseBlockedSightBonus, m.Suspicion, 1e-4f);
            Assert.AreNotEqual(AlertStage.Hostile, m.Stage);
            Assert.GreaterOrEqual(m.Suspicion, d.Thresholds.suspicious);
            Assert.AreEqual(AlertStage.Suspicious, m.Stage, "곧바로 의심 이상");
            Assert.IsFalse(m.WitnessedRelease, "시야가 막혔으니 목격자가 아니다");
        }

        [Test]
        public void AC17_outside_radius_changes_nothing()
        {
            var m = Make("duck");
            m.AddSuspicion(10f);
            m.OnMimicReleased(d.Tuning.releaseRadius + 0.1f, true);
            Assert.AreEqual(10f, m.Suspicion, 1e-4f);
            Assert.AreEqual(AlertStage.Calm, m.Stage);
            Assert.IsFalse(m.WitnessedRelease);
        }

        // ---- 감지 요인 ----
        [Test]
        public void Noise_applies_inside_noise_radius_even_without_sight()
        {
            var m = Make("bear");
            var obs = new Observation { PlayerForm = "bear", InSight = false, Distance = d.Noise.radius - 1f, Noise = NoiseLevel.Medium, OtherSameSpeciesInSight = true };
            // 시야 밖이라 시야·거리 요인 0, 소음 + 배율 + 감시 반경 가산 (곰 감시 반경 안)
            float expected = d.Noise.medium * d.Multipliers.Get(d.Reactions.GetLevel("bear", "bear")) + d.Thresholds.vigilanceBonus - d.Thresholds.naturalDecay;
            m.AddSuspicion(10f);
            Run(m, obs, 1f);
            Assert.AreEqual(10f + expected, m.Suspicion, 0.05f);
        }

        [Test]
        public void Noise_outside_noise_radius_is_ignored()
        {
            var m = Make("bear");
            m.AddSuspicion(10f);
            var obs = new Observation { PlayerForm = "bear", InSight = false, Distance = d.Noise.radius + 5f, Noise = NoiseLevel.Large };
            Run(m, obs, 1f);
            Assert.AreEqual(10f - d.Thresholds.naturalDecay, m.Suspicion, 0.05f);
        }

        [Test]
        public void Sight_factor_falls_linearly_between_near_and_far_distance()
        {
            var m = Make("mushroom");   // 감시 반경 0이라 가산이 없다
            m.AddSuspicion(10f);
            float dist = 6.5f;
            float expected = ExpectedRate(d, "mushroom", Forms.Slime, dist, vigilance: false, lone: false);
            Run(m, Near(Forms.Slime, true, dist), 1f);
            Assert.AreEqual(10f + expected, m.Suspicion, 0.05f);
        }

        [Test]
        public void Vigilance_bonus_applies_without_sight_inside_radius()
        {
            var m = Make("bear");
            m.AddSuspicion(10f);
            var obs = new Observation { PlayerForm = "mushroom", InSight = false, Distance = 5f, Noise = NoiseLevel.None };
            Run(m, obs, 1f);
            Assert.AreEqual(10f + d.Thresholds.vigilanceBonus - d.Thresholds.naturalDecay, m.Suspicion, 0.05f);
        }

        [Test]
        public void Suspicion_never_builds_while_hostile_or_searching()
        {
            var m = MakeSearching("duck", witness: false);
            float s = m.Suspicion;
            var obs = Hide(Near(Forms.Slime, true));
            Run(m, obs, 0.5f);
            Assert.Less(m.Suspicion, s, "수색 중에는 증가 요인이 쌓이지 않고 감소만 한다");
        }

        [Test]
        public void Species_override_of_search_and_calm_hold_times_comes_from_data()
        {
            var sp = store.Current.GetSpecies("duck");
            float old = sp.searchOverride;
            sp.searchOverride = d.Thresholds.searchSeconds - 0.5f;   // 기본보다 짧게 (끝날 때 의심도가 30 아래가 되도록)
            try
            {
                var m = MakeSearching("duck", witness: false);
                Run(m, Hide(Near(Forms.Slime, true)), d.Thresholds.searchSeconds - 0.4f);   // 기본 시간이면 아직 수색 중이어야 한다
                Assert.AreEqual(AlertStage.Calm, m.Stage);
            }
            finally { sp.searchOverride = old; }
        }

        // 문서(2-4a)의 리터럴 값과 데이터가 어긋나면 실패한다 (다른 테스트는 데이터로 계산하므로 이 하나가 문서와 데이터의 연결을 지킨다).
        [Test]
        public void AC1_to_3_document_literal_rates_match_data()
        {
            Assert.AreEqual(-0.5f, ExpectedRate(d, "duck", "duck", 2f, vigilance: false, lone: false), 0.01f, "AC-1");
            Assert.AreEqual(4.5f, ExpectedRate(d, "duck", "duck", 2f, vigilance: false, lone: true), 0.01f, "AC-2");
            Assert.AreEqual(22f, ExpectedRate(d, "duck", Forms.Slime, 2f, vigilance: true, lone: false), 0.01f, "AC-3");
        }
    }
}
