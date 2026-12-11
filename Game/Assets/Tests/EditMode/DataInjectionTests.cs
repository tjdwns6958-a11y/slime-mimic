using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Slime.Tests
{
    /// <summary>
    /// 후속 PR 2: 데이터 읽기 코어(GameData, DataStore)가 JSON 파서와 오류 로그를 주입받는다 (유니티 API는 별도 파일의 기본값에만 있다).
    /// 로그를 주입하면 Debug.LogError가 불리지 않는다 (불리면 이 시험이 예기치 않은 오류 로그로 실패한다).
    /// </summary>
    public class DataInjectionTests
    {
        static object UnityParse(string json, Type type) => JsonUtility.FromJson(json, type);

        [Test]
        public void Load_uses_the_injected_parser_once_per_file()
        {
            var parsed = new List<Type>();
            var d = GameData.Load(TestData.DataDir, (json, type) => { parsed.Add(type); return UnityParse(json, type); });
            Assert.AreEqual(GameData.FileNames.Length, parsed.Count, "파일 하나에 한 번씩 파서를 부른다");
            CollectionAssert.Contains(parsed, typeof(Tuning));
            Assert.AreEqual(GameData.Load(TestData.DataDir).Thresholds.suspicious, d.Thresholds.suspicious, "기본 파서와 같은 값");
        }

        [Test]
        public void A_failing_injected_parser_is_reported_with_the_file_name()
        {
            var e = Assert.Throws<InvalidDataException>(() => GameData.Load(TestData.DataDir, (json, type) => throw new FormatException("boom")));
            StringAssert.Contains(".json", e.Message);
            StringAssert.Contains("boom", e.Message);
        }

        [Test]
        public void Reload_failure_goes_to_the_injected_log_not_to_unity_debug()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_inject_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var f in Directory.GetFiles(TestData.DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                var logs = new List<string>();
                var store = new DataStore(tmp, UnityParse, logs.Add);
                float before = store.Current.Thresholds.suspicious;

                string path = Path.Combine(tmp, "thresholds.json");
                File.WriteAllText(path, "{ this is not json");
                File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));
                store.Tick(0.5f);
                store.Tick(0.016f);

                Assert.AreEqual(1, logs.Count, "오류 로그가 한 번 주입된 콜백으로 간다");
                StringAssert.Contains("thresholds", logs[0]);
                Assert.AreEqual(before, store.Current.Thresholds.suspicious, "이전 값 유지");
                Assert.IsNotNull(store.LastError);
            }
            finally { Directory.Delete(tmp, true); }
        }
    }
}
