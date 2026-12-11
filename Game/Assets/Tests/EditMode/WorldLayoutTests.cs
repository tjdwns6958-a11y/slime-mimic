using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Slime.Tests
{
    public class WorldLayoutTests
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        static readonly float[] ZoneZ = { 0f, 26f, 52f, 78f };

        [OneTimeSetUp]
        public void OpenScene() => EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        [Test]
        public void Zone1_to_Zone4_exist_at_expected_centers()
        {
            for (int i = 0; i < 4; i++)
            {
                var zone = GameObject.Find("Zone" + (i + 1));
                Assert.IsNotNull(zone, "Zone" + (i + 1));
                Assert.AreEqual(new Vector3(0f, 0f, ZoneZ[i]), zone.transform.position);
            }
        }

        [Test]
        public void Each_zone_fits_one_screen_at_1920x1080()
        {
            var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
            Assert.IsTrue(cam.orthographic, "orthographic");
            Assert.AreEqual(10f, cam.orthographicSize, 0.001f);
            Assert.AreEqual(35f, cam.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(45f, cam.transform.eulerAngles.y, 0.01f);
            cam.aspect = 1920f / 1080f;

            for (int i = 0; i < 4; i++)
            {
                var center = new Vector3(0f, 0f, ZoneZ[i]);
                cam.transform.position = center - cam.transform.forward * 30f;
                foreach (var sx in new[] { -10f, 10f })
                foreach (var sz in new[] { -10f, 10f })
                {
                    Vector3 v = cam.WorldToViewportPoint(center + new Vector3(sx, 0f, sz));
                    Assert.That(v.x, Is.InRange(0f, 1f), $"Zone{i + 1} corner ({sx},{sz}) x");
                    Assert.That(v.y, Is.InRange(0f, 1f), $"Zone{i + 1} corner ({sx},{sz}) y");
                }
            }
        }
    }
}
