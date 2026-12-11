using UnityEngine;

namespace Slime
{
    /// <summary>1단계 착수 값 (docs/기획/05-개발방식.md). 씬 생성 스크립트와 런타임이 함께 쓴다.</summary>
    public static class WorldLayout
    {
        public const float ZoneSize = 20f;
        public static readonly float[] ZoneCenterZ = { 0f, 26f, 52f, 78f };

        public const float CaveZMin = 2f;
        public const float CaveZMax = 8f;
        public const float CaveHalfWidth = 3f;
        public const float CaveWallHeight = 2.5f;
        public const float CaveEntranceWidth = 2f;

        public static readonly Vector3 Checkpoint = new Vector3(0f, 0f, 5f);

        /// <summary>구역 2 버섯 두 마리 시작 위치 (동굴 입구 z=8에서 약 10m, z 18~20, 4-8).</summary>
        public static readonly Vector3[] MushroomSpawns = { new Vector3(-2.5f, 0f, 18f), new Vector3(2.5f, 0f, 20f) };
        /// <summary>몬스터가 돌아다니는 범위: 구역 2 안, 동굴 쪽으로는 들어오지 않는다 (4-8: 몬스터는 동굴에 못 들어온다).</summary>
        public const float MonsterMinZ = 13f, MonsterMaxZ = 35f, MonsterHalfX = 9f;

        // ---- 4단계 오리 (구역 3, 중심 (0,0,52), 구현 중 정한 값은 05-개발방식.md 4단계 착수 값에 기록) ----
        /// <summary>호수 앞 무리 3마리 시작 위치 (서쪽, 서로 6m 안). 첫 마리가 리더.</summary>
        public static readonly Vector3[] DuckFlockSpawns = { new Vector3(-6.5f, 0f, 52f), new Vector3(-5f, 0f, 50.3f), new Vector3(-5f, 0f, 53.7f) };
        /// <summary>리더가 배회하는 중심 (호수 앞).</summary>
        public static readonly Vector3 DuckFlockHome = new Vector3(-5.5f, 0f, 52f);
        /// <summary>구역 3 끝에서 무리를 떠나 순찰하는 오리 1마리의 왕복 양끝 (z 방향 짧은 직선).</summary>
        public static readonly Vector3 DuckPatrolA = new Vector3(1.2f, 0f, 60.5f), DuckPatrolB = new Vector3(1.2f, 0f, 58f);
        /// <summary>길목(x=0 근처 직선)의 B 구간(무리 안, 안전)과 A 구간(무리 시야가 수풀에 막힘, 순찰 오리만 봄).</summary>
        public static readonly Vector3 PathSectionB = new Vector3(-1.5f, 0f, 52f), PathSectionA = new Vector3(0f, 0f, 56.5f);
        /// <summary>A 구간 쪽 무리 시야를 막는 수풀 (낮은 상자, 높이 1.2m, 길쭉한 쪽이 (1,-1) 방향).</summary>
        public static readonly Vector3 BushCenter = new Vector3(-2.5f, 0.6f, 54.6f);
        public static readonly Vector3 BushScale = new Vector3(5f, 1.2f, 0.8f);
        public const float BushYaw = 45f;
        /// <summary>호수 (표시만, 충돌 없음).</summary>
        public static readonly Vector3 LakeCenter = new Vector3(-8.8f, 0.025f, 52f), LakeScale = new Vector3(2.4f, 0.05f, 10f);
        /// <summary>오리가 돌아다니는 범위: 구역 3 안 (호수 쪽 x -7.5까지, 동굴·곰 쪽 경계 안쪽).</summary>
        public const float DuckMinX = -7.5f, DuckMaxX = 9f, DuckMinZ = 43f, DuckMaxZ = 61f;

        // ---- 5단계 곰 영역 (구역 4, 중심 (0,0,78), 구현 중 정한 값은 05-개발방식.md 5단계 착수 값에 기록) ----
        /// <summary>곰 순찰 왕복 양끝 (z=71 직선, x -5~5).</summary>
        public static readonly Vector3 BearPatrolA = new Vector3(-5f, 0f, 71f), BearPatrolB = new Vector3(5f, 0f, 71f);
        /// <summary>곰의 앞마당 (영역성: 순찰도 추격도 이 안에서만).</summary>
        public const float BearMinX = -9.5f, BearMaxX = 9.5f, BearMinZ = 64f, BearMaxZ = 75f;
        /// <summary>부서지는 장애물(통나무 더미)과 양옆 바위 벽. 벽은 |x| 2~20이라 장애물(폭 4m)을 부숴야만 길이 열린다.</summary>
        public static readonly Vector3 ObstacleCenter = new Vector3(0f, 0f, 76f);
        public static readonly Vector3 ObstacleSize = new Vector3(4f, 0.8f, 1.2f);
        public const float WallInnerX = 2f, WallOuterX = 20f, WallHeight = 2.5f, WallDepth = 1.2f;
        /// <summary>곰 안전 관찰 지점 (곰 순찰 전 구간에서 8.5m 이상 10m 이하라 곰의 감시 반경 밖이고 클릭 범위 안, 4초 연속 관찰이 닿는다).</summary>
        public static readonly Vector3 BearObservePoint = new Vector3(0f, 0f, 62.5f);
        /// <summary>안전 관찰 지점 남쪽의 낮은 바위: 순찰 오리(z 58~60.5)의 시야를 가린다.</summary>
        public static readonly Vector3 ObserveCoverCenter = new Vector3(0f, 0.6f, 61.4f), ObserveCoverScale = new Vector3(6f, 1.2f, 0.8f);
        /// <summary>프로토타입 종료 지점: 장애물 너머 15m. 이 z 이상에 닿으면 한 판이 끝난다.</summary>
        public const float GoalZ = 91f;

        /// <summary>목표 안내 단계 경계 (오리 지대 시작 전 38, 곰 관찰 지점 앞 60, 장애물 중심).</summary>
        public static ObjectiveGuide.Zones ObjectiveZones => new ObjectiveGuide.Zones { duckZoneZ = 38f, bearZoneZ = 60f, obstacleZ = ObstacleCenter.z };

        /// <summary>목표 안내 화살표가 가리킬 위치. 곰은 순찰선 가운데를 가리킨다.</summary>
        public static Vector3 ObjectiveTarget(ObjectiveStep step)
        {
            switch (step)
            {
                case ObjectiveStep.ObserveMushroom:
                case ObjectiveStep.MimicMushroom: return new Vector3(0f, 0f, 19f);
                case ObjectiveStep.CrossDucks:
                case ObjectiveStep.ObserveBear: return BearObservePoint;
                case ObjectiveStep.MimicBear: return new Vector3(0f, 0f, 71f);
                case ObjectiveStep.BreakObstacle: return ObstacleCenter;
                default: return new Vector3(0f, 0f, GoalZ);
            }
        }

        /// <summary>동굴 안인가. 동굴 안에서는 의심도가 쌓이지 않는다 (4-8 체크포인트 규칙).</summary>
        public static bool InCave(Vector3 p) => Mathf.Abs(p.x) < CaveHalfWidth && p.z > CaveZMin && p.z < CaveZMax;

        public const float CameraYaw = 45f;
        public const float CameraPitch = 35f;
        public const float CameraOrthoSize = 11f;
        public const float CameraDistance = 30f;
        public const float CameraDamping = 0.3f;
    }
}
