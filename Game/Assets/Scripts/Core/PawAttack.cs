namespace Slime
{
    /// <summary>
    /// 곰 스킬 앞발 공격 (04c 4-7, 해금은 이해도 표의 "paw_attack" 10%). 순수 C#, CallSignal과 같은 구조.
    /// 사용한 순간부터 pawNoiseSeconds 동안 스킬 소음(species noiseSkills, 중간)이 붙고 pawCooldown초 뒤에 다시 쓸 수 있다.
    /// 피해는 가까운 부서지는 장애물에만 가고(없으면 허공 앞발, 소음만 난다), 대상 고르기는 씬 연결(PlayerActor)이 한다.
    /// </summary>
    public class PawAttack
    {
        public const string SkillId = "paw_attack";
        public const string FormId = "bear";
        readonly DataStore store;
        readonly UnderstandingStore understanding;

        public float NoiseRemaining { get; private set; }
        public float CooldownRemaining { get; private set; }
        /// <summary>소음이 나는 동안.</summary>
        public bool Active => NoiseRemaining > 0f;

        /// <summary>사용 중이면 스킬 소음, 아니면 없음.</summary>
        public NoiseLevel Noise
        {
            get
            {
                if (!Active) return NoiseLevel.None;
                var sp = store.Current.GetSpecies(FormId);
                return sp == null ? NoiseLevel.None : sp.SkillNoise(SkillId);
            }
        }

        public PawAttack(DataStore store, UnderstandingStore understanding)
        {
            this.store = store; this.understanding = understanding;
        }

        public SkillResult TryStart(string form)
        {
            if (form != FormId) return SkillResult.NoSkill;
            if (!understanding.IsUnlocked(FormId, SkillId)) return SkillResult.Locked;
            if (Active) return SkillResult.Active;
            if (CooldownRemaining > 0f) return SkillResult.Cooldown;
            var t = store.Current.Tuning;
            NoiseRemaining = t.pawNoiseSeconds;
            CooldownRemaining = t.pawCooldown;
            return SkillResult.Used;
        }

        public void Tick(float dt)
        {
            if (NoiseRemaining > 0f) { NoiseRemaining -= dt; if (NoiseRemaining < 1e-4f) NoiseRemaining = 0f; }
            if (CooldownRemaining > 0f) { CooldownRemaining -= dt; if (CooldownRemaining < 1e-4f) CooldownRemaining = 0f; }
        }

        /// <summary>소음만 끝낸다 (해제). 재사용 대기는 그대로.</summary>
        public void Cancel() => NoiseRemaining = 0f;

        /// <summary>복귀: 소음과 재사용 대기를 모두 초기화.</summary>
        public void Reset() { NoiseRemaining = 0f; CooldownRemaining = 0f; }
    }
}
