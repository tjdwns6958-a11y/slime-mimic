using System.Collections.Generic;
using NUnit.Framework;
using static Slime.Tests.TestData;

namespace Slime.Tests
{
    /// <summary>이해도 규칙 (02-핵심규칙.md 2-5, 11-4). 값은 데이터에서 읽고 핵심 리터럴(+5, 20, 40)은 단정한다.</summary>
    public class UnderstandingTests
    {
        DataStore store;
        UnderstandingStore u;

        [SetUp]
        public void SetUp() { store = NewStore(); u = new UnderstandingStore(store); }

        [Test]
        public void Data_matches_the_documented_literals()
        {
            var t = store.Current.Tuning;
            Assert.AreEqual(5f, t.observeGain);
            Assert.AreEqual(4f, t.observeSeconds);
            Assert.AreEqual(20f, t.observePerIndividualMax);
            Assert.AreEqual(40f, t.observePerSpeciesMax);
            Assert.AreEqual(5f, t.clickGain);
            Assert.AreEqual(10f, t.clickDistance);
            Assert.AreEqual(10f, t.mimicUnlockPercent);
        }

        [Test]
        public void Observing_four_seconds_in_a_row_gives_plus_5()
        {
            for (int i = 0; i < 399; i++) u.Observe("mushroom", "m1", 0.01f, true);
            Assert.AreEqual(0f, u.Get("mushroom"), "3.99초는 아직 아니다");
            u.Observe("mushroom", "m1", 0.011f, true);
            Assert.AreEqual(5f, u.Get("mushroom"), 1e-4f);
        }

        [Test]
        public void Observation_must_be_continuous_a_break_resets_the_four_seconds()
        {
            for (int i = 0; i < 300; i++) u.Observe("mushroom", "m1", 0.01f, true);
            u.Observe("mushroom", "m1", 0.01f, false);
            for (int i = 0; i < 300; i++) u.Observe("mushroom", "m1", 0.01f, true);
            Assert.AreEqual(0f, u.Get("mushroom"));
        }

        [Test]
        public void Observation_gain_repeats_every_four_seconds()
        {
            for (int i = 0; i < 800; i++) u.Observe("mushroom", "m1", 0.01f, true);
            Assert.AreEqual(10f, u.Get("mushroom"), 1e-3f);
        }

        [Test]
        public void One_individual_gives_at_most_20_from_observation()
        {
            for (int i = 0; i < 12000; i++) u.Observe("mushroom", "m1", 0.01f, true);   // 120초
            Assert.AreEqual(20f, u.Get("mushroom"), 1e-3f);
        }

        [Test]
        public void One_species_gives_at_most_40_from_observation()
        {
            foreach (var id in new[] { "m1", "m2", "m3" })
                for (int i = 0; i < 12000; i++) u.Observe("mushroom", id, 0.01f, true);
            Assert.AreEqual(40f, u.Get("mushroom"), 1e-3f);
        }

        [Test]
        public void Click_gives_plus_5_once_per_target()
        {
            Assert.IsTrue(u.TryClick("mushroom", "m1", 6f, true));
            Assert.AreEqual(5f, u.Get("mushroom"));
            Assert.IsFalse(u.TryClick("mushroom", "m1", 6f, true), "같은 대상은 한 번뿐");
            Assert.AreEqual(5f, u.Get("mushroom"));
        }

        [Test]
        public void Click_beyond_click_distance_or_without_sight_does_nothing_and_does_not_consume_the_target()
        {
            float far = store.Current.Tuning.clickDistance + 0.1f;
            Assert.IsFalse(u.TryClick("mushroom", "m1", far, true));
            Assert.IsFalse(u.TryClick("mushroom", "m1", 5f, false));
            Assert.AreEqual(0f, u.Get("mushroom"));
            Assert.IsTrue(u.TryClick("mushroom", "m1", store.Current.Tuning.clickDistance, true), "정확히 10m는 된다");
        }

        [Test]
        public void Two_mushroom_clicks_reach_mimic_unlock_at_10_percent()
        {
            Assert.IsFalse(u.CanMimic("mushroom"));
            u.TryClick("mushroom", "m1", 6f, true);
            u.TryClick("mushroom", "m2", 6f, true);
            Assert.AreEqual(10f, u.Get("mushroom"));
            Assert.IsTrue(u.CanMimic("mushroom"));
        }

        [Test]
        public void Clicks_are_not_limited_by_the_observation_caps()
        {
            for (int i = 0; i < 12000; i++) u.Observe("mushroom", "m1", 0.01f, true);
            for (int i = 0; i < 12000; i++) u.Observe("mushroom", "m2", 0.01f, true);
            Assert.AreEqual(40f, u.Get("mushroom"), 1e-3f);
            u.TryClick("mushroom", "m1", 5f, true);
            Assert.AreEqual(45f, u.Get("mushroom"), 1e-3f);
        }

        [Test]
        public void Value_is_capped_at_100_and_species_are_independent()
        {
            for (int i = 0; i < 20; i++) u.Add("mushroom", 10f);
            Assert.AreEqual(100f, u.Get("mushroom"));
            Assert.AreEqual(0f, u.Get("duck"));
        }

        [Test]
        public void Debug_add_of_10_raises_the_value_by_10()
        {
            u.Add("mushroom", store.Current.Tuning.debugUnderstandingGain);
            Assert.AreEqual(10f, u.Get("mushroom"));
        }

        [Test]
        public void Unlock_events_fire_once_when_the_threshold_table_is_crossed()
        {
            var fired = new List<string>();
            u.Unlocked += (sp, name) => fired.Add(sp + ":" + name);
            u.Add("mushroom", 9f);
            Assert.IsEmpty(fired);
            u.Add("mushroom", 1f);
            CollectionAssert.AreEquivalent(new[] { "mushroom:mimic", "mushroom:spore_heal" }, fired);
            fired.Clear();
            u.Add("mushroom", 1f);
            Assert.IsEmpty(fired, "이미 해금된 항목은 다시 알리지 않는다");
            u.Add("mushroom", 19f);
            CollectionAssert.AreEqual(new[] { "mushroom:spore_range" }, fired);
            Assert.IsTrue(u.IsUnlocked("mushroom", "spore_heal"));
            Assert.IsFalse(u.IsUnlocked("mushroom", "read_dialogue"));
        }

        [Test]
        public void Unlocks_follow_the_data_table_not_hard_coded_names()
        {
            var table = store.Current.Understanding.Get("mushroom");
            u.Add("mushroom", 100f);
            foreach (var e in table.entries) Assert.IsTrue(u.IsUnlocked("mushroom", e.unlock), e.unlock);
        }
    }
}
