using System.Linq;
using NUnit.Framework;
using UnityEngine;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>
    /// 자동 완주 봇(RunBot)의 좌표가 배치(WorldLayout)와 수치(tuning.json)에서 어긋나면 잡는다 (05절 6단계 후속 PR).
    /// 배치를 바꾸면 봇의 고정 좌표(RunBot.Route)도 함께 갱신해야 하고, 여기가 그것을 알려 준다.
    /// </summary>
    public class RunBotRouteTests
    {
        GameData d;

        [SetUp]
        public void SetUp() { d = NewStore().Current; }

        [Test]
        public void Threat_radius_covers_every_species_sight_and_vigilance_with_a_margin()
        {
            float r = RunBot.Route.ThreatRadius(d.Tuning);
            foreach (var s in d.Tuning.species)
            {
                Assert.Greater(r, s.sightDistance, s.id + " 시야 거리보다 커야 위협을 놓치지 않는다");
                Assert.Greater(r, s.vigilanceRadius, s.id + " 감시 반경");
            }
            Assert.AreEqual(9f, r, 1e-4f, "현재 데이터에서 9m (값을 바꾸면 05절 기록도 갱신)");
        }

        [Test]
        public void Duck_click_distances_stay_inside_the_click_range_and_outside_the_duck_sight()
        {
            var t = d.Tuning;
            Assert.Less(RunBot.Route.DuckClickReach(t), t.clickDistance);
            Assert.Less(RunBot.Route.DuckClickWalkStop(t), RunBot.Route.DuckClickReach(t), "멈추는 거리가 더 가까이 가는 기준보다 안쪽");
            Assert.Greater(RunBot.Route.DuckSafeDistance(t), t.species.First(s => s.id == "duck").sightDistance);
            Assert.Less(RunBot.Route.DuckSafeDistance(t), RunBot.Route.DuckClickWalkStop(t), "안전 거리 밖에서 클릭 거리까지 다가갈 여지가 있다");
            Assert.Less(RunBot.Route.MushroomClickApproach, t.clickDistance, "버섯 클릭 접근 거리는 클릭 거리 안");
        }

        [Test]
        public void Derived_waypoints_follow_the_layout()
        {
            var strike = RunBot.Route.ObstacleStrikePoint;
            float gap = WorldLayout.ObstacleCenter.z - WorldLayout.ObstacleSize.z * 0.5f - strike.z;
            Assert.AreEqual(2f, gap, 1e-4f, "장애물 앞면에서 2m");
            Assert.LessOrEqual(gap, d.Tuning.pawRadius, "앞발 반경 안");
            Assert.GreaterOrEqual(strike.z, WorldLayout.BearMinZ);
            Assert.LessOrEqual(strike.z, WorldLayout.BearMaxZ, "곰 앞마당 안");
            Assert.GreaterOrEqual(RunBot.Route.ExitPoint.z, WorldLayout.GoalZ, "종료 지점 너머");
            Assert.Less(RunBot.Route.BearThreatZ, WorldLayout.BearMinZ);
            Assert.GreaterOrEqual(RunBot.Route.CoverSafeZ, WorldLayout.ObserveCoverCenter.z - WorldLayout.ObserveCoverScale.z * 0.5f, "가림 바위의 두께 안 (바위 줄을 넘었는지의 기준선)");
            Assert.LessOrEqual(RunBot.Route.CoverSafeZ, WorldLayout.ObserveCoverCenter.z + WorldLayout.ObserveCoverScale.z * 0.5f);
            Assert.Less(RunBot.Route.CoverSafeZ, WorldLayout.BearObservePoint.z, "안전 관찰 지점은 기준선 북쪽");
        }

        [Test]
        public void Fixed_points_stay_on_the_map_and_clear_of_the_bush_and_the_cover_rock()
        {
            foreach (var p in RunBot.Route.FixedPoints())
            {
                Assert.GreaterOrEqual(p.z, WorldLayout.CaveZMax, p + " 동굴 밖");
                Assert.Less(p.z, WorldLayout.GoalZ, p + " 종료 지점 앞");
                Assert.LessOrEqual(Mathf.Abs(p.x), WorldLayout.WallInnerX + 8f, p + " 지도 안");
                Assert.IsFalse(InsideCover(p, 0.4f), p + " 가림 바위에 박힘");
                Assert.IsFalse(InsideBush(p, 0.4f), p + " 수풀에 박힘");
            }
            Assert.IsFalse(InsideCover(WorldLayout.BearObservePoint, 0.4f));
            Assert.IsFalse(InsideBush(WorldLayout.PathSectionA, 0.4f));
            Assert.IsFalse(InsideBush(WorldLayout.PathSectionB, 0.4f));
        }

        [Test]
        public void The_duck_observation_spot_is_in_the_south_part_of_the_duck_zone_and_in_click_range_of_the_flock_home()
        {
            var spot = RunBot.Route.DuckObserveSpot;
            Assert.GreaterOrEqual(spot.z, RunBot.Route.DuckZoneSouthMinZ);
            Assert.LessOrEqual(spot.z, RunBot.Route.DuckZoneSouthMaxZ);
            Assert.GreaterOrEqual(spot.z, WorldLayout.DuckMinZ, "오리 지대 안");
            Assert.LessOrEqual(Vector3.Distance(spot, WorldLayout.DuckFlockHome), d.Tuning.clickDistance, "무리 중심이 클릭 거리 안");
            Assert.Greater(Vector3.Distance(spot, WorldLayout.DuckFlockHome), d.Tuning.species.First(s => s.id == "duck").vigilanceRadius, "감시 반경 밖");
        }

        // 상자 안 판정 (여유 margin). 가림 바위는 축 정렬, 수풀은 BushYaw만큼 돌아 있다.
        static bool InsideCover(Vector3 p, float margin)
        {
            var c = WorldLayout.ObserveCoverCenter; var s = WorldLayout.ObserveCoverScale;
            return Mathf.Abs(p.x - c.x) <= s.x * 0.5f + margin && Mathf.Abs(p.z - c.z) <= s.z * 0.5f + margin;
        }

        static bool InsideBush(Vector3 p, float margin)
        {
            var c = WorldLayout.BushCenter; var s = WorldLayout.BushScale;
            var local = Quaternion.Euler(0f, -WorldLayout.BushYaw, 0f) * new Vector3(p.x - c.x, 0f, p.z - c.z);
            return Mathf.Abs(local.x) <= s.x * 0.5f + margin && Mathf.Abs(local.z) <= s.z * 0.5f + margin;
        }
    }
}
