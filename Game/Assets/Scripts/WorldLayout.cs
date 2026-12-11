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

        public const float CameraYaw = 45f;
        public const float CameraPitch = 35f;
        public const float CameraOrthoSize = 11f;
        public const float CameraDistance = 30f;
        public const float CameraDamping = 0.3f;
    }
}
