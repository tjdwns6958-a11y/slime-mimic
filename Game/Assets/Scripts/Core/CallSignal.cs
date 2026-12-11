namespace Slime
{
    /// <summary>스킬 사용 시도의 결과. 거부 사유가 HUD 안내 문구가 된다.</summary>
    public enum SkillResult { Used, NotMimicking, NoSkill, Locked, Cooldown, Active }

    /// <summary>
    /// 오리 스킬 울음 신호 (04c 4-7, 해금은 이해도 표의 "call_signal" 60%). 순수 C#.
    /// 사용 중 callSignalSeconds 동안 반경 callSignalRadius 안 오리의 의심도 증가분에 callSignalGainScale을 곱하고(효과는 Observation.GainDampened로 전달),
    /// 소음(species noiseSkills)이 사용 중 계속 붙는다. 재사용 대기는 사용한 순간부터 callSignalCooldown초 (임시).
    /// </summary>
    public class CallSignal
    {
        public const string SkillId = "call_signal";
        public const string FormId = "duck";
        readonly DataStore store;
        readonly UnderstandingStore understanding;

        public float Remaining { get; private set; }
        public float CooldownRemaining { get; private set; }
        public bool Active => Remaining > 0f;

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

        public CallSignal(DataStore store, UnderstandingStore understanding)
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
            Remaining = t.callSignalSeconds;
            CooldownRemaining = t.callSignalCooldown;
            return SkillResult.Used;
        }

        public void Tick(float dt)
        {
            if (Remaining > 0f) { Remaining -= dt; if (Remaining < 1e-4f) Remaining = 0f; }
            if (CooldownRemaining > 0f) { CooldownRemaining -= dt; if (CooldownRemaining < 1e-4f) CooldownRemaining = 0f; }
        }

        /// <summary>효과만 끝낸다 (해제). 재사용 대기는 그대로.</summary>
        public void Cancel() => Remaining = 0f;

        /// <summary>복귀: 효과와 재사용 대기를 모두 초기화.</summary>
        public void Reset() { Remaining = 0f; CooldownRemaining = 0f; }
    }
}
