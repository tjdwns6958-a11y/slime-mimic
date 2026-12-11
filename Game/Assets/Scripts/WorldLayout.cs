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

        /// <summary>동굴 안인가. 동굴 안에서는 의심도가 쌓이지 않는다 (4-8 체크포인트 규칙).</summary>
        public static bool InCave(Vector3 p) => Mathf.Abs(p.x) < CaveHalfWidth && p.z > CaveZMin && p.z < CaveZMax;

        public const float CameraYaw = 45f;
        public const float CameraPitch = 35f;
        public const float CameraOrthoSize = 11f;
        public const float CameraDistance = 30f;
        public const float CameraDamping = 0.3f;
    }
}
