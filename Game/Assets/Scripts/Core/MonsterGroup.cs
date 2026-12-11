using System;
using System.Collections.Generic;

namespace Slime
{
    /// <summary>
    /// 몬스터 무리. 적대가 된 개체가 전파 플래그가 있으면 나머지에게 신호를 보내고, 받는 쪽도 플래그가 있어야 적대가 된다.
    /// 전파 거리는 문서에 없어 호출하는 쪽의 inRange로 둔다 (기본은 무리 전체).
    /// </summary>
    public class MonsterGroup
    {
        readonly List<MonsterAI> members = new List<MonsterAI>();
        readonly Func<MonsterAI, MonsterAI, bool> inRange;

        public MonsterGroup(Func<MonsterAI, MonsterAI, bool> inRange = null) { this.inRange = inRange; }

        public IReadOnlyList<MonsterAI> Members => members;

        public void Add(MonsterAI m)
        {
            members.Add(m);
            m.StageChanged += OnStageChanged;
        }

        void OnStageChanged(MonsterAI source, AlertStage old, AlertStage now)
        {
            if (now != AlertStage.Hostile) return;
            if (!source.Species.sendsPropagation) return;
            foreach (var other in members.ToArray())
            {
                if (other == source) continue;
                if (inRange != null && !inRange(source, other)) continue;
                other.ReceivePropagation();
            }
        }
    }
}
