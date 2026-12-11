using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Slime.Tests
{
    public class DataTests
    {
        [Test]
        public void Six_data_files_load_and_have_prototype_species()
        {
            var d = GameData.Load(TestData.DataDir);
            Assert.IsNotNull(d.Reactions);
            Assert.IsNotNull(d.Multipliers);
            Assert.IsNotNull(d.Noise);
            Assert.IsNotNull(d.Thresholds);
            Assert.IsNotNull(d.Understanding);
            Assert.IsNotNull(d.Tuning);
            foreach (var id in new[] { "mushroom", "duck", "bear" })
                Assert.IsNotNull(d.GetSpecies(id), id);
            Assert.AreEqual(d.Thresholds.hostile, 100f);
        }

        // AC-14: 반응표 데이터 전체 검증 (모방 칸 0~3, 슬라임 칸은 같은 행 모방 칸 최댓값보다 크고 4 이하, 12칸이 모두 채워짐)
        [Test]
        public void AC14_reaction_table_data_is_valid_and_prototype_cells_filled()
        {
            var d = GameData.Load(TestData.DataDir);
            var errors = d.Reactions.Validate(new[] { "mushroom", "duck", "bear" }, new[] { "mushroom", "duck", "bear" });
            Assert.IsEmpty(errors, string.Join("\n", errors));
            // 12칸 (3 행 x 슬라임·버섯·오리·곰)
            foreach (var o in new[] { "mushroom", "duck", "bear" })
                foreach (var f in new[] { Forms.Slime, "mushroom", "duck", "bear" })
                    Assert.GreaterOrEqual(d.Reactions.GetLevel(o, f), 0, o + " x " + f);
        }

        [Test]
        public void AC14_validator_rejects_broken_tables()
        {
            var good = GameData.Load(TestData.DataDir).Reactions;
            var req = new[] { "mushroom", "duck", "bear" };

            // 슬라임 칸을 모방 칸 최댓값 이하로 깨뜨린다
            var bad1 = JsonUtility.FromJson<ReactionTable>(JsonUtility.ToJson(good));
            bad1.rows.First(r => r.observer == "duck").slime = bad1.rows.First(r => r.observer == "duck").values.Max();
            Assert.IsNotEmpty(bad1.Validate(req, req));

            // 모방 칸이 4
            var bad2 = JsonUtility.FromJson<ReactionTable>(JsonUtility.ToJson(good));
            bad2.rows[0].values[0] = 4;
            Assert.IsNotEmpty(bad2.Validate(req, req));

            // 슬라임 칸이 5
            var bad3 = JsonUtility.FromJson<ReactionTable>(JsonUtility.ToJson(good));
            bad3.rows[0].slime = 5;
            Assert.IsNotEmpty(bad3.Validate(req, req));

            // 빈 칸(-1)
            var bad4 = JsonUtility.FromJson<ReactionTable>(JsonUtility.ToJson(good));
            bad4.rows[1].values[0] = -1;
            Assert.IsNotEmpty(bad4.Validate(req, req));
        }

        [Test]
        public void Multiplier_table_maps_levels_and_witness_level_five()
        {
            var d = GameData.Load(TestData.DataDir);
            Assert.GreaterOrEqual(d.Multipliers.levels.Length, 6);
            for (int i = 1; i < d.Multipliers.levels.Length; i++)
                Assert.Greater(d.Multipliers.Get(i), d.Multipliers.Get(i - 1));
            // 범위를 넘는 값은 마지막 단계로 묶는다
            Assert.AreEqual(d.Multipliers.Get(d.Multipliers.levels.Length - 1), d.Multipliers.Get(99));
        }

        [Test]
        public void Understanding_table_lists_unlocks_by_percent()
        {
            var d = GameData.Load(TestData.DataDir);
            var duck = d.Understanding.Get("duck");
            Assert.IsNotNull(duck);
            Assert.IsFalse(duck.UnlockedAt(d.Tuning.mimicUnlockPercent - 1).Contains("mimic"));
            Assert.IsTrue(duck.UnlockedAt(d.Tuning.mimicUnlockPercent).Contains("mimic"));
            Assert.IsTrue(duck.UnlockedAt(30f).Contains("read_dialogue"), "오리 30% 대화창 읽기 [확정]");
            Assert.IsFalse(duck.UnlockedAt(29.9f).Contains("read_dialogue"));
        }

        // 핫리로드: 파일을 고치면 0.5초 확인 뒤 다음 프레임에 새 값이 반영된다. 읽기 실패하면 이전 값을 유지한다.
        [Test]
        public void HotReload_applies_changed_value_on_next_frame_and_keeps_old_on_failure()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_hot_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var f in Directory.GetFiles(TestData.DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                var store = new DataStore(tmp);
                float before = store.Current.Thresholds.suspicious;
                int v0 = store.Version;

                // 값을 바꾼다
                string path = Path.Combine(tmp, "thresholds.json");
                File.WriteAllText(path, File.ReadAllText(path).Replace("\"suspicious\": " + before, "\"suspicious\": " + (before + 5)));
                File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));

                store.Tick(0.49f);                       // 아직 확인 시각이 아니다
                Assert.AreEqual(before, store.Current.Thresholds.suspicious);
                store.Tick(0.02f);                       // 0.5초가 되어 변경을 발견했지만, 반영은 다음 프레임
                Assert.AreEqual(before, store.Current.Thresholds.suspicious);
                store.Tick(0.016f);                      // 다음 프레임
                Assert.AreEqual(before + 5, store.Current.Thresholds.suspicious);
                Assert.AreEqual(v0 + 1, store.Version);

                // 깨진 파일: 이전 값 유지, 오류 기록
                File.WriteAllText(path, "{ this is not json");
                File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));
                store.Tick(0.5f);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("thresholds"));
                store.Tick(0.016f);
                Assert.AreEqual(before + 5, store.Current.Thresholds.suspicious, "읽기 실패 시 이전 값 유지");
                Assert.IsNotNull(store.LastError);
            }
            finally { Directory.Delete(tmp, true); }
        }

        // 핫리로드한 값이 AI 계산에 다음 프레임부터 반영된다 (임계값과 종 데이터 캐시 모두)
        [Test]
        public void HotReload_changed_values_reach_the_monster_ai_calculation_from_the_next_frame()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_hotai_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var f in Directory.GetFiles(TestData.DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                var store = new DataStore(tmp);
                var ai = new MonsterAI("duck", store);
                float susp = store.Current.Thresholds.suspicious;
                float vig = ai.Species.vigilanceRadius;
                float probe = susp + 2f;   // 지금은 의심 단계가 되지만 임계값이 5 오르면 평온에 머무는 양
                ai.AddSuspicion(probe);
                Assert.AreEqual(AlertStage.Suspicious, ai.Stage, "기준: 임계값 위의 의심도는 의심 단계");
                ai.ResetToCalm();

                string tpath = Path.Combine(tmp, "thresholds.json");
                File.WriteAllText(tpath, File.ReadAllText(tpath).Replace("\"suspicious\": " + susp, "\"suspicious\": " + (susp + 5)));
                File.SetLastWriteTimeUtc(tpath, File.GetLastWriteTimeUtc(tpath).AddSeconds(5));
                string upath = Path.Combine(tmp, "tuning.json");
                File.WriteAllText(upath, File.ReadAllText(upath).Replace("\"vigilanceRadius\": " + vig + ",", "\"vigilanceRadius\": " + (vig + 2) + ","));
                File.SetLastWriteTimeUtc(upath, File.GetLastWriteTimeUtc(upath).AddSeconds(5));

                store.Tick(0.5f);   // 변경을 발견했지만 아직 반영 전: AI는 옛 값으로 계산한다
                ai.AddSuspicion(probe);
                Assert.AreEqual(AlertStage.Suspicious, ai.Stage, "발견한 프레임에는 옛 임계값");
                Assert.AreEqual(vig, ai.Species.vigilanceRadius, "발견한 프레임에는 옛 종 데이터");
                ai.ResetToCalm();

                store.Tick(0.016f);   // 다음 프레임: 새 값
                ai.AddSuspicion(probe);
                Assert.AreEqual(AlertStage.Calm, ai.Stage, "다음 프레임부터 새 임계값으로 계산한다");
                Assert.AreEqual(vig + 2, ai.Species.vigilanceRadius, "다음 프레임부터 종 데이터 캐시도 새 값");
                ai.AddSuspicion(5f);
                Assert.AreEqual(AlertStage.Suspicious, ai.Stage, "새 임계값을 넘으면 의심");
            }
            finally { Directory.Delete(tmp, true); }
        }

        // 핵심 키 삭제, 키 오타, 종 id 변경, 참조 끊기, 값 순서 위반: 이전 값을 유지하고 LastError를 채운다.
        [TestCase("thresholds.json", "\"hostile\": 100,", "")]
        [TestCase("thresholds.json", "\"hostile\"", "\"hostle\"")]
        [TestCase("thresholds.json", "\"suspicious\": 30", "\"suspicious\": 70")]
        [TestCase("thresholds.json", "\"searchSeconds\": 10", "\"searchSeconds\": 0")]
        [TestCase("thresholds.json", "\"vigilanceBonus\"", "\"vigilanceBonu\"")]
        [TestCase("tuning.json", "\"calmHoldOverride\"", "\"calmHoldOverrid\"")]
        [TestCase("noise.json", "\"radius\"", "\"radious\"")]
        [TestCase("noise.json", "\"small\": 3", "\"small\": 30")]
        [TestCase("tuning.json", "\"releaseRadius\"", "\"releaseRadus\"")]
        [TestCase("tuning.json", "\"sporeHealSeconds\"", "\"sporeHealSecond\"")]
        [TestCase("tuning.json", "\"sporeHealSeconds\": 5", "\"sporeHealSeconds\": 0")]
        [TestCase("tuning.json", "\"transformSeconds\": 0.75", "\"transformSeconds\": 2")]
        [TestCase("tuning.json", "\"id\": \"duck\"", "\"id\": \"duk\"")]
        [TestCase("tuning.json", "\"understandingTableId\": \"duck\"", "\"understandingTableId\": \"ducx\"")]
        [TestCase("tuning.json", "\"species\": [", "\"speciez\": [")]
        public void HotReload_rejects_broken_values_keeps_previous_and_sets_last_error(string file, string from, string to)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_bad_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var f in Directory.GetFiles(TestData.DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                var store = new DataStore(tmp);
                var before = store.Current;
                int v0 = store.Version;
                string path = Path.Combine(tmp, file);
                string text = File.ReadAllText(path);
                Assert.IsTrue(text.Contains(from), "시험 전제: 바꿀 문장이 파일에 있다");
                File.WriteAllText(path, text.Replace(from, to));
                File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));
                store.Tick(0.5f);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(file));
                store.Tick(0.016f);
                Assert.AreSame(before, store.Current, "이전 값 유지");
                Assert.AreEqual(v0, store.Version);
                Assert.IsNotNull(store.LastError);
            }
            finally { Directory.Delete(tmp, true); }
        }

        [Test]
        public void Initial_load_of_broken_data_throws_with_file_name()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_init_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var f in Directory.GetFiles(TestData.DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                string path = Path.Combine(tmp, "thresholds.json");
                File.WriteAllText(path, File.ReadAllText(path).Replace("\"hostile\": 100,", ""));
                var e = Assert.Throws<InvalidDataException>(() => GameData.Load(tmp));
                StringAssert.Contains("thresholds", e.Message);
            }
            finally { Directory.Delete(tmp, true); }
        }
    }
}
