using System;

namespace Slime
{
    /// <summary>
    /// 플레이어 체력 (02-핵심규칙.md 2-3). 순수 C#. 슬라임 상태에서만 자연 회복(피격 후 지연), 50% 미만 경고, 0이면 Died.
    /// 30% 미만 강제 해제는 GameSession이 판정한다 (해제는 목격자 처리와 함께 한곳에서).
    /// </summary>
    public class PlayerHealth
    {
        const float NoDamage = 1e6f;
        const float Eps = 1e-3f;   // 비율 경계(정확히 30%, 50%)에서 부동소수 오차로 판정이 뒤집히지 않게
        readonly DataStore store;
        float sinceDamage = NoDamage;

        public float Current { get; private set; }
        public float Max => store.Current.Tuning.maxHealth;
        public float Ratio => Max <= 0f ? 0f : Current / Max;
        public bool IsWarning => Current + Eps < Max * store.Current.Tuning.warnHealthRatio;
        /// <summary>0(경고 없음)~1(체력 0). 경고 시작 비율에서 0이고 낮을수록 커진다. 붉은 비네팅 세기.</summary>
        public float WarningIntensity
        {
            get
            {
                float warn = store.Current.Tuning.warnHealthRatio;
                return IsWarning ? Math.Min(1f, (warn - Ratio) / warn) : 0f;
            }
        }
        public bool BelowForceRelease => Current + Eps < Max * store.Current.Tuning.forceReleaseHealthRatio;

        /// <summary>체력이 0이 되는 순간.</summary>
        public event Action Died;

        public PlayerHealth(DataStore store)
        {
            this.store = store;
            Current = Max;
        }

        public void Damage(float amount)
        {
            if (amount <= 0f) return;
            Current = Math.Max(0f, Current - amount);
            sinceDamage = 0f;
            if (Current <= 0f) Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (amount > 0f) Current = Math.Min(Max, Current + amount);
        }

        /// <summary>슬라임 상태일 때만 자연 회복. 마지막 피격 후 regenDelaySeconds가 지나야 시작한다.</summary>
        public void Tick(float dt, bool slimeForm)
        {
            var t = store.Current.Tuning;
            sinceDamage += dt;
            if (!slimeForm || Current <= 0f) return;
            float regenTime = Math.Min(dt, sinceDamage - t.regenDelaySeconds);   // 지연이 끝난 뒤의 시간만
            if (regenTime > 0f) Heal(t.slimeRegenPerSecond * regenTime);
        }

        public void RestoreFull()
        {
            Current = Max;
            sinceDamage = NoDamage;
        }
    }
}
