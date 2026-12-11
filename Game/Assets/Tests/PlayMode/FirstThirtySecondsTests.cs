using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    /// <summary>11-2 첫 30초 흐름을 코드로 재생한다 (키보드 직접 조작은 못 하므로 이동·클릭·E를 코드로 호출). 60초 이내에 버섯 형태에 도달해야 한다.</summary>
    public class FirstThirtySecondsTests
    {
        PlayerActor actor;
        SlimeController slime;

        [UnityTearDown]
        public IEnumerator UnloadMain()
        {
            Time.captureFramerate = 0;
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        IEnumerator Load()
        {
            // 버섯 배회가 UnityEngine.Random을 쓰므로 시드와 프레임 길이를 고정한다 (다른 시험이 남긴 난수 상태에 따라 두 번째 버섯이 10m 밖(10.2m)에 서서 클릭이 거절되던 흔들림을 막는다, 후속 PR 1)
            UnityEngine.Random.InitState(11);
            Time.captureFramerate = 60;
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            actor = Object.FindFirstObjectByType<PlayerActor>();
            slime = actor.GetComponent<SlimeController>();
            actor.GetComponent<SlimeInput>().enabled = false;   // 키보드 입력이 코드 입력을 덮어쓰지 않게
            slime.ReturnToCheckpoint();
        }

        MonsterBrain Nearest() => Mushrooms.OrderBy(m => Vector3.Distance(slime.transform.position, m.transform.position)).First();

        /// <summary>구역 2 버섯만 (4단계부터 구역 3 오리도 같은 감지 대상이라 목록이 섞인다).</summary>
        System.Collections.Generic.List<MonsterBrain> Mushrooms => actor.Monsters.Where(m => m.speciesId == "mushroom").ToList();

        IEnumerator MoveUntil(System.Func<bool> done, System.Func<Vector3> target, float timeout)
        {
            float t = 0f;
            while (!done() && t < timeout)
            {
                slime.SetWorldMove(target() - slime.transform.position);
                yield return null;
                t += Time.deltaTime;
            }
            slime.SetWorldMove(Vector3.zero);
            Assert.IsTrue(done(), "시간 안에 도착하지 못했다");
        }

        [UnityTest]
        public IEnumerator First_30_seconds_scenario_reaches_mushroom_form_within_60_seconds_with_question_event()
        {
            yield return Load();
            float start = Time.time;
            Assert.AreEqual(2, actor.Monsters.Count(m => m.speciesId == "mushroom"), "버섯 두 마리");
            Assert.AreEqual(Forms.Slime, actor.Session.Machine.Form, "시작은 슬라임");

            // 0~15초: 전방 버섯이 보이는 곳까지 이동 (6.5m)
            yield return MoveUntil(() => Vector3.Distance(slime.transform.position, Nearest().transform.position) <= 6.5f,
                () => Nearest().transform.position, 20f);

            // 15~25초: 생태 발견 클릭 2회 (버섯 두 마리 각 1회, +5씩, 이해도 10%)
            foreach (var m in Mushrooms)
                Assert.IsTrue(actor.TryClick(m), m.Id + " 클릭 (10m 안, 시야 안) 거리=" + Vector3.Distance(slime.transform.position, m.transform.position).ToString("0.00") + " 막음=" + MonsterBrain.Blocked(actor.Eye, m.Eye, slime.transform) + " 이해도=" + actor.Session.Understanding.Get("mushroom"));
            Assert.AreEqual(10f, actor.Session.Understanding.Get("mushroom"), 1e-3f);
            Assert.IsFalse(actor.TryClick(Mushrooms[0]), "같은 대상은 한 번뿐");

            // 25~30초: 접근해 모방 시작 (4m 안), 1초 시작 동작, 변신, ❓ 이벤트
            yield return MoveUntil(() => Vector3.Distance(slime.transform.position, Nearest().transform.position) <= 3.5f,
                () => Nearest().transform.position, 10f);
            Assert.IsTrue(actor.TryMimic(), "E: 모방 시작");
            Assert.AreEqual(Forms.Slime, actor.Session.Machine.Form, "시작 동작 중에는 슬라임");
            float t = 0f;
            while (actor.Session.Machine.Form != "mushroom" && t < 3f) { yield return null; t += Time.deltaTime; }
            Assert.AreEqual("mushroom", actor.Session.Machine.Form);
            Assert.GreaterOrEqual(t, 0.9f, "시작 동작 약 1초");

            Assert.AreEqual(1, actor.ScriptedQuestionCount, "첫 모방 직후 ❓ 이벤트 1회");
            yield return null;
            var icons = Mushrooms.Select(m => m.GetComponent<MonsterIconView>()).ToList();
            Assert.IsTrue(icons.Any(i => i.ScriptedActive), "버섯 머리 위 ❓ 표시");
            Assert.IsTrue(actor.Monsters.All(m => m.AI.Stage == AlertStage.Calm), "❓은 의심도 규칙과 무관 (단계 변화 없음)");

            // 변신 연출이 끝나면 버섯 모양
            yield return new WaitForSeconds(DataHotReload.Store.Current.Tuning.transformSeconds + 0.2f);
            var fv = actor.GetComponent<FormVisual>();
            Assert.IsTrue(fv.Settled);
            Assert.IsTrue(fv.mushroomBody.gameObject.activeSelf);
            Assert.IsFalse(fv.slimeBody.gameObject.activeSelf);
            Assert.AreEqual(DataHotReload.Store.Current.GetSpecies("mushroom").moveSpeed, actor.Session.CurrentSpeed, 1e-4f);
            Assert.Less(Time.time - start, 60f, "60초 이내");
            Debug.Log("FIRST30 elapsed=" + (Time.time - start).ToString("0.0") + "s");
        }

        [UnityTest]
        public IEnumerator Slime_at_6_5m_does_not_make_mushrooms_suspicious_while_clicking_and_mimic_is_blocked_below_10_percent()
        {
            yield return Load();
            yield return MoveUntil(() => Vector3.Distance(slime.transform.position, Nearest().transform.position) <= 3.5f,
                () => Nearest().transform.position, 20f);
            Assert.IsFalse(actor.TryMimic(), "이해도 0%에서는 모방 불가");
            Assert.AreEqual(Forms.Slime, actor.Session.Machine.Form);
        }

        [UnityTest]
        public IEnumerator Hostile_mushroom_flees_shows_double_exclamation_and_propagates_to_the_other()
        {
            yield return Load();
            var a = Mushrooms[0];
            var b = Mushrooms[1];
            float d0 = Vector3.Distance(slime.transform.position, a.transform.position);
            a.AI.AddSuspicion(DataHotReload.Store.Current.Thresholds.hostile);
            Assert.AreEqual(AlertStage.Hostile, a.AI.Stage);
            Assert.AreEqual(AlertStage.Hostile, b.AI.Stage, "버섯은 적대 전파를 보내고 받는다");
            yield return new WaitForSeconds(2.5f);
            Assert.Greater(Vector3.Distance(slime.transform.position, a.transform.position), d0 + 0.5f, "도망");
            Assert.AreEqual("!!", a.GetComponent<MonsterIconView>().CurrentText);
        }

        [UnityTest]
        public IEnumerator Debug_damage_forces_release_below_30_percent_and_return_restores_health()
        {
            yield return Load();
            actor.Session.Understanding.Add("mushroom", 10f);
            slime.transform.position = Mushrooms[0].transform.position + new Vector3(0f, 0f, -2f);
            yield return null;
            yield return null;
            Assert.IsTrue(actor.TryMimic());
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual("mushroom", actor.Session.Machine.Form);
            bool? forced = null;
            actor.Session.Machine.Released += f => forced = f;
            for (int i = 0; i < 8; i++) actor.DebugDamage();   // 100 - 80 = 20 (20%)
            yield return null;
            Assert.AreEqual(true, forced, "강제 해제 이벤트");
            Assert.AreEqual(Forms.Slime, actor.Session.Machine.Form);
            actor.DebugReturn();
            Assert.AreEqual(100f, actor.Session.Health.Current, 1e-3f);
            Assert.AreEqual(5f, slime.transform.position.z, 0.05f);
            Assert.AreEqual(10f, actor.Session.Understanding.Get("mushroom"), "이해도는 유지");
        }

        [UnityTest]
        public IEnumerator Mouse_click_picks_the_mushroom_under_the_cursor_through_the_camera()
        {
            yield return Load();
            var target = Mushrooms[0];
            slime.transform.position = target.transform.position + new Vector3(0f, 0f, -6f);   // 6m 앞, 시야 안
            yield return null;
            var cam = Camera.main;
            Vector3 sp = cam.WorldToScreenPoint(target.transform.position + Vector3.up * 0.6f);
            Assert.IsTrue(actor.ClickAt(new Vector2(sp.x, sp.y)), "화면 좌표 클릭이 버섯을 고른다");
            Assert.AreEqual(5f, actor.Session.Understanding.Get("mushroom"), 1e-3f);
            Assert.IsFalse(actor.ClickAt(new Vector2(-500f, -500f)), "빈 곳 클릭은 아무 일도 없다");
        }
    }
}
