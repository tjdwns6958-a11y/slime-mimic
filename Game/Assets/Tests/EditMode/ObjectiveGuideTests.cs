using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>목표 안내 (사용자 평가 "목표가 안 보임" 대응): 위치·이해도·형태로 지금 할 일이 한 판 순서대로 바뀐다.</summary>
    public class ObjectiveGuideTests
    {
        DataStore store;
        GameSession s;
        readonly List<MonsterAI> inRange = new List<MonsterAI>();
        ObjectiveGuide.Zones zones;

        [SetUp]
        public void SetUp()
        {
            store = NewStore();
            s = new GameSession(store);
            inRange.Clear();
            zones = WorldLayout.ObjectiveZones;
        }

        ObjectiveStep At(float z, bool broken = false, bool goal = false) => ObjectiveGuide.Compute(z, broken, goal, s, zones);

        void Become(string species)
        {
            var m = new MonsterAI(species, store);
            s.AddMonster(m);
            inRange.Clear();
            inRange.Add(m);
            s.Understanding.Add(species, 10f);
            Assert.IsTrue(s.TryStartMimic(m, inRange));
            float t = store.Current.Tuning.mimicStartSeconds + 0.05f;
            for (int i = 0; i < Mathf.RoundToInt(t / 0.01f); i++) s.Tick(0.01f, inRange);
            Assert.AreEqual(species, s.Machine.Form);
        }

        [Test]
        public void Zone_bounds_follow_the_map_order()
        {
            Assert.Less(WorldLayout.MushroomSpawns[1].z, zones.duckZoneZ, "버섯은 오리 지대 앞");
            Assert.Less(zones.duckZoneZ, WorldLayout.DuckMinZ + 0.01f, "오리 지대 경계는 오리 이동 범위 시작 이하");
            Assert.LessOrEqual(zones.bearZoneZ, WorldLayout.BearObservePoint.z, "관찰 지점에서는 곰 단계");
            Assert.AreEqual(WorldLayout.ObstacleCenter.z, zones.obstacleZ);
        }

        [Test]
        public void Start_asks_to_observe_mushrooms_then_mimic_them()
        {
            Assert.AreEqual(ObjectiveStep.ObserveMushroom, At(WorldLayout.Checkpoint.z));
            s.Understanding.Add("mushroom", 10f);
            Assert.AreEqual(ObjectiveStep.MimicMushroom, At(15f));
        }

        [Test]
        public void After_first_mimic_the_goal_is_the_duck_zone()
        {
            Become("mushroom");
            Assert.AreEqual(ObjectiveStep.CrossDucks, At(20f));
            Assert.AreEqual(ObjectiveStep.CrossDucks, At(50f));
        }

        [Test]
        public void Bear_zone_asks_observe_then_mimic_then_break()
        {
            Assert.AreEqual(ObjectiveStep.ObserveBear, At(WorldLayout.BearObservePoint.z));
            Become("bear");
            Assert.AreEqual(ObjectiveStep.BreakObstacle, At(70f));
            s.Release();
            Assert.AreEqual(ObjectiveStep.MimicBear, At(70f), "이해도가 있으면 다시 모방");
        }

        [Test]
        public void Broken_obstacle_or_passing_it_points_to_exit_and_goal_ends()
        {
            Assert.AreEqual(ObjectiveStep.ReachExit, At(70f, broken: true));
            Assert.AreEqual(ObjectiveStep.ReachExit, At(WorldLayout.ObstacleCenter.z + 1f));
            Assert.AreEqual(ObjectiveStep.Done, At(WorldLayout.GoalZ + 1f, goal: true));
        }

        [Test]
        public void Every_step_has_korean_text_and_number()
        {
            foreach (ObjectiveStep st in System.Enum.GetValues(typeof(ObjectiveStep)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(ObjectiveGuide.Text(st)));
                Assert.That(ObjectiveGuide.Number(st), Is.InRange(1, ObjectiveGuide.Total + 1));
            }
        }
    }
}
