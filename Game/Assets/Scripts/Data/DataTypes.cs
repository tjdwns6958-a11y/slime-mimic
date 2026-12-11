using System;
using System.Collections.Generic;
using System.Linq;

namespace Slime
{
    /// <summary>형태 id 상수. 반응표의 슬라임 열을 가리킬 때 쓴다.</summary>
    public static class Forms
    {
        public const string Slime = "slime";
    }

    public enum NoiseLevel { None, Small, Medium, Large }

    // ---- reactions.json: 종x종 반응표 (04b 4-5) ----
    [Serializable]
    public class ReactionRow
    {
        public string observer;
        public int slime;
        public int[] values;
    }

    [Serializable]
    public class ReactionTable
    {
        public string[] forms;
        public ReactionRow[] rows;

        /// <summary>기본 경계도(0~4). 칸이 없거나 비어 있으면(-1) -1.</summary>
        public int GetLevel(string observer, string form)
        {
            if (rows == null) return -1;
            foreach (var r in rows)
            {
                if (r.observer != observer) continue;
                if (form == Forms.Slime) return r.slime;
                int i = forms == null ? -1 : Array.IndexOf(forms, form);
                return i >= 0 && r.values != null && i < r.values.Length ? r.values[i] : -1;
            }
            return -1;
        }

        /// <summary>AC-14와 칸 채움 검사. 오류 문장 목록을 돌려준다 (비면 정상).</summary>
        public List<string> Validate(IEnumerable<string> requiredObservers, IEnumerable<string> requiredForms)
        {
            var errors = new List<string>();
            if (rows == null || forms == null) { errors.Add("rows 또는 forms 가 없다"); return errors; }
            foreach (var o in requiredObservers)
            {
                var row = rows.FirstOrDefault(r => r.observer == o);
                if (row == null) { errors.Add("행 없음: " + o); continue; }
                if (row.values == null || row.values.Length != forms.Length) { errors.Add("values 길이 불일치: " + o); continue; }
                int maxMimic = -1;
                foreach (var f in requiredForms)
                {
                    int v = GetLevel(o, f);
                    if (v < 0) { errors.Add($"빈 칸: {o} x {f}"); continue; }
                    if (v > 3) errors.Add($"모방 칸은 0~3: {o} x {f} = {v}");
                    maxMimic = Math.Max(maxMimic, v);
                }
                if (row.slime < 0) errors.Add($"빈 칸: {o} x 슬라임");
                else
                {
                    if (row.slime > 4) errors.Add($"슬라임 칸은 4 이하: {o} = {row.slime}");
                    if (row.slime <= maxMimic) errors.Add($"슬라임 칸({row.slime})은 같은 행 모방 칸 최댓값({maxMimic})보다 커야 한다: {o}");
                }
            }
            return errors;
        }
    }

    // ---- multipliers.json: 값 -> 배율 ----
    [Serializable]
    public class MultiplierTable
    {
        public float[] levels;

        /// <summary>단계 값 -> 배율. 범위를 넘으면 가장 가까운 끝 단계를 쓴다.</summary>
        public float Get(int level)
        {
            int i = Math.Max(0, Math.Min(level, levels.Length - 1));
            return levels[i];
        }
    }

    // ---- noise.json ----
    [Serializable]
    public class NoiseTable
    {
        public float none, small, medium, large;
        public float radius;
        public float instantMinSeconds;

        public float ValueOf(NoiseLevel level)
        {
            switch (level)
            {
                case NoiseLevel.Small: return small;
                case NoiseLevel.Medium: return medium;
                case NoiseLevel.Large: return large;
                default: return none;
            }
        }

        public static NoiseLevel Parse(string s)
        {
            switch (s)
            {
                case "small": return NoiseLevel.Small;
                case "medium": return NoiseLevel.Medium;
                case "large": return NoiseLevel.Large;
                default: return NoiseLevel.None;
            }
        }
    }

    // ---- thresholds.json ----
    [Serializable]
    public class Thresholds
    {
        public float suspicious, alert, hostile;
        public float calmHoldSeconds, searchSeconds, searchStartSuspicion, naturalDecay;
        public float vigilanceBonus, loneBonus;
        public float sightNearDistance, sightFarDistance, sightNearValue, sightAngleDegrees;
        public float alertConfirmSeconds, releaseBlockedSightBonus, rediscoverBaseSeconds;
        public int witnessLevelBonus;
    }

    // ---- understanding.json ----
    [Serializable]
    public class UnderstandingEntry
    {
        public float percent;
        public string unlock;
    }

    [Serializable]
    public class UnderstandingTable
    {
        public string id;
        public UnderstandingEntry[] entries;

        public List<string> UnlockedAt(float percent)
        {
            var list = new List<string>();
            if (entries == null) return list;
            foreach (var e in entries) if (percent >= e.percent) list.Add(e.unlock);
            return list;
        }
    }

    [Serializable]
    public class UnderstandingFile
    {
        public UnderstandingTable[] tables;

        public UnderstandingTable Get(string id) => tables == null ? null : tables.FirstOrDefault(t => t.id == id);

        /// <summary>종의 표에서 해금 이름이 풀리는 이해도(%). 표나 항목이 없으면 -1.</summary>
        public float UnlockPercent(string tableId, string unlock)
        {
            var t = Get(tableId);
            if (t == null || t.entries == null) return -1f;
            foreach (var e in t.entries) if (e.unlock == unlock) return e.percent;
            return -1f;
        }
    }

    // ---- tuning.json: 수치 조정표와 종 데이터 (11-8 스키마) ----
    [Serializable]
    public class NoiseSkill
    {
        public string skillId;
        public string noise;
    }

    [Serializable]
    public class SpeciesData
    {
        public string id, shape;
        public float moveSpeed, patrolSpeed, vigilanceRadius, sightDistance, sightAngle;
        public bool sendsPropagation, receivesPropagation;
        public bool canMove, socialInfiltration, nocturnal, loneSuspicionWeight, unmimickable;
        public NoiseSkill[] noiseSkills;
        public string understandingTableId;
        public float calmHoldOverride, searchOverride;     // -1이면 thresholds.json 값
        public string moduleCalm, moduleSuspicious, moduleAlert, moduleHostile, moduleSearching;

        /// <summary>시야각(전체 각도). 종 값이 우선이고 0 이하면 thresholds 기본값.</summary>
        public float SightAngle(Thresholds t) => sightAngle > 0f ? sightAngle : t.sightAngleDegrees;
        /// <summary>시야 거리(m). 종 값이 우선이고 0 이하면 thresholds 기본값.</summary>
        public float SightRange(Thresholds t) => sightDistance > 0f ? sightDistance : t.sightFarDistance;
        /// <summary>스킬의 소음 등급 (noiseSkills에서 찾는다, 없으면 None).</summary>
        public NoiseLevel SkillNoise(string skillId)
        {
            if (noiseSkills != null)
                foreach (var n in noiseSkills) if (n.skillId == skillId) return NoiseTable.Parse(n.noise);
            return NoiseLevel.None;
        }
        public float CalmHold(Thresholds t) => calmHoldOverride >= 0f ? calmHoldOverride : t.calmHoldSeconds;
        public float SearchTime(Thresholds t) => searchOverride >= 0f ? searchOverride : t.searchSeconds;
    }

    [Serializable]
    public class Tuning
    {
        public float maxHealth, warnHealthRatio, forceReleaseHealthRatio;
        public float duckDamage, bearDamage, bearAttackInterval;
        public float releaseRadius, clickDistance, mimicRange, mimicStartSeconds, mimicUnlockPercent;
        public float observeSeconds, observeGain, observePerIndividualMax, observePerSpeciesMax, clickGain;
        public float slimeSpeed, obstacleHealth, pawDamage;
        // 3단계 (착수 값 2026-12-11, 임시)
        public float slimeRegenPerSecond, regenDelaySeconds, debugDamage, debugUnderstandingGain;
        public float sporeHealPerSecond, sporeHealSeconds, sporeSpeedMultiplier;
        public float transformSeconds, hostileReleaseDistance, hostileReleaseSeconds;
        // 4단계 오리 (착수 값 2026-12-11, 임시)
        public float callSignalSeconds, callSignalGainScale, callSignalRadius, callSignalCooldown;
        public float dialogueReadDistance, duckContactRange, duckAttackInterval;
        public float flockLeaderRadius, flockFollowMin, flockFollowMax;
        // 4단계 후속: 오리 행동 값을 코드에서 데이터로 옮김 (숫자는 그대로)
        public float duckPatrolSpeedScale, duckLeaderSpeedScale, duckSearchSpeedScale, duckAlertStopDistance, duckSearchRadius;
        public float duckPatrolPauseSeconds, duckWanderPauseMin, duckWanderPauseMax;
        // 5단계 곰과 장애물 (착수 값 2026-12-11, 임시)
        public float bearContactRange, pawRadius, pawNoiseSeconds, pawCooldown;
        public float bearPauseSeconds, bearAlertStopDistance, bearSearchRadius, bearSearchSpeedScale;
        public SpeciesData[] species;
    }
}
