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

        /// <summary>무리에서 뺀다 (구독 해제). 파괴되는 몬스터는 반드시 부른다.</summary>
        public bool Remove(MonsterAI m)
        {
            int i = members.IndexOf(m);
            if (i < 0) return false;
            m.StageChanged -= OnStageChanged;
            members.RemoveAt(i);
            return true;
        }

        void OnStageChanged(MonsterAI source, AlertStage old, AlertStage now)
        {
            if (now != AlertStage.Hostile) return;
            if (!source.Species.sendsPropagation) return;
            // 전파 중 무리가 바뀌어도 안전하도록 인덱스로 돈다 (복사 없음). 뒤에서부터 돌면 제거에도 건너뛰지 않는다.
            for (int i = members.Count - 1; i >= 0; i--)
            {
                if (i >= members.Count) continue;
                var other = members[i];
                if (other == source) continue;
                if (inRange != null && !inRange(source, other)) continue;
                other.ReceivePropagation();
            }
        }
    }
}
