using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    /// <summary>3단계 후속 PR: 11-2 "클릭 가능한 대상은 10m 안에서 윤곽선이 강조된다"와 머리 위 아이콘 가독성(크기).</summary>
    public class ClickHighlightTests
    {
        PlayerActor actor;
        SlimeController slime;
        MonsterBrain[] mushrooms;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.captureFramerate = 0;
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        IEnumerator Load()
        {
            Time.captureFramerate = 60;
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            actor = Object.FindFirstObjectByType<PlayerActor>();
            slime = actor.Controller;
            actor.GetComponent<SlimeInput>().enabled = false;
            mushrooms = actor.Monsters.Where(m => m.speciesId == "mushroom").OrderBy(m => m.transform.position.x).ToArray();
            foreach (var m in mushrooms) m.GetComponent<MushroomBehavior>().enabled = false;   // 제자리에 둔다
        }

        /// <summary>쿼터뷰(세로 22m가 화면)에서 1080p 기준 약 40픽셀 이상이 되는 글자 높이(m). 후속 PR 전에는 약 0.5m였다.</summary>
        const float MinGlyphHeight = 0.8f;

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator Outline_shows_on_a_clickable_unclicked_monster_within_10m_and_goes_away_after_the_click_or_beyond_10m()
        {
            yield return Load();
            var target = mushrooms[0];
            var other = mushrooms[1];
            var hl = target.GetComponent<ClickHighlight>();
            Assert.IsNotNull(hl, "몬스터마다 윤곽선 컴포넌트가 런타임에 붙는다");
            Assert.Greater(hl.HullCount, 0, "윤곽선 메시가 만들어진다");
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -7f));
            yield return Frames(3);
            Assert.IsTrue(hl.Active, "7m 앞, 시야 안, 아직 안 클릭: 강조");
            Assert.IsTrue(hl.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "Outline" && r.enabled), "윤곽선 렌더러가 켜진다");
            Assert.IsTrue(actor.TryClick(target));
            yield return Frames(2);
            Assert.IsFalse(hl.Active, "클릭한 개체는 강조가 꺼진다");
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -12f));
            yield return Frames(3);
            float dist = Vector3.Distance(slime.transform.position, other.transform.position);
            Assert.AreEqual(dist <= DataHotReload.Store.Current.Tuning.clickDistance, other.GetComponent<ClickHighlight>().Active, "10m 밖이면 꺼지고 안이면 켜진다 (거리 " + dist.ToString("0.0") + ")");
        }

        [UnityTest]
        public IEnumerator Outline_is_off_while_mimicking_a_form()
        {
            yield return Load();
            var target = mushrooms[0];
            actor.Session.Understanding.Add("mushroom", 10f);
            slime.Teleport(target.transform.position + new Vector3(0f, 0f, -3f));
            yield return Frames(2);
            Assert.IsTrue(target.GetComponent<ClickHighlight>().Active, "슬라임 형태에서는 강조");
            Assert.IsTrue(actor.TryMimic());
            float t = 0f;
            while (actor.Session.Machine.Form != "mushroom" && t < 3f) { yield return null; t += Time.deltaTime; }
            Assert.AreEqual("mushroom", actor.Session.Machine.Form);
            yield return Frames(2);
            Assert.IsFalse(target.GetComponent<ClickHighlight>().Active, "모방 중에는 클릭할 수 없으므로 강조도 없다");
        }

        [UnityTest]
        public IEnumerator Head_icon_glyph_is_big_enough_to_read_in_the_quarter_view()
        {
            yield return Load();
            var view = mushrooms[0].GetComponent<MonsterIconView>();
            view.ShowScripted("?", Color.white, 5f);
            yield return Frames(3);
            var r = view.GetComponentInChildren<TextMesh>().GetComponent<MeshRenderer>();
            Assert.GreaterOrEqual(r.bounds.size.y, MinGlyphHeight, "물음표 글자의 월드 높이(m)");
        }
    }
}
