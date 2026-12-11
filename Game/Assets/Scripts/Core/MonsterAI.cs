using System;

namespace Slime
{
    /// <summary>경계 5단계 (02-핵심규칙.md 2-4).</summary>
    public enum AlertStage { Calm, Suspicious, Alert, Hostile, Searching }

    /// <summary>한 틱 동안 몬스터 한 마리가 본 플레이어의 정보. 감지 시스템(시야, 거리, 소음 판정)이 만들어 넘긴다.</summary>
    public struct Observation
    {
        /// <summary>플레이어의 현재 형태 id. 슬라임이면 Forms.Slime. 모방 시작 동작 중에도 슬라임이다.</summary>
        public string PlayerForm;
        /// <summary>플레이어가 이 몬스터의 시야 안에 있는가 (시야각과 가림 판정은 호출하는 쪽).</summary>
        public bool InSight;
        /// <summary>몬스터와 플레이어 사이 거리(m).</summary>
        public float Distance;
        /// <summary>플레이어가 지금 내고 있는 소음. 반경 판정은 이 클래스가 noise.json의 반경으로 한다.</summary>
        public NoiseLevel Noise;
        /// <summary>관찰자의 시야 안에 플레이어 외 같은 종이 있는가 (단독 가중 가산 판정용).</summary>
        public bool OtherSameSpeciesInSight;
        /// <summary>종별 적대 해제 조건(거리, 시간, 시야)을 충족했는가. 적대 → 수색 전환 신호.</summary>
        public bool HostileReleaseMet;
        /// <summary>울음 신호의 영향 아래인가 (4-7): 의심도 증가분(기본 요인 x 배율 + 가산)에 callSignalGainScale을 곱한다. 자연 감소는 그대로.</summary>
        public bool GainDampened;
    }

    /// <summary>
    /// 몬스터 한 마리의 경계 상태 머신과 의심도 (유니티 오브젝트에 의존하지 않는 순수 C#).
    /// 입력은 관찰 정보와 경과 시간, 출력은 의심도와 단계와 이벤트다. 모든 수치는 DataStore에서 읽는다.
    /// </summary>
    public class MonsterAI
    {
        const float Eps = 1e-4f;
        /// <summary>반응표 칸이 비어 있을 때 쓰는 기준값 (04b: 2 = 보통 의심).</summary>
        public const int DefaultLevel = 2;

        readonly DataStore store;
        float calmTimer, confirmTimer, searchElapsed;

        public string SpeciesId { get; }
        public AlertStage Stage { get; private set; } = AlertStage.Calm;
        public float Suspicion { get; private set; }
        /// <summary>해제를 직접 목격한 개체인가. 평온으로 돌아올 때까지 유지.</summary>
        public bool WitnessedRelease { get; private set; }
        /// <summary>수색 중 플레이어가 시야에 연속으로 노출된 시간.</summary>
        public float RediscoverExposure { get; private set; }

        /// <summary>(개체, 이전 단계, 새 단계)</summary>
        public event Action<MonsterAI, AlertStage, AlertStage> StageChanged;

        public MonsterAI(string speciesId, DataStore store)
        {
            this.store = store;
            SpeciesId = speciesId;
            if (Species == null) throw new ArgumentException("알 수 없는 종: " + speciesId);
        }

        SpeciesData cachedSpecies;
        int cachedVersion = -1;

        /// <summary>
        /// 종 데이터. 데이터 버전이 바뀔 때만 다시 찾는다 (호출마다 LINQ를 돌리지 않는다).
        /// 핫리로드로 종이 사라졌으면 마지막으로 찾은 데이터를 계속 쓴다.
        /// </summary>
        public SpeciesData Species
        {
            get
            {
                if (cachedSpecies == null || cachedVersion != store.Version)
                {
                    var s = store.Current.GetSpecies(SpeciesId);
                    if (s != null) cachedSpecies = s;
                    cachedVersion = store.Version;
                }
                return cachedSpecies;
            }
        }

        public void Tick(float dt, in Observation obs)
        {
            var d = store.Current;
            switch (Stage)
            {
                case AlertStage.Hostile:
                    Suspicion = d.Thresholds.hostile;
                    if (obs.HostileReleaseMet) SetStage(AlertStage.Searching);
                    break;
                case AlertStage.Searching:
                    TickSearching(dt, obs, d);
                    break;
                default:
                    float rate = NetRate(obs, d);
                    Suspicion = Clamp(Suspicion + rate * dt, 0f, d.Thresholds.hostile);
                    Evaluate(rate, dt, d);
                    break;
            }
        }

        /// <summary>의심도 증가 요인 슬롯. 평온·의심·경계 단계에서만 쌓이고 전이를 즉시 판정한다.</summary>
        public void AddSuspicion(float amount)
        {
            var d = store.Current;
            if (Stage == AlertStage.Hostile || Stage == AlertStage.Searching) return;
            Suspicion = Clamp(Suspicion + amount, 0f, d.Thresholds.hostile);
            Evaluate(0f, 0f, d);
        }

        /// <summary>
        /// 모방 해제를 이 개체가 겪는 처리 (2-3). 해제 반경 안에서 시야가 닿으면 목격자가 되어 적대, 시야가 막혔으면 의심도 가산, 밖이면 무영향.
        /// 호출은 SlimeStateMachine.Release 한곳에서만 한다.
        /// </summary>
        public void OnMimicReleased(float distance, bool hasSight)
        {
            var d = store.Current;
            if (distance > d.Tuning.releaseRadius) return;
            bool building = Stage == AlertStage.Calm || Stage == AlertStage.Suspicious || Stage == AlertStage.Alert;
            if (hasSight)
            {
                WitnessedRelease = true;
                if (building) SetStage(AlertStage.Hostile);   // 수색 중에는 단계 전이가 없다. 표시만 남긴다
            }
            else if (building)
            {
                AddSuspicion(d.Thresholds.releaseBlockedSightBonus);
            }
        }

        /// <summary>체크포인트 복귀 때: 의심도와 단계를 모두 처음으로 (목격 표시와 타이머 포함).</summary>
        public void ResetToCalm()
        {
            calmTimer = confirmTimer = searchElapsed = 0f;
            RediscoverExposure = 0f;
            WitnessedRelease = false;
            Suspicion = 0f;
            SetStage(AlertStage.Calm);
            Suspicion = 0f;
        }

        /// <summary>적대 동료의 전파 신호를 받는다. 전파 플래그가 없는 종은 받지 않는다.</summary>
        public void ReceivePropagation()
        {
            if (!Species.receivesPropagation) return;
            if (Stage == AlertStage.Hostile) return;
            SetStage(AlertStage.Hostile);
        }

        // ---- 내부 ----
        void TickSearching(float dt, in Observation obs, GameData d)
        {
            var t = d.Thresholds;
            Suspicion = Math.Max(0f, Suspicion - t.naturalDecay * dt);
            searchElapsed += dt;
            RediscoverExposure = obs.InSight ? RediscoverExposure + dt : 0f;

            int level = d.Reactions.GetLevel(SpeciesId, obs.PlayerForm);
            if (level < 0) level = DefaultLevel;
            if (WitnessedRelease) level += t.witnessLevelBonus;
            float need = t.rediscoverBaseSeconds / d.Multipliers.Get(level);

            if (RediscoverExposure + Eps >= need) SetStage(AlertStage.Hostile);
            else if (searchElapsed + Eps >= Species.SearchTime(t)) SetStage(AlertStage.Calm);
        }

        /// <summary>초당 순증가 = 기본 요인 x 배율 + 가산 - 자연 감소 (2-4).</summary>
        float NetRate(in Observation obs, GameData d)
        {
            var t = d.Thresholds;
            var sp = Species;
            float baseFactor = 0f;
            if (obs.InSight) baseFactor += SightFactor(obs.Distance, t);
            // 소음은 시야와 무관하다 (의도, 02-핵심규칙 2-4): InSight가 거짓이어도 소음 반경 안이면 기본 요인에 더해진다 (S3, 울음 신호).
            if (obs.Noise != NoiseLevel.None && obs.Distance <= d.Noise.radius) baseFactor += d.Noise.ValueOf(obs.Noise);

            int level = d.Reactions.GetLevel(SpeciesId, obs.PlayerForm);
            if (level < 0) level = DefaultLevel;
            bool sameSpeciesForm = obs.PlayerForm == SpeciesId;

            float bonus = 0f;
            // 감시 반경 가산: 시야와 무관. 반응표 값이 0인 같은 종 형태는 면제
            if (sp.vigilanceRadius > 0f && obs.Distance <= sp.vigilanceRadius && !(level == 0 && sameSpeciesForm)) bonus += t.vigilanceBonus;
            // 단독 가중 가산: 같은 종 형태이고 시야 안에 플레이어 외 같은 종이 없을 때
            if (sp.loneSuspicionWeight && sameSpeciesForm && obs.InSight && !obs.OtherSameSpeciesInSight) bonus += t.loneBonus;

            float gain = baseFactor * d.Multipliers.Get(level) + bonus;
            if (obs.GainDampened) gain *= d.Tuning.callSignalGainScale;
            return gain - t.naturalDecay;
        }

        static float SightFactor(float distance, Thresholds t)
        {
            if (distance <= t.sightNearDistance) return t.sightNearValue;
            if (distance >= t.sightFarDistance) return 0f;
            return t.sightNearValue * (t.sightFarDistance - distance) / (t.sightFarDistance - t.sightNearDistance);
        }

        /// <summary>평온·의심·경계의 전이를 판정한다. dt는 타이머용(0이면 타이머를 건드리지 않는다).</summary>
        void Evaluate(float rate, float dt, GameData d)
        {
            var t = d.Thresholds;
            for (int guard = 0; guard < 8; guard++)
            {
                switch (Stage)
                {
                    case AlertStage.Calm:
                        if (Suspicion >= t.suspicious) { SetStage(AlertStage.Suspicious); continue; }
                        return;
                    case AlertStage.Suspicious:
                        if (Suspicion >= t.alert) { SetStage(AlertStage.Alert); continue; }
                        if (Suspicion < t.suspicious)
                        {
                            calmTimer += dt;
                            if (calmTimer + Eps >= Species.CalmHold(t)) SetStage(AlertStage.Calm);
                        }
                        else calmTimer = 0f;
                        return;
                    case AlertStage.Alert:
                        if (Suspicion >= t.hostile) { SetStage(AlertStage.Hostile); continue; }
                        // 접근해 확인했는데 이상 없음: 의심도가 오르지 않는 채 확인 시간이 지나고 60 미만
                        confirmTimer = rate > 0f ? 0f : confirmTimer + dt;
                        if (Suspicion < t.alert && confirmTimer + Eps >= t.alertConfirmSeconds) SetStage(AlertStage.Suspicious);
                        return;
                    default:
                        return;
                }
            }
        }

        void SetStage(AlertStage next)
        {
            var t = store.Current.Thresholds;
            var old = Stage;
            if (old == next) return;
            Stage = next;
            calmTimer = 0f;
            confirmTimer = 0f;
            switch (next)
            {
                case AlertStage.Calm:
                    WitnessedRelease = false;
                    RediscoverExposure = 0f;
                    searchElapsed = 0f;
                    break;
                case AlertStage.Hostile:
                    Suspicion = t.hostile;
                    RediscoverExposure = 0f;
                    break;
                case AlertStage.Searching:
                    Suspicion = t.searchStartSuspicion;
                    RediscoverExposure = 0f;
                    searchElapsed = 0f;
                    break;
            }
            StageChanged?.Invoke(this, old, next);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
