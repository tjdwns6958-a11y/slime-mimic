using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    /// <summary>
    /// 후속 PR 2: 같은 시드가 같은 판이 되도록 몬스터 처리 순서를 고정한다 (05절 6단계 후속).
    /// 유니티는 같은 컴포넌트끼리의 Update 순서와 FindObjectsByType(None)의 순서를 보장하지 않아,
    /// 한 프레임 안에서 전파를 받는 순서가 판마다 달라 의심 진입 수가 ±1 흔들렸다.
    /// </summary>
    public class DeterministicOrderTests
    {
        [UnityTearDown]
        public IEnumerator Unload()
        {
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        [UnityTest]
        public IEnumerator Brains_tick_in_id_order_whatever_the_creation_order()
        {
            var names = new[] { "Zeta", "Alpha", "Mid", "Beta" };
            foreach (var n in names)
            {
                var go = new GameObject(n);
                go.AddComponent<MonsterBrain>().speciesId = "mushroom";
                Object.DontDestroyOnLoad(go);   // 시험 뒤 지운다
            }
            yield return null;
            var order = MonsterBrain.TickOrder.Select(b => b.Id).Where(id => names.Contains(id)).ToArray();
            foreach (var n in names) Object.Destroy(GameObject.Find(n));
            Assert.AreEqual(new[] { "Alpha", "Beta", "Mid", "Zeta" }, order);
        }

        [UnityTest]
        public IEnumerator Player_registers_scene_monsters_in_id_order()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            yield return null;
            var actor = Object.FindFirstObjectByType<PlayerActor>();
            var ids = actor.Monsters.Select(m => m.Id).ToArray();
            Assert.Greater(ids.Length, 5);
            CollectionAssert.AreEqual(ids.OrderBy(i => i, System.StringComparer.Ordinal).ToArray(), ids);
        }
    }
}
