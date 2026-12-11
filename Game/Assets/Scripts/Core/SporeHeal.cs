namespace Slime
{
    /// <summary>
    /// 버섯 스킬 포자 회복 (04c 4-7). 초당 sporeHealPerSecond를 sporeHealSeconds 동안 회복하고, 사용 중 이동 속도는 sporeSpeedMultiplier배.
    /// 소음 없음. 순수 C#. 해금은 이해도 표의 "spore_heal" 항목.
    /// </summary>
    public class SporeHeal
    {
        const string SkillId = "spore_heal";
        readonly DataStore store;
        readonly UnderstandingStore understanding;
        readonly PlayerHealth health;
        float remaining;

        public bool Active => remaining > 0f;
        public float Remaining => remaining;
        public float SpeedMultiplier => Active ? store.Current.Tuning.sporeSpeedMultiplier : 1f;

        public SporeHeal(DataStore store, UnderstandingStore understanding, PlayerHealth health)
        {
            this.store = store; this.understanding = understanding; this.health = health;
        }

        /// <summary>버섯 형태이고 스킬이 해금됐고 사용 중이 아닐 때만 시작한다.</summary>
        public bool TryStart(string form)
        {
            if (Active || form != "mushroom") return false;
            if (!understanding.IsUnlocked("mushroom", SkillId)) return false;
            remaining = store.Current.Tuning.sporeHealSeconds;
            return true;
        }

        public void Tick(float dt)
        {
            if (!Active) return;
            var t = store.Current.Tuning;
            float step = dt < remaining ? dt : remaining;
            health.Heal(t.sporeHealPerSecond * step);
            remaining -= dt;
            if (remaining < 1e-4f) remaining = 0f;
        }

        public void Cancel() => remaining = 0f;
    }
}
