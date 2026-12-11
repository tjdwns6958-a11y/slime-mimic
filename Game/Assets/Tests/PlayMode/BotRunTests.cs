using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    /// <summary>
    /// 6단계 자동 완주 시험 플레이 (05절): 봇이 시드마다 한 판을 끝까지 가고 지표를 남긴다. 판마다 씬을 새로 불러 이해도를 0에서 시작한다.
    /// 프레임 길이를 고정(captureFramerate)하고 UnityEngine.Random을 시드로 맞춰 같은 시드는 같은 판이 되게 한다.
    /// 시험은 완주와 값의 정상성만 단정한다. 11-6 통과선과의 대조는 표로 PR에 적는다 (통과선 판정은 총괄과 사용자 평가).
    /// 환경변수 SLIME_BOT_LABEL이 있으면 Game/Builds/Metrics/bot-{label}.csv에 한 줄씩 덧붙인다 (조정 전후 비교용).
    /// </summary>
    public class BotRunTests
    {
        PlayerActor actor;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        /// <summary>시드별 실수: 1 없음, 2 버섯 시야 안 해제, 3 오리 시야 안 해제, 4 버섯 시야 안 해제 + 곰 앞 지연, 5 순찰 오리 시야 안 해제.</summary>
        public static RunBot.Quirk QuirkFor(int seed) =>
            seed == 2 ? RunBot.Quirk.MushroomReleaseInSight :
            seed == 3 ? RunBot.Quirk.DuckReleaseInSight :
            seed == 4 ? (RunBot.Quirk.MushroomReleaseInSight | RunBot.Quirk.BearHesitate) :
            seed == 5 ? RunBot.Quirk.PatrolReleaseInSight : RunBot.Quirk.None;

        IEnumerator PlayOne(int seed)
        {
            UnityEngine.Random.InitState(seed);
            Time.captureFramerate = 60;
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            actor = UnityEngine.Object.FindFirstObjectByType<PlayerActor>();
            actor.GetComponent<SlimeInput>().enabled = false;
            actor.Controller.ReturnToCheckpoint();
            int f0 = Time.frameCount;
            var trace = new System.Text.StringBuilder();   // 단계 전환 흔적 (같은 시드가 같은 판인지 비교하는 진단용)
            foreach (var b in UnityEngine.Object.FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                var brain = b;
                brain.AI.StageChanged += (ai, o, n) => trace.AppendLine("f" + (Time.frameCount - f0) + " " + brain.name + " " + o + ">" + n + " p=" + brain.transform.position.ToString("F2"));
            }
            var bot = new RunBot(actor, seed, QuirkFor(seed)) { TimeLimit = 900f };
            yield return bot.Run();
            Debug.Log("BOT seed=" + seed + " 로그\n" + bot.Log);
            var m = actor.Metrics;
            string line = m.CsvLine("seed" + seed + "-" + QuirkFor(seed));
            Debug.Log("BOT_CSV " + line);
            string label = Environment.GetEnvironmentVariable("SLIME_BOT_LABEL");
            if (!string.IsNullOrEmpty(label))
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Metrics"));
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "bot-" + label + ".csv");
                if (!File.Exists(file)) File.WriteAllText(file, RunMetrics.CsvHeader + "\n");
                File.AppendAllText(file, line + "\n");
                File.WriteAllText(Path.Combine(dir, "bot-" + label + "-seed" + seed + ".log"), bot.Log);
                File.WriteAllText(Path.Combine(dir, "bot-" + label + "-seed" + seed + ".trace"), trace.ToString());
            }
            Assert.IsFalse(bot.GaveUp, "봇이 포기했다: " + bot.GiveUpReason + "\n" + bot.Log);
            Assert.IsTrue(m.Ended, "한 판이 종료 지점까지 갔다");
            Assert.IsTrue(actor.Session.GoalReached);
            Assert.Greater(m.Elapsed, 20f, "소요 시간이 정상 범위");
            Assert.Less(m.Elapsed, bot.TimeLimit);
            Assert.GreaterOrEqual(m.FirstMimicSeconds, 0f, "첫 모방을 했다");
            Assert.IsTrue(BreakableObstacle.All.Count > 0 && BreakableObstacle.All[0].IsBroken, "장애물을 부수고 지났다");
        }

        [UnityTest, Timeout(1800000)] public IEnumerator Bot_seed_1_clean_run() { yield return PlayOne(1); }
        [UnityTest, Timeout(1800000)] public IEnumerator Bot_seed_2_mushroom_released_in_sight() { yield return PlayOne(2); }
        [UnityTest, Timeout(1800000)] public IEnumerator Bot_seed_3_duck_released_in_sight() { yield return PlayOne(3); }
        [UnityTest, Timeout(1800000)] public IEnumerator Bot_seed_4_mushroom_in_sight_and_bear_hesitation() { yield return PlayOne(4); }
        [UnityTest, Timeout(1800000)] public IEnumerator Bot_seed_5_patrol_duck_release_in_sight() { yield return PlayOne(5); }
    }
}
