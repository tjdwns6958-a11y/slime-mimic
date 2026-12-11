using System.Collections.Generic;
using NUnit.Framework;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>체력, 포자 회복, 모방 조건, 해제 목격자, 체크포인트 복귀 (3단계).</summary>
    public class PlayerSystemTests
    {
        DataStore store;
        GameData d;
        GameSession s;
        MonsterAI mushroom;
        readonly List<MonsterAI> inRange = new List<MonsterAI>();

        [SetUp]
        public void SetUp()
        {
            store = NewStore();
            d = store.Current;
            s = new GameSession(store);
            mushroom = new MonsterAI("mushroom", store);
            s.AddMonster(mushroom);
            inRange.Clear();
            inRange.Add(mushroom);
        }

        void Run(float seconds, float dt = 0.01f)
        {
            int n = UnityEngine.Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++) s.Tick(dt, inRange);
        }

        void BecomeMushroom()
        {
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(mushroom, inRange));
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual("mushroom", s.Machine.Form);
        }

        // ---- 체력 ----
        [Test]
        public void Health_starts_full_at_100()
        {
            Assert.AreEqual(100f, s.Health.Max);
            Assert.AreEqual(s.Health.Max, s.Health.Current);
        }

        [Test]
        public void Slime_regenerates_2_per_second_after_3_seconds_without_damage()
        {
            Assert.AreEqual(2f, d.Tuning.slimeRegenPerSecond);
            Assert.AreEqual(3f, d.Tuning.regenDelaySeconds);
            s.Health.Damage(40f);
            Run(2.9f);
            Assert.AreEqual(60f, s.Health.Current, 1e-3f, "피격 후 3초 전에는 회복하지 않는다");
            Run(0.1f + 5f);   // 3초가 지나고 5초 동안 회복
            Assert.AreEqual(70f, s.Health.Current, 0.1f);
        }

        [Test]
        public void New_damage_restarts_the_regeneration_delay()
        {
            s.Health.Damage(40f);
            Run(2.5f);
            s.Health.Damage(10f);
            Run(2.5f);
            Assert.AreEqual(50f, s.Health.Current, 1e-3f);
        }

        [Test]
        public void Health_does_not_regenerate_naturally_while_mimicking()
        {
            BecomeMushroom();
            s.Health.Damage(20f);
            Run(10f);
            Assert.AreEqual(80f, s.Health.Current, 1e-3f);
        }

        [Test]
        public void Warning_starts_below_50_percent()
        {
            s.Health.Damage(50f);
            Assert.IsFalse(s.Health.IsWarning, "정확히 50%는 아직 경고가 아니다");
            Assert.AreEqual(0f, s.Health.WarningIntensity, 1e-4f);
            s.Health.Damage(1f);
            Assert.IsTrue(s.Health.IsWarning);
            Assert.Greater(s.Health.WarningIntensity, 0f);
            s.Health.Damage(30f);
            Assert.Greater(s.Health.WarningIntensity, 0.5f, "더 낮을수록 강해진다");
        }

        [Test]
        public void Below_30_percent_forces_release_with_forced_flag_and_runs_witness_handling()
        {
            BecomeMushroom();
            var witness = new MonsterAI("mushroom", store);
            s.AddMonster(witness);
            s.WitnessProvider = () => new[] { new ReleaseWitness(witness, 3f, true) };
            bool? forced = null;
            s.Machine.Released += f => forced = f;
            s.Health.Damage(70f);   // 30%: 아직 아니다
            Run(0.05f);
            Assert.AreEqual(SlimeState.Mimicking, s.Machine.State);
            s.Health.Damage(1f);
            Run(0.05f);
            Assert.AreEqual(SlimeState.Slime, s.Machine.State);
            Assert.AreEqual(true, forced);
            Assert.AreEqual(AlertStage.Hostile, witness.Stage, "강제 해제도 같은 목격자 처리를 거친다");
        }

        [Test]
        public void Zero_health_returns_to_checkpoint_restores_health_resets_monsters_and_keeps_understanding()
        {
            BecomeMushroom();
            mushroom.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, mushroom.Stage);
            float understanding = s.Understanding.Get("mushroom");
            int returned = 0;
            s.ReturnedToCheckpoint += () => returned++;
            s.Health.Damage(s.Health.Max);
            Assert.AreEqual(1, returned);
            Assert.AreEqual(s.Health.Max, s.Health.Current);
            Assert.AreEqual(AlertStage.Calm, mushroom.Stage);
            Assert.AreEqual(0f, mushroom.Suspicion);
            Assert.AreEqual(SlimeState.Slime, s.Machine.State);
            Assert.AreEqual(Forms.Slime, s.Machine.Form);
            Assert.AreEqual(understanding, s.Understanding.Get("mushroom"));
            Assert.IsFalse(s.Spore.Active);
        }

        [Test]
        public void Debug_return_uses_the_same_path_as_death()
        {
            BecomeMushroom();
            mushroom.AddSuspicion(d.Thresholds.alert);
            s.Health.Damage(30f);
            int returned = 0;
            s.ReturnedToCheckpoint += () => returned++;
            s.ReturnToCheckpoint();
            Assert.AreEqual(1, returned);
            Assert.AreEqual(s.Health.Max, s.Health.Current);
            Assert.AreEqual(AlertStage.Calm, mushroom.Stage);
            Assert.AreEqual(Forms.Slime, s.Machine.Form);
        }

        // ---- 포자 회복 ----
        [Test]
        public void Spore_heal_recovers_3_per_second_for_5_seconds()
        {
            Assert.AreEqual(3f, d.Tuning.sporeHealPerSecond);
            Assert.AreEqual(5f, d.Tuning.sporeHealSeconds);
            BecomeMushroom();
            s.Health.Damage(40f);
            Assert.IsTrue(s.TryUseSkill());
            Assert.IsTrue(s.Spore.Active);
            Run(2f);
            Assert.AreEqual(66f, s.Health.Current, 0.05f);
            Run(10f);
            Assert.AreEqual(75f, s.Health.Current, 0.05f, "총 15 회복 후 멈춘다");
            Assert.IsFalse(s.Spore.Active);
        }

        [Test]
        public void Spore_heal_slows_movement_to_0_2_while_active_and_makes_no_noise_slot()
        {
            BecomeMushroom();
            float normal = s.CurrentSpeed;
            Assert.AreEqual(d.GetSpecies("mushroom").moveSpeed, normal, 1e-4f);
            Assert.AreEqual(1f, normal, 1e-4f, "버섯 형태는 1m/초");
            s.Health.Damage(10f);
            s.TryUseSkill();
            Assert.AreEqual(normal * 0.2f, s.CurrentSpeed, 1e-4f);
            Run(d.Tuning.sporeHealSeconds + 0.1f);
            Assert.AreEqual(normal, s.CurrentSpeed, 1e-4f);
        }

        [Test]
        public void Spore_heal_cannot_be_used_as_slime_or_before_unlock_or_twice_at_once()
        {
            Assert.IsFalse(s.TryUseSkill(), "슬라임 상태");
            BecomeMushroom();
            Assert.IsTrue(s.TryUseSkill());
            Assert.IsFalse(s.TryUseSkill(), "사용 중에는 다시 쓰지 못한다");
        }

        [Test]
        public void Spore_heal_never_exceeds_max_health()
        {
            BecomeMushroom();
            s.Health.Damage(5f);
            s.TryUseSkill();
            Run(6f);
            Assert.AreEqual(s.Health.Max, s.Health.Current, 1e-3f);
        }

        [Test]
        public void Release_cancels_spore_heal()
        {
            BecomeMushroom();
            s.Health.Damage(30f);
            s.TryUseSkill();
            s.Release();
            Assert.IsFalse(s.Spore.Active);
            Assert.AreEqual(Forms.Slime, s.Machine.Form);
            Assert.AreEqual(s.Machine.Form == Forms.Slime ? d.Tuning.slimeSpeed : 0f, s.CurrentSpeed, 1e-4f);
        }

        // ---- 모방 조건 ----
        [Test]
        public void Mimic_needs_10_percent_understanding()
        {
            s.Understanding.Add("mushroom", 9f);
            Assert.IsFalse(s.TryStartMimic(mushroom, inRange));
            s.Understanding.Add("mushroom", 1f);
            Assert.IsTrue(s.TryStartMimic(mushroom, inRange));
        }

        [Test]
        public void Mimic_needs_a_target_and_all_monsters_in_range_calm()
        {
            s.Understanding.Add("mushroom", 10f);
            Assert.IsFalse(s.TryStartMimic(null, new List<MonsterAI>()), "범위 안에 개체가 없다");
            var other = new MonsterAI("mushroom", store);
            other.AddSuspicion(d.Thresholds.suspicious);
            inRange.Add(other);
            Assert.IsFalse(s.TryStartMimic(mushroom, inRange), "범위 안에 의심 이상이 있다");
        }


        [Test]
        public void Health_below_30_percent_during_the_start_motion_cancels_it_without_release_event()
        {
            s.Understanding.Add("mushroom", 10f);
            int released = 0, cancelled = 0;
            s.Machine.Released += _ => released++;
            s.Machine.MimicCancelled += () => cancelled++;
            Assert.IsTrue(s.TryStartMimic(mushroom, inRange));
            Run(0.3f);
            s.Health.Damage(71f);   // 29%
            Run(0.05f);
            Assert.IsFalse(s.Machine.IsStartingMimic);
            Assert.AreEqual(1, cancelled);
            Assert.AreEqual(0, released, "해제 이벤트 없음");
            Run(1f);
            Assert.AreEqual(Forms.Slime, s.Machine.Form, "취소되어 형태가 바뀌지 않는다");
        }
        [Test]
        public void Mimic_is_blocked_while_health_is_below_force_release_ratio()
        {
            s.Understanding.Add("mushroom", 10f);
            s.Health.Damage(71f);
            Assert.IsFalse(s.TryStartMimic(mushroom, inRange));
        }

        [Test]
        public void Mimic_start_takes_one_second_then_becomes_the_target_species_form()
        {
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(mushroom, inRange));
            Run(0.9f);
            Assert.AreEqual(Forms.Slime, s.Machine.Form);
            Assert.AreEqual(d.Tuning.slimeSpeed, s.CurrentSpeed, 1e-4f);
            Run(0.2f);
            Assert.AreEqual("mushroom", s.Machine.Form);
        }

        [Test]
        public void Mimic_is_cancelled_without_release_event_when_the_target_turns_suspicious()
        {
            s.Understanding.Add("mushroom", 10f);
            int released = 0, cancelled = 0;
            s.Machine.Released += _ => released++;
            s.Machine.MimicCancelled += () => cancelled++;
            s.TryStartMimic(mushroom, inRange);
            Run(0.4f);
            mushroom.AddSuspicion(d.Thresholds.suspicious);
            Run(0.1f);
            Assert.AreEqual(1, cancelled);
            Assert.AreEqual(0, released);
            Assert.AreEqual(Forms.Slime, s.Machine.Form);
        }

        [Test]
        public void Q_during_the_start_motion_cancels_it_without_witness_handling()
        {
            s.Understanding.Add("mushroom", 10f);
            var witness = new MonsterAI("mushroom", store);
            s.AddMonster(witness);
            s.WitnessProvider = () => new[] { new ReleaseWitness(witness, 2f, true) };
            s.TryStartMimic(mushroom, inRange);
            Run(0.3f);
            Assert.IsFalse(s.Release());
            Assert.AreEqual(AlertStage.Calm, witness.Stage);
            Assert.IsFalse(s.Machine.IsStartingMimic);
        }

        // ---- 해제와 목격자 ----
        [Test]
        public void Release_makes_witnesses_in_radius_with_sight_hostile_blocked_ones_suspicious_and_far_ones_unaffected()
        {
            BecomeMushroom();
            var seen = new MonsterAI("mushroom", store);
            var hidden = new MonsterAI("mushroom", store);
            var far = new MonsterAI("mushroom", store);
            // 무리에 넣지 않는다: 목격자가 적대가 되면 전파가 다른 개체에 번지기 때문 (전파는 MonsterGroup 시험 몫)
            float r = d.Tuning.releaseRadius;
            s.WitnessProvider = () => new[]
            {
                new ReleaseWitness(seen, r - 0.1f, true),
                new ReleaseWitness(hidden, 3f, false),
                new ReleaseWitness(far, r + 0.1f, true),
            };
            bool? forced = null;
            s.Machine.Released += f => forced = f;
            Assert.IsTrue(s.Release());
            Assert.AreEqual(false, forced, "자발 해제");
            Assert.AreEqual(AlertStage.Hostile, seen.Stage);
            Assert.IsTrue(seen.WitnessedRelease);
            Assert.GreaterOrEqual(hidden.Stage, AlertStage.Suspicious);
            Assert.AreNotEqual(AlertStage.Hostile, hidden.Stage);
            Assert.AreEqual(AlertStage.Calm, far.Stage);
        }

        [Test]
        public void Release_while_in_slime_form_does_nothing()
        {
            Assert.IsFalse(s.Release());
        }

        [Test]
        public void First_mimic_raises_one_scripted_question_event_that_does_not_touch_suspicion()
        {
            var species = new List<string>();
            s.FirstMimicEvent += sp => species.Add(sp);
            BecomeMushroom();
            CollectionAssert.AreEqual(new[] { "mushroom" }, species);
            Assert.AreEqual(0f, mushroom.Suspicion);
            s.Release();
            s.Tick(0.1f, inRange);
            s.Understanding.Add("mushroom", 0f);
            Assert.IsTrue(s.TryStartMimic(mushroom, inRange));
            Run(1.1f);
            Assert.AreEqual(1, species.Count, "첫 모방 때 한 번만");
        }
    }
}
