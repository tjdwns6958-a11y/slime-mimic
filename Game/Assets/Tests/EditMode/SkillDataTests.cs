using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>후속 PR 2: 11-8 스킬 데이터 필드(소음 등급, 해금 이해도)를 코드가 상수가 아니라 데이터에서 읽는지 확인한다. 값이 바뀌면 결과도 따라와야 한다.</summary>
    public class SkillDataTests
    {
        static string CopyData(string suffix)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "slime_skill_" + suffix + "_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            foreach (var f in Directory.GetFiles(DataDir, "*.json")) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
            return tmp;
        }

        static void Replace(string dir, string file, string from, string to)
        {
            string path = Path.Combine(dir, file);
            string text = File.ReadAllText(path);
            Assert.IsTrue(text.Contains(from), file + " 에 '" + from + "' 가 있어야 한다");
            File.WriteAllText(path, text.Replace(from, to));
        }

        static string DataDir => TestData.DataDir;

        static (GameSession s, MonsterAI mushroom, List<MonsterAI> inRange) BecomeMushroom(DataStore store)
        {
            var s = new GameSession(store);
            var m = new MonsterAI("mushroom", store);
            s.AddMonster(m);
            var inRange = new List<MonsterAI> { m };
            s.Understanding.Add("mushroom", 10f);
            Assert.IsTrue(s.TryStartMimic(m, inRange));
            for (int i = 0; i < 110; i++) s.Tick(0.01f, inRange);
            Assert.AreEqual("mushroom", s.Machine.Form);
            return (s, m, inRange);
        }

        [Test]
        public void Spore_heal_noise_comes_from_the_species_noise_skills_data()
        {
            // 실제 데이터: 포자 회복은 소음 없음
            var (s0, _, _) = BecomeMushroom(NewStore());
            Assert.IsTrue(s0.TryUseSkill());
            Assert.AreEqual(NoiseLevel.None, s0.Spore.Noise);
            Assert.AreEqual(NoiseLevel.None, s0.CurrentNoise);

            // 데이터를 바꾸면 따라온다: spore_heal 의 noise 를 small 로
            string tmp = CopyData("spore");
            try
            {
                Replace(tmp, "tuning.json", "{ \"skillId\": \"spore_heal\", \"noise\": \"none\" }", "{ \"skillId\": \"spore_heal\", \"noise\": \"small\" }");
                var store = new DataStore(tmp);
                var (s, _, inRange) = BecomeMushroom(store);
                Assert.AreEqual(NoiseLevel.None, s.CurrentNoise, "사용 전에는 소음이 없다");
                Assert.IsTrue(s.TryUseSkill());
                Assert.AreEqual(NoiseLevel.Small, s.Spore.Noise);
                Assert.AreEqual(NoiseLevel.Small, s.CurrentNoise, "사용 중에는 스킬 소음 슬롯에 데이터 값이 들어간다");
                for (int i = 0; i < 600; i++) s.Tick(0.01f, inRange);   // 5초 지속이 끝난다
                Assert.IsFalse(s.Spore.Active);
                Assert.AreEqual(NoiseLevel.None, s.CurrentNoise, "끝나면 소음도 끝난다");
            }
            finally { Directory.Delete(tmp, true); }
        }

        [Test]
        public void Unlock_percent_is_read_from_the_understanding_table()
        {
            var d = NewStore().Current;
            Assert.AreEqual(10f, d.Understanding.UnlockPercent("mushroom", "spore_heal"));
            Assert.AreEqual(60f, d.Understanding.UnlockPercent("duck", "call_signal"));
            Assert.AreEqual(10f, d.Understanding.UnlockPercent("bear", "paw_attack"));
            Assert.AreEqual(-1f, d.Understanding.UnlockPercent("bear", "no_such_skill"), "표에 없으면 -1");
            Assert.AreEqual(-1f, d.Understanding.UnlockPercent("no_such_species", "mimic"));
        }

        [Test]
        public void Locked_message_uses_the_unlock_percent_from_data()
        {
            var store = NewStore();
            var s = new GameSession(store);
            Assert.AreEqual("포자 회복은(는) 버섯 이해도 10%부터 쓸 수 있다", GameHud.SkillMessage(SkillResult.Locked, "mushroom", s));
            Assert.AreEqual("앞발 공격은(는) 곰 이해도 10%부터 쓸 수 있다", GameHud.SkillMessage(SkillResult.Locked, PawAttack.FormId, s));
            StringAssert.Contains("오리 이해도 60%", GameHud.SkillMessage(SkillResult.Locked, CallSignal.FormId, s));

            string tmp = CopyData("unlock");
            try
            {
                // 울음 신호 해금을 60 -> 45 로 바꾸면 안내 문구도 45가 된다
                Replace(tmp, "understanding.json", "{ \"percent\": 60, \"unlock\": \"call_signal\" }", "{ \"percent\": 45, \"unlock\": \"call_signal\" }");
                var s2 = new GameSession(new DataStore(tmp));
                StringAssert.Contains("오리 이해도 45%", GameHud.SkillMessage(SkillResult.Locked, CallSignal.FormId, s2));
            }
            finally { Directory.Delete(tmp, true); }
        }
    }
}
