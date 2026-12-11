using System.Collections.Generic;
using UnityEngine;

namespace Slime
{
    /// <summary>무리 리더 잇기 (4단계 착수 값): 리더가 적대·수색이 되면 가장 가까운 평온 오리가 잇는다. 평온이 없으면 그대로.</summary>
    public static class FlockLeader
    {
        public static int Succeed(int leader, IReadOnlyList<Vector3> positions, IReadOnlyList<AlertStage> stages)
        {
            if (leader < 0 || leader >= stages.Count) return leader;
            var st = stages[leader];
            if (st != AlertStage.Hostile && st != AlertStage.Searching) return leader;
            int best = leader;
            float bestD = float.MaxValue;
            for (int i = 0; i < stages.Count; i++)
            {
                if (i == leader || stages[i] != AlertStage.Calm) continue;
                float dist = (positions[i] - positions[leader]).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = i; }
            }
            return best;
        }
    }
}
