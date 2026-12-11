using UnityEngine;

namespace Slime
{
    /// <summary>감지 수학 (순수 함수). 시야각과 거리만 본다. 가림(레이캐스트)은 씬 쪽 연결이 판정한다.</summary>
    public static class Detection
    {
        /// <summary>origin에서 forward를 향한 시야각(전체 각도) 부채꼴 안에 target이 maxDistance 이내로 들어오는가. 높이는 무시한다.</summary>
        public static bool InCone(Vector3 origin, Vector3 forward, Vector3 target, float angleDegrees, float maxDistance)
        {
            Vector3 to = target - origin;
            to.y = 0f;
            forward.y = 0f;
            float dist = to.magnitude;
            if (dist > maxDistance) return false;
            if (dist < 1e-4f || forward.sqrMagnitude < 1e-8f) return true;
            return Vector3.Angle(forward, to) <= angleDegrees * 0.5f;
        }
    }

    /// <summary>적대 → 수색 전환 신호: 시야 밖이고 distance 이상 떨어진 채 seconds가 흘렀는가 (종별 해제 조건의 공통 임시 규칙). 기준값은 매 틱 데이터에서 받는다 (핫리로드 반영).</summary>
    public class HostileReleaseTracker
    {
        float held;

        public bool Tick(float dt, bool inSight, float currentDistance, float requiredDistance, float requiredSeconds)
        {
            if (inSight || currentDistance < requiredDistance) { held = 0f; return false; }
            held += dt;
            return held + 1e-4f >= requiredSeconds;
        }

        public void Reset() => held = 0f;
    }

    /// <summary>머리 위 표시 (02-핵심규칙.md 2-4). 평온 ~, 의심 ?, 경계 !, 적대 !! 빨강, 수색 ? 파랑.</summary>
    public static class MonsterIcons
    {
        public readonly struct Icon
        {
            public readonly string Text;
            public readonly Color Color;
            public Icon(string text, Color color) { Text = text; Color = color; }
        }

        public static Icon For(AlertStage stage)
        {
            switch (stage)
            {
                case AlertStage.Suspicious: return new Icon("?", new Color(1f, 0.9f, 0.3f));
                case AlertStage.Alert: return new Icon("!", new Color(1f, 0.6f, 0.15f));
                case AlertStage.Hostile: return new Icon("!!", new Color(1f, 0.15f, 0.1f));
                case AlertStage.Searching: return new Icon("?", new Color(0.3f, 0.5f, 1f));
                default: return new Icon("~", new Color(0.85f, 0.95f, 0.85f));
            }
        }
    }
}
