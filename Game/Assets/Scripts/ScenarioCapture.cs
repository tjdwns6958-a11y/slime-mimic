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
            var slime = actor.Controller;
            var m = actor.Monsters.OrderBy(b => b.transform.position.x).ToList();
            var target = m[0];

            // 1) 평온: 버섯 6m 앞, 머리 위 표시와 HUD
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -6f));
            yield return new WaitForSeconds(1.6f);
            while (Mathf.FloorToInt(Time.time / 2f) % 2 != 0) yield return null;   // 평온 표시가 ~ 인 구간에서 찍는다
            yield return new WaitForSeconds(0.2f);
            yield return Shot("1-calm-hud.png");

            // 2) 클릭 2회 → 접근 → E → 변신 직후 ❓
            foreach (var b in actor.Monsters) actor.TryClick(b);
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
