using NUnit.Framework;
using UnityEngine;

namespace Slime.Tests
{
    public class SlimeMovementTests
    {
        GameObject go;

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.Destroy(go);
        }

        SlimeController CreateSlime(Vector3 position)
        {
            go = new GameObject("TestSlime");
            go.transform.position = position;
            return go.AddComponent<SlimeController>();
        }

        [Test]
        public void Move_forward_for_one_second_travels_3m()
        {
            var slime = CreateSlime(new Vector3(0f, 0f, 5f));
            Vector3 start = go.transform.position;
            slime.MoveInput = new Vector2(0f, 1f);

            for (int i = 0; i < 50; i++) slime.Tick(0.02f);

            float moved = Vector3.Distance(start, go.transform.position);
            Assert.AreEqual(3f, moved, 0.1f);
        }

        [Test]
        public void Forward_input_moves_up_the_screen_along_camera_yaw_45()
        {
            var slime = CreateSlime(Vector3.zero);
            slime.MoveInput = new Vector2(0f, 1f);
            for (int i = 0; i < 50; i++) slime.Tick(0.02f);

            Vector3 d = go.transform.position;
            Assert.AreEqual(3f * Mathf.Sin(Mathf.Deg2Rad * 45f), d.x, 0.1f);
            Assert.AreEqual(3f * Mathf.Cos(Mathf.Deg2Rad * 45f), d.z, 0.1f);
        }

        [Test]
        public void ReturnToCheckpoint_places_slime_at_0_0_5()
        {
            var slime = CreateSlime(new Vector3(12f, 0f, 40f));

            slime.ReturnToCheckpoint();

            Assert.AreEqual(0f, go.transform.position.x, 0.01f);
            Assert.AreEqual(0f, go.transform.position.y, 0.01f);
            Assert.AreEqual(5f, go.transform.position.z, 0.01f);
            Assert.AreEqual(Vector3.forward, go.transform.forward);
        }
    }
}
