using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>5단계 곰과 장애물: 앞발 공격, 소음 일반화, 부서지는 장애물 규칙, 종료 지점, S1(곰의 배율 차이), S3(소음은 시야와 무관), 4단계 후속(오리 행동 값 데이터화).</summary>
    public class BearTests
    {
        DataStore store;
        GameData d;
        GameSession s;
        MonsterAI bear;
        readonly List<MonsterAI> inRange = new List<MonsterAI>();

        [SetUp]
        public void SetUp()
        {
            store = NewStore();
            d = store.Current;
            s = new GameSession(store);
            bear = new MonsterAI("bear", store);
            s.AddMonster(bear);
            inRange.Clear();
            inRange.Add(bear);
        }

        void Run(float seconds, float dt = 0.01f)
        {
            int n = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++) s.Tick(dt, inRange);
        }

        void BecomeBear(float understanding = 10f)
        {
            s.Understanding.Add("bear", understanding);
            Assert.IsTrue(s.TryStartMimic(bear, inRange));
            Run(d.Tuning.mimicStartSeconds + 0.05f);
            Assert.AreEqual("bear", s.Machine.Form);
        }

        // ---- 데이터 ----
        [Test]
        public void Bear_tuning_values_come_from_data()
        {
            var t = d.Tuning;
            Assert.AreEqual(25f, t.bearDamage);
            Assert.AreEqual(1f, t.bearAttackInterval);
            Assert.AreEqual(1.2f, t.bearContactRange);
            Assert.AreEqual(2.5f, t.pawRadius);
            Assert.AreEqual(1f, t.pawNoiseSeconds);
            Assert.AreEqual(1f, t.pawCooldown);
            Assert.AreEqual(1f, t.pawDamage);
            Assert.AreEqual(3f, t.obstacleHealth);
            Assert.AreEqual(NoiseLevel.Medium, d.GetSpecies("bear").SkillNoise("paw_attack"));
            Assert.AreEqual(3f, d.GetSpecies("bear").moveSpeed, "곰 추격 속도 3m/초");
            Assert.AreEqual(2f, d.GetSpecies("bear").patrolSpeed, "곰 순찰 속도 2m/초");
            Assert.IsFalse(d.GetSpecies("bear").sendsPropagation);
            Assert.IsFalse(d.GetSpecies("bear").receivesPropagation);
            Assert.Greater(t.bearPauseSeconds, 0f);
            Assert.Greater(t.bearAlertStopDistance, t.bearContactRange, "경계 접근은 접촉 거리 밖에서 멈춘다");
            Assert.Greater(t.bearSearchRadius, 0f);
            Assert.Greater(t.bearSearchSpeedScale, 0f);
        }

        [Test]
        public void Duck_behavior_values_moved_from_code_to_data_with_the_same_numbers()
        {
            var t = d.Tuning;
            Assert.AreEqual(0.5f, t.duckPatrolSpeedScale);
            Assert.AreEqual(0.4f, t.duckLeaderSpeedScale);
            Assert.AreEqual(0.5f, t.duckSearchSpeedScale);
            Assert.AreEqual(2.2f, t.duckAlertStopDistance);
            Assert.AreEqual(3f, t.duckSearchRadius);
            Assert.AreEqual(1.5f, t.duckPatrolPauseSeconds);
            Assert.AreEqual(1.5f, t.duckWanderPauseMin);
            Assert.AreEqual(3.5f, t.duckWanderPauseMax);
        }

        // ---- 앞발 공격 ----
        [Test]
        public void Paw_attack_result_is_locked_before_unlock_and_used_after()
        {
            var paw = new PawAttack(store, s.Understanding);
            Assert.AreEqual(SkillResult.NoSkill, paw.TryStart("duck"), "곰 형태가 아니면 스킬 없음");
            Assert.AreEqual(SkillResult.Locked, paw.TryStart("bear"), "이해도 0%");
            s.Understanding.Add("bear", 9.9f);
            Assert.AreEqual(SkillResult.Locked, paw.TryStart("bear"), "9.9%");
            s.Understanding.Add("bear", 0.1f);
            Assert.AreEqual(SkillResult.Used, paw.TryStart("bear"), "10%");
        }

        [Test]
        public void Paw_attack_makes_medium_noise_for_1_second_then_cools_down_1_second_from_use()
        {
            BecomeBear(10f);
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.AreEqual(NoiseLevel.Medium, s.CurrentNoise, "사용 순간부터 소음 중간");
            Assert.AreEqual(SkillResult.Active, s.UseSkill(), "소음이 나는 동안 다시 못 쓴다");
            Run(0.9f);
            Assert.AreEqual(NoiseLevel.Medium, s.CurrentNoise);
            Run(0.2f);
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise, "1초 뒤 소음 끝");
            Assert.AreEqual(SkillResult.Used, s.UseSkill(), "재사용 대기 1초가 끝나 다시 쓴다");
        }

        [Test]
        public void Paw_attack_needs_bear_form_and_release_cancels_noise_and_return_resets_cooldown()
        {
            s.Understanding.Add("bear", 10f);
            Assert.AreEqual(SkillResult.NotMimicking, s.UseSkill(), "슬라임 상태");
            BecomeBear(0f);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            s.Release();
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise, "해제하면 소음도 멈춘다");
            s.ReturnToCheckpoint();
            Assert.AreEqual(0f, s.Paw.CooldownRemaining, "복귀하면 대기 초기화");
        }

        [Test]
        public void Current_noise_is_the_louder_of_paw_and_call_signal()
        {
            BecomeBear(10f);
            s.UseSkill();
            Assert.AreEqual(NoiseLevel.Medium, s.CurrentNoise);
            Assert.AreEqual(NoiseLevel.Small, store.Current.GetSpecies("duck").SkillNoise("call_signal"));
        }

        [Test]
        public void Other_forms_do_not_make_paw_noise_and_bear_form_has_no_call_signal()
        {
            var mush = new MonsterAI("mushroom", store);
            s.AddMonster(mush);
            var r = new List<MonsterAI> { mush };
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(mush, r));
            for (int i = 0; i < 110; i++) s.Tick(0.01f, r);
            Assert.AreEqual(SkillResult.Used, s.UseSkill());
            Assert.AreEqual(NoiseLevel.None, s.CurrentNoise, "포자 회복은 소음 없음");
            Assert.IsFalse(s.Paw.Active);
        }

        // ---- 포자 회복 거부 사유 ----
        [Test]
        public void Spore_heal_reasons_are_distinct_no_skill_locked_active()
        {
            Assert.AreEqual(SkillResult.NoSkill, s.Spore.TryStart("duck"), "버섯 형태가 아니다");
            Assert.AreEqual(SkillResult.Locked, s.Spore.TryStart("mushroom"), "해금 전");
            s.Understanding.Add("mushroom", 10f);
            Assert.AreEqual(SkillResult.Used, s.Spore.TryStart("mushroom"));
            Assert.AreEqual(SkillResult.Active, s.Spore.TryStart("mushroom"), "사용 중");
        }

        // ---- 부서지는 장애물 ----
        [Test]
        public void Breakable_obstacle_breaks_on_the_third_hit_and_ignores_hits_after()
        {
            var o = new Breakable(d.Tuning.obstacleHealth);
            int broke = 0;
            o.Broke += () => broke++;
            Assert.IsTrue(o.Hit(d.Tuning.pawDamage));
            Assert.AreEqual(2f, o.Current);
            Assert.IsFalse(o.Broken);
            Assert.IsTrue(o.Hit(d.Tuning.pawDamage));
            Assert.IsFalse(o.Broken, "2타까지는 안 부서진다");
            Assert.IsTrue(o.Hit(d.Tuning.pawDamage));
            Assert.IsTrue(o.Broken, "3타에 부서진다");
            Assert.AreEqual(1, broke);
            Assert.IsFalse(o.Hit(d.Tuning.pawDamage), "부서진 뒤 피해는 무시");
            Assert.AreEqual(0f, o.Current);
            Assert.AreEqual(1, broke, "부서짐 이벤트는 한 번");
            Assert.IsFalse(new Breakable(3f).Hit(0f), "피해 0은 무시");
        }

        // ---- 좌표 조건 (05절 5단계 착수 값) ----
        [Test]
        public void Zone4_layout_satisfies_the_start_value_conditions()
        {
            Assert.AreEqual(5f, WorldLayout.ObstacleCenter.z - WorldLayout.BearPatrolA.z, 1e-4f, "곰 순찰선에서 장애물까지 5m");
            Assert.AreEqual(WorldLayout.BearPatrolA.z, WorldLayout.BearPatrolB.z, "z=71 직선 왕복");
            Assert.AreEqual(-5f, WorldLayout.BearPatrolA.x); Assert.AreEqual(5f, WorldLayout.BearPatrolB.x);
            Assert.GreaterOrEqual(Vector3.Distance(WorldLayout.DuckPatrolA, WorldLayout.ObstacleCenter), 15f, "순찰 오리와 장애물은 15m 이상");
            Assert.GreaterOrEqual(Vector3.Distance(WorldLayout.DuckPatrolB, WorldLayout.ObstacleCenter), 15f);
            Assert.GreaterOrEqual(WorldLayout.ObstacleCenter.z - WorldLayout.DuckMaxZ, 15f, "오리 이동 범위 끝과도 15m");
            Assert.AreEqual(WorldLayout.ObstacleCenter.z + 15f, WorldLayout.GoalZ, 1e-4f, "종료 지점은 장애물 너머 15m (z=91)");
            Assert.AreEqual(WorldLayout.ObstacleSize.x, WorldLayout.WallInnerX * 2f, 1e-4f, "장애물 폭이 벽 사이를 정확히 메운다");
            Assert.Less(WorldLayout.ObstacleSize.y, 1f, "장애물은 낮다");
            Assert.LessOrEqual(WorldLayout.BearMaxZ, WorldLayout.ObstacleCenter.z - WorldLayout.ObstacleSize.z * 0.5f, "앞마당은 장애물 앞까지");
            Assert.AreEqual(WorldLayout.BearMaxZ - WorldLayout.BearMinZ, 11f);
            foreach (var p in new[] { WorldLayout.BearPatrolA, WorldLayout.BearPatrolB })
                Assert.AreEqual(p, BearBehavior.Clamp(p), "순찰선은 앞마당 안");
        }

        [Test]
        public void Bear_observe_point_is_8_5_to_10_m_from_the_bear_along_the_whole_patrol_and_far_enough_from_the_cover()
        {
            var p = WorldLayout.BearObservePoint;
            for (float x = WorldLayout.BearPatrolA.x; x <= WorldLayout.BearPatrolB.x + 1e-4f; x += 0.25f)
            {
                float dist = Vector3.Distance(p, new Vector3(x, 0f, WorldLayout.BearPatrolA.z));
                Assert.GreaterOrEqual(dist, d.GetSpecies("bear").vigilanceRadius + 0.5f, $"곰 x={x}: 감시 반경 8m 밖(8.5m 이상)");
                Assert.LessOrEqual(dist, d.Tuning.clickDistance, $"곰 x={x}: 클릭·관찰 범위 10m 안");
            }
            Assert.Less(Mathf.Abs(WorldLayout.ObserveCoverCenter.z - p.z), 1.5f, "가림 바위가 관찰 지점 바로 남쪽");
            Assert.Greater(WorldLayout.ObserveCoverCenter.z, WorldLayout.DuckMaxZ, "바위는 오리 이동 범위 밖 (오리가 바위에 걸리지 않는다)");
        }

        // ---- 거부 안내 문구 ----
        [Test]
        public void Skill_denial_message_names_the_skill_of_the_current_form()
        {
            Assert.IsTrue(GameHud.SkillMessage(SkillResult.Locked, "bear", s).Contains("앞발"));
            Assert.IsFalse(GameHud.SkillMessage(SkillResult.Locked, "bear", s).Contains("울음"));
            Assert.IsTrue(GameHud.SkillMessage(SkillResult.Locked, "duck", s).Contains("울음 신호"));
            Assert.IsTrue(GameHud.SkillMessage(SkillResult.Locked, "mushroom", s).Contains("포자 회복"));
            Assert.IsTrue(GameHud.SkillMessage(SkillResult.Cooldown, "bear", s).Contains("앞발"));
            Assert.IsTrue(GameHud.SkillMessage(SkillResult.Cooldown, "duck", s).Contains("울음 신호"));
        }

        // ---- 종료 지점 ----
        [Test]
        public void Goal_is_reached_at_z_91_in_any_form_and_a_new_run_clears_it()
        {
            Assert.IsFalse(s.GoalReached);
            Assert.IsFalse(s.CheckGoal(90.9f, 91f));
            Assert.IsFalse(s.GoalReached);
            int fired = 0;
            s.GoalReachedEvent += () => fired++;
            Assert.IsTrue(s.CheckGoal(91f, 91f));
            Assert.IsTrue(s.GoalReached);
            s.CheckGoal(95f, 91f);
            Assert.AreEqual(1, fired, "종료 이벤트는 한 번");
            s.ReturnToCheckpoint();
            Assert.IsFalse(s.GoalReached, "복귀하면 새 판");
        }

        // ---- 곰 접촉 ----
        [Test]
        public void Bear_contact_attack_hits_25_every_second_within_1_2m()
        {
            var a = new ContactAttack();
            float total = 0f;
            for (int i = 0; i < 205; i++) total += a.Tick(0.01f, 1.2f, d.Tuning.bearContactRange, d.Tuning.bearAttackInterval, d.Tuning.bearDamage);
            Assert.AreEqual(75f, total, 1e-3f, "접촉 직후, 1초, 2초 세 번");
            var b = new ContactAttack();
            float none = 0f;
            for (int i = 0; i < 500; i++) none += b.Tick(0.01f, 1.21f, d.Tuning.bearContactRange, d.Tuning.bearAttackInterval, d.Tuning.bearDamage);
            Assert.AreEqual(0f, none, "1.2m 밖에서는 공격하지 않는다");
        }

        [Test]
        public void Four_bear_hits_kill_and_return_the_player_to_checkpoint_and_force_release_below_30_percent()
        {
            int returned = 0;
            s.ReturnedToCheckpoint += () => returned++;
            BecomeBear(10f);
            s.Health.Damage(d.Tuning.bearDamage * 3f);   // 100 - 75 = 25 (25%)
            Run(0.05f);
            Assert.AreEqual(SlimeState.Slime, s.Machine.State, "30% 미만이면 강제 해제");
            s.Health.Damage(d.Tuning.bearDamage);
            Assert.AreEqual(1, returned, "네 번째 피해로 체력 0 → 복귀");
        }

        // ---- 곰은 전파를 보내지도 받지도 않는다 ----
        [Test]
        public void Hostile_bear_sends_no_propagation_and_receives_none()
        {
            var duck = new MonsterAI("duck", store);
            var bear2 = new MonsterAI("bear", store);
            s.AddMonster(duck);
            s.AddMonster(bear2);
            bear.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, bear.Stage);
            Assert.AreEqual(AlertStage.Calm, duck.Stage, "오리에 전파되지 않는다");
            Assert.AreEqual(AlertStage.Calm, bear2.Stage, "같은 종 곰에도 가지 않는다 (sendsPropagation 없음)");
            duck.AddSuspicion(d.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Calm, bear2.Stage, "곰은 받지도 않는다");
        }

        // ---- S1: 곰에게 4m에서 버섯 형태 vs 오리 형태 ----
        [Test]
        public void S1_bear_gain_is_halved_for_mushroom_form_but_full_for_duck_form_so_duck_form_reaches_suspicion_sooner()
        {
            Assert.AreEqual(1, d.Reactions.GetLevel("bear", "mushroom"), "04b 곰 x 버섯 = 1");
            Assert.AreEqual(2, d.Reactions.GetLevel("bear", "duck"), "04b 곰 x 오리 = 2");
            Assert.AreEqual(0.5f, d.Multipliers.Get(1), 1e-4f, "값 1 = x0.5");
            Assert.AreEqual(1f, d.Multipliers.Get(2), 1e-4f, "값 2 = x1");
            float mushRate = ExpectedRate(d, "bear", "mushroom", 4f, vigilance: true, lone: false);
            float duckRate = ExpectedRate(d, "bear", "duck", 4f, vigilance: true, lone: false);
            Assert.Greater(duckRate, mushRate);

            var log = new StringBuilder();
            float Time(string form, float rate)
            {
                var m = new MonsterAI("bear", store);
                var obs = Near(form, false, 4f);
                float t = 0f;
                const float dt = 0.01f;
                while (m.Stage == AlertStage.Calm && t < 60f)
                {
                    m.Tick(dt, obs);
                    t += dt;
                    if (Mathf.Abs(t - Mathf.Round(t)) < dt / 2f) log.AppendLine($"S1 t={t:0.0}s bear vs {form} suspicion={m.Suspicion:0.0} stage={m.Stage}");
                }
                log.AppendLine($"S1 {form}: 의심까지 {t:0.0}s (기대 증가율 {rate:0.0}/초)");
                return t;
            }
            float mushT = Time("mushroom", mushRate);
            float duckT = Time("duck", duckRate);
            Debug.Log(log.ToString());
            Assert.Less(duckT, mushT, "오리 형태가 더 빠르게 의심에 닿는다");
            Assert.AreEqual(d.Thresholds.suspicious / duckRate, duckT, 0.1f);
            Assert.AreEqual(d.Thresholds.suspicious / mushRate, mushT, 0.1f);
        }

        // ---- S3: 소음은 시야와 무관하게 모든 관찰자에게 ----
        [Test]
        public void S3_paw_noise_raises_a_duck_within_6m_even_without_sight_and_not_beyond_6m()
        {
            var t = d.Thresholds;
            float noise = d.Noise.ValueOf(NoiseLevel.Medium);
            float mult = d.Multipliers.Get(d.Reactions.GetLevel("duck", "bear"));
            Assert.AreEqual(3, d.Reactions.GetLevel("duck", "bear"), "오리 x 곰 = 3 (곰 형태를 이미 경계)");

            float Rate(float distance, NoiseLevel level)
            {
                var duck = new MonsterAI("duck", store);
                var obs = new Observation { PlayerForm = "bear", InSight = false, Distance = distance, Noise = level };   // 시야 밖
                duck.Tick(1f, obs);
                return duck.Suspicion;
            }
            float quiet = Rate(5f, NoiseLevel.None);
            float loud = Rate(5f, NoiseLevel.Medium);
            Debug.Log($"S3 오리 5m 시야 밖 1초: 앞발 없음 {quiet:0.0}, 앞발 소음 {loud:0.0} (소음 기대 {noise * mult:0.0})");
            Assert.AreEqual(Mathf.Max(0f, t.vigilanceBonus - t.naturalDecay), quiet, 0.01f, "감시 반경 가산만");
            Assert.AreEqual(quiet + noise * mult, loud, 0.01f, "시야와 무관하게 소음만큼 더 오른다");
            Assert.AreEqual(Rate(7f, NoiseLevel.None), Rate(7f, NoiseLevel.Medium), 1e-4f, "소음 반경 밖은 영향 없음 (7m)");
            Assert.Greater(Rate(6f, NoiseLevel.Medium), Rate(6f, NoiseLevel.None), "6m 경계는 안");
        }
    }
}
