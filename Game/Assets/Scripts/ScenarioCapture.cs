using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 렌더링 검증용 자동 촬영 (플레이어 빌드에 -slimeShots 폴더 인자를 줄 때만 동작). 실제 창에서 장면을 재생하고
    /// 화면 전체(IMGUI HUD 포함)를 PNG로 저장한 뒤 종료한다. 일반 실행에는 영향이 없다.
    /// </summary>
    public class ScenarioCapture : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-slimeShots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("ScenarioCapture");
            DontDestroyOnLoad(go);
            go.AddComponent<ScenarioCapture>().dir = args[i + 1];
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(1f);
            var actor = FindFirstObjectByType<PlayerActor>();
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "-slimeStage");
            if (si >= 0 && si + 1 < args.Length && args[si + 1] == "4") { yield return DuckShots(actor); yield break; }
            if (si >= 0 && si + 1 < args.Length && args[si + 1] == "5") { yield return BearShots(actor); yield break; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (si >= 0 && si + 1 < args.Length && args[si + 1] == "6") { yield return SummaryShots(actor); yield break; }
#endif
            var slime = actor.Controller;
            var m = actor.Monsters.Where(b => b.speciesId == "mushroom").OrderBy(b => b.transform.position.x).ToList();
            var target = m[0];

            // 1) 평온: 버섯 6m 앞, 머리 위 표시와 HUD
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -6f));
            yield return new WaitForSeconds(1.6f);
            while (Mathf.FloorToInt(Time.time / 2f) % 2 != 0) yield return null;   // 평온 표시가 ~ 인 구간에서 찍는다
            yield return new WaitForSeconds(0.2f);
            yield return Shot("1-calm-hud.png");

            // 2) 클릭 2회 → 접근 → E → 변신 직후 ❓
            foreach (var b in m) actor.TryClick(b);
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -3f));
            yield return null;
            Debug.Log("SHOT mimic start=" + actor.TryMimic() + " understanding=" + actor.Session.Understanding.Get("mushroom"));
            float t = 0f;
            while (actor.Session.Machine.Form != "mushroom" && t < 3f) { yield return null; t += Time.deltaTime; }
            yield return new WaitForSeconds(0.45f);
            yield return Shot("2-question-after-transform.png");

            // 3) 피해 60 (체력 40%, 경고 비네팅) + 포자 회복 사용 중
            yield return new WaitForSeconds(1.5f);
            for (int k = 0; k < 6; k++) actor.DebugDamage();
            actor.UseSkill();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("3-vignette-spore.png");

            Debug.Log("SHOT done health=" + actor.Session.Health.Current);
            Application.Quit();
        }

        /// <summary>4단계 구역 3 촬영: 무리 안(B 구간) → 단독 구간(A 구간) → 대화창(의심 문구). -slimeStage 4 일 때.</summary>
        IEnumerator DuckShots(PlayerActor actor)
        {
            var slime = actor.Controller;
            var ducks = actor.Monsters.Where(b => b.speciesId == "duck").ToList();
            var leader = ducks.First(b => b.name == "Duck_1");
            actor.Session.Understanding.Add("duck", 10f);   // 모방 가능, 대화창은 아직 안 보인다 (30% 미만)

            // 오리 형태가 될 때까지: 무리 뒤쪽에서 모방을 시도한다 (오리가 의심해 취소되면 평온으로 돌리고 다시)
            float giveUp = Time.time + 30f;
            while (actor.Session.Machine.Form != "duck" && Time.time < giveUp)
            {
                foreach (var b in ducks) b.AI.ResetToCalm();
                slime.Teleport(leader.transform.position + new Vector3(-2f, 0f, 0f));
                yield return null;
                actor.TryMimic();
                float t = 0f;
                while (actor.Session.Machine.Form != "duck" && t < 1.4f) { yield return null; t += Time.deltaTime; }
            }
            Debug.Log("SHOT duck form=" + actor.Session.Machine.Form);
            foreach (var b in ducks) b.AI.ResetToCalm();

            // 1) 무리 안 (B 구간)
            slime.Teleport(WorldLayout.PathSectionB);
            yield return new WaitForSeconds(2.5f);
            Debug.Log("SHOT B stages=" + string.Join(",", ducks.Select(b => b.Id + ":" + b.AI.Stage + ":" + b.AI.Suspicion.ToString("0"))));
            yield return Shot("4-1-flock-section-B.png");

            // 2) 단독 구간 (A 구간): 이해도 60% (F4)로 대화창과 울음 신호를 쓸 수 있다
            actor.DebugDuckUnderstanding();
            slime.Teleport(WorldLayout.PathSectionA);
            yield return new WaitForSeconds(3.5f);
            var patrol = ducks.First(b => b.name == "Duck_Patrol");
            Debug.Log("SHOT A patrol stage=" + patrol.AI.Stage + " suspicion=" + patrol.AI.Suspicion.ToString("0"));
            yield return Shot("4-2-alone-section-A.png");

            // 3) 대화창: 순찰 오리가 의심 단계가 되면 문구가 바뀐다
            float wait = Time.time + 6f;
            while (patrol.AI.Stage == AlertStage.Calm && Time.time < wait) yield return null;
            if (patrol.AI.Stage == AlertStage.Calm) { patrol.AI.AddSuspicion(35f); Debug.Log("SHOT 순찰 오리가 플레이어를 보는 방향이 아니라 의심 단계 촬영을 위해 의심도 35를 직접 더함"); }
            yield return new WaitForSeconds(0.4f);
            Debug.Log("SHOT dialogue stage=" + patrol.AI.Stage + " text=" + patrol.GetComponent<DuckDialogueView>().CurrentText + " visible=" + patrol.GetComponent<DuckDialogueView>().Visible);
            yield return Shot("4-3-dialogue.png");
            Debug.Log("SHOT done health=" + actor.Session.Health.Current);
            Application.Quit();
        }

        /// <summary>5단계 구역 4 촬영: 곰 순찰과 장애물 → 곰 형태 앞발 사용 → 파괴 후 통과로. -slimeStage 5 일 때.</summary>
        IEnumerator BearShots(PlayerActor actor)
        {
            var slime = actor.Controller;
            var bear = actor.Monsters.First(b => b.speciesId == "bear");
            var obstacle = FindFirstObjectByType<BreakableObstacle>();
            void CalmAll() { foreach (var b in actor.Monsters) b.AI.ResetToCalm(); }

            // 1) 곰 순찰과 장애물이 한 화면에 (곰이 보이지 않는 쪽 가장자리 z=64 근처)
            CalmAll();
            slime.Teleport(new Vector3(0f, 0f, 65f));
            yield return new WaitForSeconds(1.2f);
            CalmAll();
            Debug.Log("SHOT bear patrol pos=" + bear.transform.position + " stage=" + bear.AI.Stage + " obstacle=" + obstacle.Rules.Current);
            yield return Shot("5-1-bear-patrol-and-obstacle.png");

            // 2) 곰 형태 되기: 곰 옆(순찰 방향의 수직 3.5m, 시야 밖)에서 모방
            actor.Session.Understanding.Add("bear", 10f);
            float giveUp = Time.time + 30f;
            while (actor.Session.Machine.Form != "bear" && Time.time < giveUp)
            {
                CalmAll();
                slime.Teleport(bear.transform.position + new Vector3(0f, 0f, -3.5f));
                yield return null;
                actor.TryMimic();
                float t = 0f;
                while (actor.Session.Machine.Form != "bear" && t < 1.4f) { yield return null; t += Time.deltaTime; }
            }
            Debug.Log("SHOT bear form=" + actor.Session.Machine.Form);
            CalmAll();

            // 3) 장애물 앞(z 74)에서 앞발 1회: 흔들림과 체력 2/3
            slime.Teleport(new Vector3(0f, 0f, 74f));
            slime.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            yield return new WaitForSeconds(0.5f);
            CalmAll();
            Debug.Log("SHOT paw used=" + actor.UseSkill() + " obstacle=" + obstacle.Rules.Current);
            yield return new WaitForSeconds(0.12f);
            yield return Shot("5-2-paw-attack.png");

            // 4) 두 번 더 때려 부수고 통과로가 열린 모습 (장애물 너머에서 촬영)
            for (int i = 0; i < 2; i++)
            {
                yield return new WaitForSeconds(1.1f);
                CalmAll();
                Debug.Log("SHOT paw used=" + actor.UseSkill() + " obstacle=" + obstacle.Rules.Current);
            }
            yield return new WaitForSeconds(0.4f);
            slime.Teleport(new Vector3(0f, 0f, 79f));
            CalmAll();
            yield return new WaitForSeconds(0.8f);
            Debug.Log("SHOT passage broken=" + obstacle.IsBroken + " slimeZ=" + slime.transform.position.z);
            yield return Shot("5-3-passage-open.png");

            // 5) 종료 지점 (HUD 종료 문구)
            slime.Teleport(new Vector3(0f, 0f, WorldLayout.GoalZ + 0.5f));
            yield return new WaitForSeconds(0.8f);
            Debug.Log("SHOT goal reached=" + actor.Session.GoalReached);
            yield return Shot("5-4-goal.png");
            Debug.Log("SHOT done health=" + actor.Session.Health.Current);
            Application.Quit();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>6단계 촬영 (개발 빌드 전용, 봇이 개발 빌드에만 있다): 봇이 한 판을 끝까지 가고(배속) 한 판 요약 화면을 찍는다. -slimeStage 6 [-slimeSeed N].</summary>
        IEnumerator SummaryShots(PlayerActor actor)
        {
            var args = Environment.GetCommandLineArgs();
            int seed = 1;
            int i = Array.IndexOf(args, "-slimeSeed");
            if (i >= 0 && i + 1 < args.Length) int.TryParse(args[i + 1], out seed);
            actor.GetComponent<SlimeInput>().enabled = false;
            UnityEngine.Random.InitState(seed);
            var bot = new RunBot(actor, seed, RunBot.Quirk.None);
            Time.timeScale = 4f;
            yield return bot.Run();
            Time.timeScale = 1f;
            Debug.Log("SHOT bot ended=" + actor.Metrics.Ended + " gaveUp=" + bot.GaveUp + " csv=" + actor.Metrics.CsvLine("exe"));
            yield return new WaitForSeconds(1f);
            yield return Shot("6-summary.png");
            Application.Quit();
        }

#endif

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("SHOT saved " + name);
        }
    }
}
