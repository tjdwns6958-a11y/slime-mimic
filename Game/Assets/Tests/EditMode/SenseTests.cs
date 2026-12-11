using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>감지 수학, 적대 해제 추적, 머리 위 표시 (3단계).</summary>
    public class SenseTests
    {
        static readonly Vector3 Origin = Vector3.zero;

        [Test]
        public void Sight_cone_is_120_degrees_so_59_degrees_is_inside_and_61_is_outside()
        {
            var t = NewStore().Current.Thresholds;
            Assert.AreEqual(120f, t.sightAngleDegrees);
            Vector3 At(float deg, float dist) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad)) * dist;
            Assert.IsTrue(Detection.InCone(Origin, Vector3.forward, At(59f, 5f), t.sightAngleDegrees, t.sightFarDistance));
            Assert.IsFalse(Detection.InCone(Origin, Vector3.forward, At(61f, 5f), t.sightAngleDegrees, t.sightFarDistance));
            Assert.IsTrue(Detection.InCone(Origin, Vector3.forward, At(-59f, 5f), t.sightAngleDegrees, t.sightFarDistance));
            Assert.IsFalse(Detection.InCone(Origin, Vector3.forward, At(180f, 2f), t.sightAngleDegrees, t.sightFarDistance), "뒤쪽");
        }

        [Test]
        public void Sight_distance_is_8m()
        {
            var t = NewStore().Current.Thresholds;
            Assert.AreEqual(8f, t.sightFarDistance);
            Assert.IsTrue(Detection.InCone(Origin, Vector3.forward, new Vector3(0, 0, 7.9f), t.sightAngleDegrees, t.sightFarDistance));
            Assert.IsFalse(Detection.InCone(Origin, Vector3.forward, new Vector3(0, 0, 8.1f), t.sightAngleDegrees, t.sightFarDistance));
        }

        [Test]
        public void Cone_ignores_height_difference()
        {
            Assert.IsTrue(Detection.InCone(Origin, Vector3.forward, new Vector3(0, 3f, 5f), 120f, 8f));
        }

        [Test]
        public void Hostile_release_needs_distance_out_of_sight_and_time_read_from_data_every_tick()
        {
            var d = NewStore().Current.Tuning;
            float dist = d.hostileReleaseDistance, secs = d.hostileReleaseSeconds;
            var tr = new HostileReleaseTracker();
            Assert.IsFalse(tr.Tick(10f, true, 20f, dist, secs), "시야 안");
            Assert.IsFalse(tr.Tick(10f, false, dist - 0.1f, dist, secs), "가까움");
            Assert.IsFalse(tr.Tick(secs - 0.1f, false, dist + 1f, dist, secs));
            Assert.IsTrue(tr.Tick(0.2f, false, dist + 1f, dist, secs));
            tr.Tick(0.1f, true, 20f, dist, secs);
            Assert.IsFalse(tr.Tick(0.1f, false, 20f, dist, secs), "시야에 들어오면 시간이 처음부터");
            // 핫리로드: 기준값이 바뀌면 다음 틱부터 새 값이 적용된다
            Assert.IsTrue(tr.Tick(0.1f, false, 20f, dist, 0.15f), "필요 시간을 줄이면 곧바로 충족");
            Assert.IsFalse(tr.Tick(0.1f, false, 20f, 25f, secs), "필요 거리를 늘리면 다시 미충족");
        }

        [Test]
        public void Species_sight_values_win_and_thresholds_are_the_default()
        {
            var t = NewStore().Current.Thresholds;
            var custom = new SpeciesData { sightAngle = 90f, sightDistance = 5f };
            Assert.AreEqual(90f, custom.SightAngle(t));
            Assert.AreEqual(5f, custom.SightRange(t));
            var unset = new SpeciesData { sightAngle = 0f, sightDistance = 0f };
            Assert.AreEqual(t.sightAngleDegrees, unset.SightAngle(t));
            Assert.AreEqual(t.sightFarDistance, unset.SightRange(t));
        }

        [Test]
        public void Shipped_species_sight_values_match_the_thresholds_defaults()
        {
            var d = NewStore().Current;
            foreach (var sp in d.Tuning.species)
            {
                Assert.AreEqual(d.Thresholds.sightAngleDegrees, sp.SightAngle(d.Thresholds), sp.id + " 시야각");
                Assert.AreEqual(d.Thresholds.sightFarDistance, sp.SightRange(d.Thresholds), sp.id + " 시야 거리");
            }
        }

        [Test]
        public void Overhead_icons_match_the_alert_stage_table()
        {
            Assert.AreEqual("~", MonsterIcons.For(AlertStage.Calm).Text);
            Assert.AreEqual("?", MonsterIcons.For(AlertStage.Suspicious).Text);
            Assert.AreEqual("!", MonsterIcons.For(AlertStage.Alert).Text);
            Assert.AreEqual("!!", MonsterIcons.For(AlertStage.Hostile).Text);
            Assert.AreEqual("?", MonsterIcons.For(AlertStage.Searching).Text);
            Assert.Greater(MonsterIcons.For(AlertStage.Hostile).Color.r, 0.8f);
            Assert.Greater(MonsterIcons.For(AlertStage.Hostile).Color.b, -1f);
            Assert.Greater(MonsterIcons.For(AlertStage.Searching).Color.b, MonsterIcons.For(AlertStage.Searching).Color.r, "수색은 파랑");
            Assert.AreNotEqual(MonsterIcons.For(AlertStage.Suspicious).Color, MonsterIcons.For(AlertStage.Searching).Color);
        }
    }
}
