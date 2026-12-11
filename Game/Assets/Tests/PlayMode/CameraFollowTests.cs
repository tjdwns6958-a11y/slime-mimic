using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slime.Tests
{
    public class CameraFollowTests
    {
        static void AssertZone1CornersVisible(Camera cam, string label)
        {
            cam.aspect = 1920f / 1080f;
            foreach (var sx in new[] { -10f, 10f })
            foreach (var sz in new[] { -10f, 10f })
            {
                Vector3 v = cam.WorldToViewportPoint(new Vector3(sx, 0f, sz));
                Assert.That(v.x, Is.InRange(0f, 1f), $"{label} corner ({sx},{sz}) x");
                Assert.That(v.y, Is.InRange(0f, 1f), $"{label} corner ({sx},{sz}) y");
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadMain()
        {
            // 다른 테스트가 Main의 벽과 부딪치지 않게 장면을 비운다.
            var s = SceneManager.GetSceneByName("Main");
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }

        [UnityTest]
        public IEnumerator Camera_follows_slime_and_keeps_zone1_in_view()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            yield return null;
            var slime = Object.FindFirstObjectByType<SlimeController>();
            var cc = slime.GetComponent<CharacterController>();
            var cam = Camera.main;

            slime.ReturnToCheckpoint();
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(5f, slime.transform.position.z, 0.01f);
            AssertZone1CornersVisible(cam, "checkpoint");

            // 구역 중심에서 5m 떨어진 가장자리로 순간이동한 뒤 감쇠 시간(0.3초)이 지나면 카메라가 따라온다.
            cc.enabled = false;
            slime.transform.position = new Vector3(3.54f, 0f, -3.54f);
            cc.enabled = true;
            Vector3 before = cam.transform.position;
            yield return new WaitForSeconds(2f);
            Vector3 expected = slime.transform.position - cam.transform.forward * 30f;
            Assert.AreNotEqual(before, cam.transform.position, "camera moved");
            Assert.AreEqual(0f, Vector3.Distance(expected, cam.transform.position), 0.1f, "camera settled on slime");
            AssertZone1CornersVisible(cam, "offset 5m");
        }
    }
}
