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
        public void Hostile_release_needs_distance_out_of_sight_and_time()
        {
            var d = NewStore().Current.Tuning;
            var tr = new HostileReleaseTracker(d.hostileReleaseDistance, d.hostileReleaseSeconds);
            Assert.IsFalse(tr.Tick(10f, true, 20f), "시야 안");
            Assert.IsFalse(tr.Tick(10f, false, d.hostileReleaseDistance - 0.1f), "가까움");
            Assert.IsFalse(tr.Tick(d.hostileReleaseSeconds - 0.1f, false, d.hostileReleaseDistance + 1f));
            Assert.IsTrue(tr.Tick(0.2f, false, d.hostileReleaseDistance + 1f));
            tr.Tick(0.1f, true, 20f);
            Assert.IsFalse(tr.Tick(0.1f, false, 20f), "시야에 들어오면 시간이 처음부터");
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
