namespace Slime
{
    /// <summary>지금 할 일 단계 (한 판의 진행 순서).</summary>
    public enum ObjectiveStep { ObserveMushroom, MimicMushroom, CrossDucks, ObserveBear, MimicBear, BreakObstacle, ReachExit, Done }

    /// <summary>
    /// 목표 안내 (사용자 평가 "목표가 안 보임" 대응). 위치와 이해도, 형태만 보고 지금 할 일을 하나 고른다.
    /// 상태를 갖지 않는 순수 C#이며 규칙에는 영향이 없다. 표시는 GameHud가 한다.
    /// </summary>
    public static class ObjectiveGuide
    {
        /// <summary>단계를 가르는 z 경계. 씬 값은 WorldLayout에서 넘긴다.</summary>
        public struct Zones
        {
            public float duckZoneZ;      // 이 z를 넘으면 오리 지대
            public float bearZoneZ;      // 이 z를 넘으면 곰 영역
            public float obstacleZ;      // 장애물 중심 z (넘으면 출구 단계)
        }

        public static ObjectiveStep Compute(float playerZ, bool obstacleBroken, bool goalReached, GameSession s, Zones z)
        {
            if (goalReached) return ObjectiveStep.Done;
            if (obstacleBroken || playerZ > z.obstacleZ) return ObjectiveStep.ReachExit;
            string form = s.Machine.Form;
            if (playerZ >= z.bearZoneZ)
            {
                if (form == PawAttack.FormId) return ObjectiveStep.BreakObstacle;
                return s.Understanding.IsUnlocked("bear", "mimic") ? ObjectiveStep.MimicBear : ObjectiveStep.ObserveBear;
            }
            if (playerZ >= z.duckZoneZ || form != Forms.Slime) return ObjectiveStep.CrossDucks;
            return s.Understanding.IsUnlocked("mushroom", "mimic") ? ObjectiveStep.MimicMushroom : ObjectiveStep.ObserveMushroom;
        }

        /// <summary>단계 번호 (1부터, 전체 7단계). Done은 7.</summary>
        public static int Number(ObjectiveStep step) => (int)step + 1;
        public const int Total = 7;

        /// <summary>화면에 띄울 한 줄 (한국어).</summary>
        public static string Text(ObjectiveStep step)
        {
            switch (step)
            {
                case ObjectiveStep.ObserveMushroom: return "버섯을 지켜보거나 클릭해 이해도 10%를 모으자";
                case ObjectiveStep.MimicMushroom: return "버섯 곁(4m)에서 E를 눌러 버섯으로 변신하자";
                case ObjectiveStep.CrossDucks: return "오리 지대를 지나 노란 원판(곰 관찰 지점)까지 가자. 무리 곁은 안전하다";
                case ObjectiveStep.ObserveBear: return "노란 원판에서 곰을 지켜보거나 클릭해 이해도 10%를 모으자";
                case ObjectiveStep.MimicBear: return "곰 곁(4m)에서 E를 눌러 곰으로 변신하자";
                case ObjectiveStep.BreakObstacle: return "통나무 더미 앞에서 F(앞발)로 부수자";
                case ObjectiveStep.ReachExit: return "노란 기둥(숲 출구)으로 가자";
                default: return "숲을 빠져나왔다!";
            }
        }
    }
}
