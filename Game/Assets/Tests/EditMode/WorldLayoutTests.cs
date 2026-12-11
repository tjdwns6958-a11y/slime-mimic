using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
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
        public void Zone1_to_Zone4_exist_at_expected_centers_and_20m_size()
        {
            for (int i = 0; i < 4; i++)
            {
                var zone = GameObject.Find("Zone" + (i + 1));
                Assert.IsNotNull(zone, "Zone" + (i + 1));
                Assert.AreEqual(new Vector3(0f, 0f, ZoneZ[i]), zone.transform.position);
                var b = zone.GetComponentInChildren<Renderer>().bounds;
                Assert.AreEqual(20f, b.size.x, 0.01f, "Zone" + (i + 1) + " width");
                Assert.AreEqual(20f, b.size.z, 0.01f, "Zone" + (i + 1) + " depth");
            }
        }

        [Test]
        public void Cave_is_6x6_with_2_5m_walls_and_open_entrance_on_plus_z()
        {
            var cave = GameObject.Find("Cave");
            Assert.IsNotNull(cave);
            var walls = cave.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
            Assert.IsNotEmpty(walls);
            foreach (var w in walls) Assert.AreEqual(2.5f, w.size.y, 0.01f, "wall height");

            // 벽 두께 0.3m를 뺀 안쪽 크기가 6x6, z 2~8 (벽 중심선 기준)
            float xMin = walls.Min(w => w.min.x), xMax = walls.Max(w => w.max.x);
            float zMin = walls.Min(w => w.min.z), zMax = walls.Max(w => w.max.z);
            Assert.AreEqual(6.3f, xMax - xMin, 0.01f);
            Assert.AreEqual(6.3f, zMax - zMin, 0.01f);
            Assert.AreEqual(2f, zMin + 0.15f, 0.01f);
            Assert.AreEqual(8f, zMax - 0.15f, 0.01f);

            // 입구: +Z쪽(z=8) 중심선에서 x 0 근처가 비어 있고, -Z쪽(z=2)은 막혀 있다.
            Assert.IsFalse(walls.Any(w => w.Contains(new Vector3(0f, 1f, 8f))), "north entrance open");
            Assert.IsFalse(walls.Any(w => w.Contains(new Vector3(0.9f, 1f, 8f))), "entrance 2m wide");
            Assert.IsTrue(walls.Any(w => w.Contains(new Vector3(0f, 1f, 2f))), "south wall closed");
            Assert.IsTrue(walls.Any(w => w.Contains(new Vector3(-2f, 1f, 8f))), "north wall left piece");
        }

        [Test]
        public void Camera_settings_match_stage1_values()
        {
            var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
            Assert.IsTrue(cam.orthographic, "orthographic");
            Assert.AreEqual(11f, cam.orthographicSize, 0.001f);
            Assert.AreEqual(35f, cam.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(45f, cam.transform.eulerAngles.y, 0.01f);
            Assert.AreEqual(100f, cam.farClipPlane, 0.001f);

            var vcam = Object.FindFirstObjectByType<CinemachineCamera>();
            Assert.IsNotNull(vcam);
            Assert.AreEqual(11f, vcam.Lens.OrthographicSize, 0.001f);
            Assert.AreEqual(100f, vcam.Lens.FarClipPlane, 0.001f);
            Assert.AreEqual(35f, vcam.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(45f, vcam.transform.eulerAngles.y, 0.01f);
            var follow = vcam.GetComponent<CinemachineFollow>();
            Assert.IsNotNull(follow);
            Assert.AreEqual(30f, follow.FollowOffset.magnitude, 0.01f, "distance");
            Assert.AreEqual(0.3f, follow.TrackerSettings.PositionDamping.x, 0.001f);
            Assert.AreEqual(0.3f, follow.TrackerSettings.PositionDamping.y, 0.001f);
            Assert.AreEqual(0.3f, follow.TrackerSettings.PositionDamping.z, 0.001f);
            Assert.AreEqual("Slime", vcam.Follow.name);
        }

        [Test]
        public void Each_zone_fits_one_screen_at_1920x1080_with_slime_within_5m_of_center()
        {
            var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
            cam.aspect = 1920f / 1080f;
            var offsets = new[]
            {
                Vector3.zero, new Vector3(5f, 0, 0), new Vector3(-5f, 0, 0), new Vector3(0, 0, 5f), new Vector3(0, 0, -5f),
                new Vector3(3.54f, 0, 3.54f), new Vector3(-3.54f, 0, 3.54f), new Vector3(3.54f, 0, -3.54f), new Vector3(-3.54f, 0, -3.54f),
            };

            for (int i = 0; i < 4; i++)
            {
                var center = new Vector3(0f, 0f, ZoneZ[i]);
                foreach (var off in offsets)
                {
                    Vector3 slime = center + off;
                    cam.transform.position = slime - cam.transform.forward * 30f;
                    foreach (var sx in new[] { -10f, 10f })
                    foreach (var sz in new[] { -10f, 10f })
                    {
                        Vector3 v = cam.WorldToViewportPoint(center + new Vector3(sx, 0f, sz));
                        string m = $"Zone{i + 1} slime offset {off} corner ({sx},{sz})";
                        Assert.That(v.x, Is.InRange(0f, 1f), m + " x");
                        Assert.That(v.y, Is.InRange(0f, 1f), m + " y");
                    }
                }
            }
        }
    }
}
