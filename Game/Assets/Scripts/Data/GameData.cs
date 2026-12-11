using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Slime
{
    /// <summary>수치 데이터 여섯 파일(StreamingAssets/Data)을 읽은 결과. 원본은 JSON이다 (05절 2단계).</summary>
    public class GameData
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
        public static GameData Load(string dir)
        {
            var d = new GameData
            {
                Reactions = Read<ReactionTable>(dir, "reactions"),
                Multipliers = Read<MultiplierTable>(dir, "multipliers"),
                Noise = Read<NoiseTable>(dir, "noise"),
                Thresholds = Read<Thresholds>(dir, "thresholds"),
                Understanding = Read<UnderstandingFile>(dir, "understanding"),
                Tuning = Read<Tuning>(dir, "tuning"),
            };
            Require(d.Reactions.rows != null && d.Reactions.forms != null, "reactions");
            Require(d.Multipliers.levels != null && d.Multipliers.levels.Length > 0, "multipliers");
            Require(d.Understanding.tables != null, "understanding");
            Require(d.Tuning.species != null, "tuning");
            return d;
        }

        static void Require(bool ok, string file)
        {
            if (!ok) throw new InvalidDataException(file + ".json: 필수 항목이 비어 있다");
        }

        static T Read<T>(string dir, string name)
        {
            string path = Path.Combine(dir, name + ".json");
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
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
    public class DataStore
    {
        public const float CheckInterval = 0.5f;

        readonly string dir;
        string signature;
        float timer;
        bool pending;

        public GameData Current { get; private set; }
        /// <summary>다시 읽기에 성공할 때마다 1 오른다.</summary>
        public int Version { get; private set; }
        public string LastError { get; private set; }

        public DataStore(string directory)
        {
            dir = directory;
            Current = GameData.Load(dir);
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
                Current = GameData.Load(dir);
                Version++;
                LastError = null;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogError("[DataStore] 데이터 읽기 실패, 이전 값 유지: " + e.Message);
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
