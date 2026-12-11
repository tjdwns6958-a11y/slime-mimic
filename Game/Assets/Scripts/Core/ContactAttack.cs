namespace Slime
{
    /// <summary>
    /// 접촉 공격 타이머 (오리 적대, 04c 4-7). 순수 C#. 사거리 안이고 대기가 끝났으면 피해를 주고 interval 동안 대기한다.
    /// 사거리 밖에서도 대기는 흐른다 (떨어졌다 붙어서 연타할 수 없다).
    /// </summary>
    public class ContactAttack
    {
        float cooldown;

        /// <summary>이번 틱에 준 피해 (없으면 0).</summary>
        public float Tick(float dt, float distance, float range, float interval, float damage)
        {
            if (cooldown > 0f) cooldown -= dt;
            if (distance > range + 1e-4f || cooldown > 1e-4f) return 0f;
            cooldown = interval;
            return damage;
        }

        public void Reset() => cooldown = 0f;
    }
}
