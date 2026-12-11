using System.Collections.Generic;
using NUnit.Framework;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>슬라임 상태(슬라임/모방 중)와 모방 시작·해제 전환 이벤트 (05절, 11-8).</summary>
    public class SlimeStateTests
    {
        DataStore store;
        GameData d;

        [SetUp]
        public void SetUp() { store = NewStore(); d = store.Current; }

        MonsterAI Make(string species) => new MonsterAI(species, store);

        [Test]
        public void Starts_as_slime()
        {
            var s = new SlimeStateMachine(store);
            Assert.AreEqual(SlimeState.Slime, s.State);
            Assert.AreEqual(Forms.Slime, s.Form);
        }

        [Test]
        public void Mimic_start_takes_start_seconds_and_form_is_slime_during_the_action()
        {
            var s = new SlimeStateMachine(store);
            var started = new List<string>();
            s.MimicStarted += f => started.Add(f);
            var targets = new List<MonsterAI> { Make("mushroom") };
            Assert.IsTrue(s.TryBeginMimic("mushroom", targets));
            Assert.IsTrue(s.IsStartingMimic);
            Assert.AreEqual(Forms.Slime, s.Form, "동작 중 형태는 슬라임이다 (의심도 계산도 슬라임 배율)");
            s.Tick(d.Tuning.mimicStartSeconds - 0.1f, targets);
            Assert.AreEqual(SlimeState.Slime, s.State);
            Assert.IsEmpty(started);
            s.Tick(0.11f, targets);
            Assert.AreEqual(SlimeState.Mimicking, s.State);
            Assert.AreEqual("mushroom", s.Form);
            CollectionAssert.AreEqual(new[] { "mushroom" }, started);
        }

        [Test]
        public void Mimic_start_is_cancelled_without_release_event_when_target_becomes_suspicious()
        {
            var s = new SlimeStateMachine(store);
            int cancelled = 0, released = 0;
            s.MimicCancelled += () => cancelled++;
            s.Released += _ => released++;
            var m = Make("bear");
            var targets = new List<MonsterAI> { m };
            Assert.IsTrue(s.TryBeginMimic("bear", targets));
            s.Tick(0.3f, targets);
            m.AddSuspicion(d.Thresholds.suspicious);
            s.Tick(0.1f, targets);
            Assert.AreEqual(SlimeState.Slime, s.State);
            Assert.AreEqual(Forms.Slime, s.Form);
            Assert.IsFalse(s.IsStartingMimic);
            Assert.AreEqual(1, cancelled);
            Assert.AreEqual(0, released, "취소는 해제 이벤트가 아니다");
            Assert.AreEqual(AlertStage.Suspicious, m.Stage);
            Assert.IsFalse(m.WitnessedRelease);
        }

        [TestCase(30f)]
        [TestCase(61f)]
        [TestCase(100f)]
        public void Mimic_cannot_start_when_a_target_in_range_is_not_calm(float suspicion)
        {
            var s = new SlimeStateMachine(store);
            var m = Make("duck");
            m.AddSuspicion(suspicion);
            Assert.AreNotEqual(AlertStage.Calm, m.Stage);
            Assert.IsFalse(s.TryBeginMimic("duck", new List<MonsterAI> { m }));
            Assert.IsFalse(s.IsStartingMimic);
        }

        [Test]
        public void Release_is_handled_in_one_place_witness_and_hostility()
        {
            var s = new SlimeStateMachine(store);
            var targets = new List<MonsterAI>();
            s.TryBeginMimic("duck", targets);
            s.Tick(d.Tuning.mimicStartSeconds + 0.01f, targets);
            Assert.AreEqual(SlimeState.Mimicking, s.State);

            var seen = Make("duck"); var blocked = Make("duck"); var far = Make("duck"); var bear = Make("bear");
            bool? forcedFlag = null; int events = 0;
            s.Released += f => { forcedFlag = f; events++; };
            var witnesses = new[]
            {
                new ReleaseWitness(seen, 3f, true),
                new ReleaseWitness(blocked, 3f, false),
                new ReleaseWitness(far, d.Tuning.releaseRadius + 1f, true),
                new ReleaseWitness(bear, 5f, true),
            };
            Assert.IsTrue(s.Release(witnesses, forced: false));
            Assert.AreEqual(SlimeState.Slime, s.State);
            Assert.AreEqual(Forms.Slime, s.Form);
            Assert.AreEqual(1, events);
            Assert.AreEqual(false, forcedFlag);
            Assert.AreEqual(AlertStage.Hostile, seen.Stage);
            Assert.IsTrue(seen.WitnessedRelease);
            Assert.AreEqual(AlertStage.Suspicious, blocked.Stage);
            Assert.AreEqual(AlertStage.Calm, far.Stage);
            Assert.AreEqual(AlertStage.Hostile, bear.Stage);
        }

        [Test]
        public void Forced_release_goes_through_the_same_handling()
        {
            var s = new SlimeStateMachine(store);
            s.TryBeginMimic("bear", new List<MonsterAI>());
            s.Tick(d.Tuning.mimicStartSeconds + 0.01f, new List<MonsterAI>());
            var m = Make("duck");
            bool? forcedFlag = null;
            s.Released += f => forcedFlag = f;
            s.Release(new[] { new ReleaseWitness(m, 2f, true) }, forced: true);
            Assert.AreEqual(true, forcedFlag);
            Assert.AreEqual(AlertStage.Hostile, m.Stage);
            Assert.IsTrue(m.WitnessedRelease);
        }

        [Test]
        public void Release_when_not_mimicking_does_nothing()
        {
            var s = new SlimeStateMachine(store);
            var m = Make("duck");
            int events = 0; s.Released += _ => events++;
            Assert.IsFalse(s.Release(new[] { new ReleaseWitness(m, 1f, true) }, false));
            Assert.AreEqual(0, events);
            Assert.AreEqual(AlertStage.Calm, m.Stage);
        }

        [Test]
        public void Hostile_witness_propagates_to_group_after_release()
        {
            var s = new SlimeStateMachine(store);
            s.TryBeginMimic("bear", new List<MonsterAI>());
            s.Tick(d.Tuning.mimicStartSeconds + 0.01f, new List<MonsterAI>());
            var a = Make("duck"); var b = Make("duck");
            var g = new MonsterGroup(); g.Add(a); g.Add(b);
            s.Release(new[] { new ReleaseWitness(a, 2f, true) }, false);
            Assert.AreEqual(AlertStage.Hostile, b.Stage, "목격자의 적대가 무리에 전파된다");
        }
    }
}
