using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Slime
{
    /// <summary>수치 데이터 여섯 파일(StreamingAssets/Data)을 읽은 결과. 원본은 JSON이다 (05절 2단계).</summary>
    public partial class GameData
    {
        public static readonly string[] FileNames = { "reactions", "multipliers", "noise", "thresholds", "understanding", "tuning" };

        public ReactionTable Reactions;
        public MultiplierTable Multipliers;
        public NoiseTable Noise;
        public Thresholds Thresholds;
        public UnderstandingFile Understanding;
        public Tuning Tuning;

        public SpeciesData GetSpecies(string id) => Tuning?.species?.FirstOrDefault(s => s.id == id);

        /// <summary>폴더에서 여섯 파일을 읽는다. 하나라도 없거나 깨져 있으면 파일 이름이 든 예외.</summary>
        public static GameData Load(string dir, Func<string, Type, object> parse)
        {
            var d = new GameData
            {
                Reactions = Read<ReactionTable>(dir, parse, "reactions", null),
                Multipliers = Read<MultiplierTable>(dir, parse, "multipliers", null),
                Noise = Read<NoiseTable>(dir, parse, "noise", typeof(NoiseTable)),
                Thresholds = Read<Thresholds>(dir, parse, "thresholds", typeof(Thresholds)),
                Understanding = Read<UnderstandingFile>(dir, parse, "understanding", null),
                Tuning = Read<Tuning>(dir, parse, "tuning", typeof(Tuning), typeof(SpeciesData)),
            };
            d.Validate();
            return d;
        }

        public static readonly string[] RequiredSpecies = { "mushroom", "duck", "bear" };

        /// <summary>핵심 값을 검사한다. 위반하면 InvalidDataException (핫리로드는 이전 값을 유지한다).</summary>
        void Validate()
        {
            Require(Reactions != null && Reactions.rows != null && Reactions.forms != null, "reactions", "rows/forms 가 비어 있다");
            Require(Multipliers != null && Multipliers.levels != null && Multipliers.levels.Length >= 6, "multipliers", "levels 는 0~5 여섯 개 이상이어야 한다");
            for (int i = 0; i < Multipliers.levels.Length; i++)
            {
                Require(Multipliers.levels[i] > 0f, "multipliers", "levels[" + i + "] 는 0보다 커야 한다");
                Require(i == 0 || Multipliers.levels[i] > Multipliers.levels[i - 1], "multipliers", "levels 는 오름차순이어야 한다");
            }
            Require(Understanding != null && Understanding.tables != null, "understanding", "tables 가 비어 있다");
            Require(Noise != null, "noise", "비어 있다");
            Require(Noise.none >= 0f && Noise.none <= Noise.small && Noise.small <= Noise.medium && Noise.medium <= Noise.large, "noise", "소음 등급은 none<=small<=medium<=large 여야 한다");
            Require(Noise.radius > 0f && Noise.instantMinSeconds > 0f, "noise", "radius, instantMinSeconds 는 양수여야 한다");
            Require(Thresholds != null, "thresholds", "비어 있다");
            var t = Thresholds;
            Require(t.suspicious > 0f && t.suspicious < t.alert && t.alert < t.hostile, "thresholds", "suspicious < alert < hostile 이어야 한다");
            Require(t.hostile == 100f, "thresholds", "hostile 은 100이어야 한다");
            Require(t.calmHoldSeconds > 0f && t.searchSeconds > 0f && t.alertConfirmSeconds > 0f && t.rediscoverBaseSeconds > 0f, "thresholds", "시간값은 양수여야 한다");
            Require(t.sightNearDistance > 0f && t.sightNearDistance < t.sightFarDistance, "thresholds", "sightNearDistance < sightFarDistance 여야 한다");
            Require(t.searchStartSuspicion >= 0f && t.searchStartSuspicion <= t.hostile, "thresholds", "searchStartSuspicion 은 0~100");
            Require(t.naturalDecay >= 0f && t.witnessLevelBonus >= 0, "thresholds", "naturalDecay, witnessLevelBonus 는 0 이상");
            Require(Tuning != null && Tuning.species != null && Tuning.species.Length > 0, "tuning", "species 가 비어 있다");
            Require(Tuning.releaseRadius > 0f && Tuning.mimicStartSeconds > 0f && Tuning.mimicRange > 0f && Tuning.maxHealth > 0f, "tuning", "releaseRadius, mimicStartSeconds, mimicRange, maxHealth 는 양수여야 한다");
            Require(Tuning.forceReleaseHealthRatio > 0f && Tuning.forceReleaseHealthRatio < Tuning.warnHealthRatio && Tuning.warnHealthRatio <= 1f, "tuning", "0 < forceReleaseHealthRatio < warnHealthRatio <= 1 이어야 한다");
            Require(Tuning.slimeRegenPerSecond >= 0f && Tuning.regenDelaySeconds >= 0f && Tuning.debugDamage > 0f && Tuning.debugUnderstandingGain > 0f, "tuning", "slimeRegenPerSecond, regenDelaySeconds 는 0 이상, debugDamage, debugUnderstandingGain 은 양수여야 한다");
            Require(Tuning.sporeHealPerSecond > 0f && Tuning.sporeHealSeconds > 0f && Tuning.sporeSpeedMultiplier >= 0f && Tuning.sporeSpeedMultiplier <= 1f, "tuning", "sporeHealPerSecond, sporeHealSeconds 는 양수, sporeSpeedMultiplier 는 0~1 이어야 한다");
            Require(Tuning.transformSeconds >= 0.5f && Tuning.transformSeconds <= 1f, "tuning", "transformSeconds 는 0.5~1초 (착수 값)");
            Require(Tuning.hostileReleaseDistance > 0f && Tuning.hostileReleaseSeconds > 0f, "tuning", "hostileReleaseDistance, hostileReleaseSeconds 는 양수여야 한다");
            Require(Tuning.callSignalSeconds > 0f && Tuning.callSignalCooldown >= 0f && Tuning.callSignalRadius > 0f && Tuning.callSignalGainScale >= 0f && Tuning.callSignalGainScale <= 1f, "tuning", "callSignalSeconds, callSignalRadius 는 양수, callSignalCooldown 은 0 이상, callSignalGainScale 은 0~1 이어야 한다");
            Require(Tuning.dialogueReadDistance > 0f && Tuning.duckContactRange > 0f && Tuning.duckAttackInterval > 0f, "tuning", "dialogueReadDistance, duckContactRange, duckAttackInterval 은 양수여야 한다");
            Require(Tuning.flockLeaderRadius > 0f && Tuning.flockFollowMin > 0f && Tuning.flockFollowMin < Tuning.flockFollowMax, "tuning", "flockLeaderRadius 는 양수, 0 < flockFollowMin < flockFollowMax 여야 한다");
            Require(Tuning.duckPatrolSpeedScale > 0f && Tuning.duckLeaderSpeedScale > 0f && Tuning.duckSearchSpeedScale > 0f && Tuning.duckAlertStopDistance > 0f && Tuning.duckSearchRadius > 0f && Tuning.duckPatrolPauseSeconds >= 0f, "tuning", "오리 행동 값(duckPatrolSpeedScale, duckLeaderSpeedScale, duckSearchSpeedScale, duckAlertStopDistance, duckSearchRadius)은 양수, duckPatrolPauseSeconds 는 0 이상이어야 한다");
            Require(Tuning.duckWanderPauseMin >= 0f && Tuning.duckWanderPauseMin <= Tuning.duckWanderPauseMax, "tuning", "0 <= duckWanderPauseMin <= duckWanderPauseMax 여야 한다");
            Require(Tuning.bearContactRange > 0f && Tuning.pawRadius > 0f && Tuning.pawNoiseSeconds > 0f && Tuning.pawCooldown >= 0f, "tuning", "bearContactRange, pawRadius, pawNoiseSeconds 는 양수, pawCooldown 은 0 이상이어야 한다");
            Require(Tuning.bearPauseSeconds >= 0f && Tuning.bearAlertStopDistance > Tuning.bearContactRange && Tuning.bearSearchRadius > 0f && Tuning.bearSearchSpeedScale > 0f, "tuning", "bearPauseSeconds 는 0 이상, bearAlertStopDistance 는 bearContactRange 보다 커야 하고, bearSearchRadius, bearSearchSpeedScale 은 양수여야 한다");
            Require(Tuning.bearDamage > 0f && Tuning.bearAttackInterval > 0f && Tuning.obstacleHealth > 0f && Tuning.pawDamage > 0f, "tuning", "bearDamage, bearAttackInterval, obstacleHealth, pawDamage 는 양수여야 한다");
            var ids = new HashSet<string>();
            foreach (var sp in Tuning.species)
            {
                Require(!string.IsNullOrEmpty(sp.id) && ids.Add(sp.id), "tuning", "종 id 가 비었거나 중복이다: " + sp.id);
                Require(Understanding.Get(sp.understandingTableId) != null, "tuning", "종 '" + sp.id + "' 의 understandingTableId '" + sp.understandingTableId + "' 가 understanding.json 에 없다");
                Require(sp.sightAngle > 0f && sp.sightDistance > 0f && sp.vigilanceRadius >= 0f && sp.calmHoldOverride >= -1f && sp.searchOverride >= -1f, "tuning", "종 '" + sp.id + "' 의 수치 범위 오류");
            }
            foreach (var id in RequiredSpecies)
            {
                Require(ids.Contains(id), "tuning", "필수 종이 없다: " + id);
                Require(Reactions.rows.Any(r => r.observer == id), "reactions", "필수 종의 반응표 행이 없다: " + id);
            }
        }

        static void Require(bool ok, string file, string message)
        {
            if (!ok) throw new InvalidDataException(file + ".json: " + message);
        }
        /// <summary>keyTypes의 공개 필드 이름이 JSON 텍스트에 모두 있어야 한다 (키 오타로 값이 0이 되는 것을 막는다).</summary>
        static T Read<T>(string dir, Func<string, Type, object> parse, string name, params Type[] keyTypes)
        {
            string path = Path.Combine(dir, name + ".json");
            try
            {
                string text = File.ReadAllText(path);
                if (keyTypes != null && keyTypes.Length > 0 && keyTypes[0] != null)
                {
                    foreach (var kt in keyTypes)
                        foreach (var f in kt.GetFields(BindingFlags.Public | BindingFlags.Instance))
                            if (!text.Contains("\"" + f.Name + "\"")) throw new InvalidDataException("필수 키 없음: " + f.Name);
                }
                return (T)parse(text, typeof(T));
            }
            catch (Exception e)
            {
                throw new InvalidDataException(name + ".json: " + e.Message, e);
            }
        }
    }

    /// <summary>
    /// 현재 데이터를 들고 있고, 0.5초마다 파일 수정 시각을 확인해 바뀌면 다음 프레임에 다시 읽는다 (핫리로드).
    /// 읽기에 실패하면 이전 값을 유지하고 오류를 로그에 남긴다. 시간은 Tick(dt)로 받아 결정적이다.
    /// </summary>
    public partial class DataStore
    {
        public const float CheckInterval = 0.5f;

        readonly string dir;
        readonly Func<string, Type, object> parse;
        readonly Action<string> logError;
        string signature;
        float timer;
        bool pending;

        public GameData Current { get; private set; }
        /// <summary>다시 읽기에 성공할 때마다 1 오른다.</summary>
        public int Version { get; private set; }
        public string LastError { get; private set; }

        /// <summary>parse는 JSON 텍스트를 형식 객체로 바꾸고(유니티에서는 JsonUtility), logError는 다시 읽기 실패를 알린다(유니티에서는 Debug.LogError). 둘 다 이 파일 밖(UnityDataBindings.cs)에서 꽂는다.</summary>
        public DataStore(string directory, Func<string, Type, object> parse, Action<string> logError)
        {
            dir = directory;
            this.parse = parse;
            this.logError = logError;
            Current = GameData.Load(dir, parse);
            signature = Signature();
        }

        /// <summary>프레임마다 부른다. 지난 프레임에 변경을 발견했으면 지금 다시 읽는다.</summary>
        public void Tick(float dt)
        {
            if (pending)
            {
                pending = false;
                Reload();
            }
            timer += dt;
            if (timer >= CheckInterval)
            {
                timer -= CheckInterval;
                string now = Signature();
                if (now != signature)
                {
                    signature = now;   // 실패해도 같은 변경으로 반복해서 읽지 않는다
                    pending = true;
                }
            }
        }

        void Reload()
        {
            try
            {
                Current = GameData.Load(dir, parse);
                Version++;
                LastError = null;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                logError?.Invoke("[DataStore] 데이터 읽기 실패, 이전 값 유지: " + e.Message);
            }
        }

        string Signature()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var n in GameData.FileNames)
            {
                var f = new FileInfo(Path.Combine(dir, n + ".json"));
                sb.Append(f.Exists ? f.LastWriteTimeUtc.Ticks + ":" + f.Length : "none").Append('|');
            }
            return sb.ToString();
        }
    }
}
