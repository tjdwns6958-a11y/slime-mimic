namespace Slime
{
    /// <summary>
    /// 버섯 스킬 포자 회복 (04c 4-7). 초당 sporeHealPerSecond를 sporeHealSeconds 동안 회복하고, 사용 중 이동 속도는 sporeSpeedMultiplier배.
    /// 소음은 species noiseSkills의 spore_heal 값(지금은 없음). 순수 C#. 해금은 이해도 표의 "spore_heal" 항목.
    /// </summary>
    public class SporeHeal
    {
        public const string SkillId = "spore_heal";   // 스킬 데이터(understanding.json, 종 데이터 noiseSkills)의 skillId용
        public const string FormId = "mushroom";   // 종 데이터 species.id용 (이 스킬을 쓰는 형태)
        readonly DataStore store;
        readonly UnderstandingStore understanding;
        readonly PlayerHealth health;
        float remaining;

        public bool Active => remaining > 0f;
        public float Remaining => remaining;
        public float SpeedMultiplier => Active ? store.Current.Tuning.sporeSpeedMultiplier : 1f;

        /// <summary>사용 중이면 스킬 소음(species noiseSkills의 spore_heal, 지금 데이터는 없음), 아니면 없음.</summary>
        public NoiseLevel Noise
        {
            get
            {
                if (!Active) return NoiseLevel.None;
                var sp = store.Current.GetSpecies(FormId);
                return sp == null ? NoiseLevel.None : sp.SkillNoise(SkillId);
            }
        }

        public SporeHeal(DataStore store, UnderstandingStore understanding, PlayerHealth health)
        {
            this.store = store; this.understanding = understanding; this.health = health;
        }

        /// <summary>버섯 형태이고 스킬이 해금됐고 사용 중이 아닐 때만 시작한다. 거부 사유를 돌려준다 (NoSkill: 버섯 형태가 아님, Locked: 해금 전, Active: 사용 중).</summary>
        public SkillResult TryStart(string form)
        {
            if (form != FormId) return SkillResult.NoSkill;
            if (!understanding.IsUnlocked(FormId, SkillId)) return SkillResult.Locked;
            if (Active) return SkillResult.Active;
            remaining = store.Current.Tuning.sporeHealSeconds;
            return SkillResult.Used;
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
