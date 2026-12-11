using UnityEngine;

namespace Slime
{
    /// <summary>MonsterAI를 씬에 연결하는 얇은 MonoBehaviour. 감지 시스템이 Observed를 채우면 Update에서 Tick한다 (3단계 이후 연결).</summary>
    public class MonsterBrain : MonoBehaviour
    {
        public string speciesId = "duck";
        public Observation Observed;

        public MonsterAI AI { get; private set; }

        void Awake() => AI = new MonsterAI(speciesId, DataHotReload.Store);

        void Update() => AI.Tick(Time.deltaTime, Observed);
    }
}
