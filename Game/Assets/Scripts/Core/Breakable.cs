using System;

namespace Slime
{
    /// <summary>
    /// 부서지는 장애물의 체력 규칙 (04c 4-8, 순수 C#). 피해 1마다 체력이 깎이고 0이 되면 부서진다.
    /// 부서진 뒤의 피해는 무시하고, 되살리는 경로가 없다 (체크포인트 복귀에도 깬 길은 유지, 프로토타입 단순화).
    /// </summary>
    public class Breakable
    {
        public float Max { get; }
        public float Current { get; private set; }
        public bool Broken => Current <= 0f;

        /// <summary>부서진 순간 한 번.</summary>
        public event Action Broke;
        /// <summary>피해를 받았을 때 (부서진 뒤 무시된 피해는 제외).</summary>
        public event Action Hurt;

        public Breakable(float max) { Max = max; Current = max; }

        /// <summary>체력을 가득 채워 되살린다. 새 판 시작(6단계)에서만 부른다 (체크포인트 복귀에서는 부르지 않는다).</summary>
        public void Revive() { Current = Max; }

        /// <summary>피해를 준다. 받았으면 true (이미 부서졌거나 피해가 0 이하면 false).</summary>
        public bool Hit(float damage)
        {
            if (Broken || damage <= 0f) return false;
            Current = Math.Max(0f, Current - damage);
            Hurt?.Invoke();
            if (Broken) Broke?.Invoke();
            return true;
        }
    }
}
