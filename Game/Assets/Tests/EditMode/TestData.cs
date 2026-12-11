using System.IO;
using UnityEngine;

namespace Slime.Tests
{
    /// <summary>테스트 공용: 실제 데이터 파일(StreamingAssets/Data)을 읽어 기대값을 계산한다. 값을 하드코딩하지 않는다.</summary>
    public static class TestData
    {
        public static string DataDir => Path.Combine(Application.streamingAssetsPath, "Data");

        public static DataStore NewStore() => new DataStore(DataDir);

        /// <summary>시야·거리 요인 기본값(근거리)과 배율, 가산을 데이터로 계산한 초당 순증가.</summary>
        public static float ExpectedRate(GameData d, string observer, string form, float distance, bool vigilance, bool lone, float noise = 0f)
        {
            var t = d.Thresholds;
            float sight = distance <= t.sightNearDistance ? t.sightNearValue
                : distance >= t.sightFarDistance ? 0f
                : t.sightNearValue * (t.sightFarDistance - distance) / (t.sightFarDistance - t.sightNearDistance);
            float mult = d.Multipliers.Get(d.Reactions.GetLevel(observer, form));
            return (sight + noise) * mult + (vigilance ? t.vigilanceBonus : 0f) + (lone ? t.loneBonus : 0f) - t.naturalDecay;
        }

        public static Observation Near(string form, bool otherSameSpeciesInSight, float distance = 2f) => new Observation
        {
            PlayerForm = form, InSight = true, Distance = distance,
            Noise = NoiseLevel.None, OtherSameSpeciesInSight = otherSameSpeciesInSight, HostileReleaseMet = false,
        };

        /// <summary>고정 간격으로 시간을 흘린다 (결정적).</summary>
        public static void Run(MonsterAI m, Observation obs, float seconds, float dt = 0.01f)
        {
            int n = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++) m.Tick(dt, obs);
        }

        /// <summary>조건이 될 때까지 흘리고 걸린 시간을 돌려준다. 시간 안에 안 되면 -1.</summary>
        public static float RunUntil(MonsterAI m, Observation obs, System.Func<bool> done, float maxSeconds, float dt = 0.01f)
        {
            float t = 0f;
            while (t < maxSeconds)
            {
                if (done()) return t;
                m.Tick(dt, obs);
                t += dt;
            }
            return done() ? t : -1f;
        }
    }
}
