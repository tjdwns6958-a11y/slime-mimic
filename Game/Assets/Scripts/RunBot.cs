using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 자동 완주 시험 플레이 봇 (6단계, 05절). 사람 입력 대신 코드로 이동(SlimeController.SetWorldMove), 클릭, 모방, 스킬, 해제를 호출해 한 판을 끝까지 간다.
    /// 규칙은 건드리지 않고 PlayerActor의 공개 동작만 쓴다. 판단은 상태(이해도, 형태, 장애물)만 보고 하므로 사망 복귀 뒤에도 이어 간다.
    /// 경로: 동굴 → 버섯 클릭 10% → 버섯 모방 → 해제 → 오리 클릭·관찰 10% → F4 60% → 오리 모방 → 길목 B·A 구간 통과(A에서 울음 신호)
    /// → 순찰 오리 시야 밖(곰 안전 관찰 지점)에서 해제 → 곰 클릭·관찰 10% → 곰 접근·모방 → 앞발 3회 → 통과 → z=91.
    /// 실수(quirk)는 시드마다 하나씩 넣어 해제 → 적대 → 수색 루프 경험이 생기게 한다. 봇의 소요 시간은 사람 플레이의 대리값이라 참고용이다.
    /// </summary>
    public class RunBot
    {
        [Flags] public enum Quirk { None = 0, MushroomReleaseInSight = 1, DuckReleaseInSight = 2, BearHesitate = 4, PatrolReleaseInSight = 8 }

        readonly PlayerActor actor;
        readonly SlimeController slime;
        readonly System.Random rng;
        readonly StringBuilder log = new StringBuilder();
        public readonly Quirk quirk;
        public readonly int seed;

        float clock;
        bool didMushroom, didDuck;
        Quirk quirksDone;
        bool Pending(Quirk q) => (quirk & q) != 0 && (quirksDone & q) == 0;
        void Done(Quirk q) { quirksDone |= q; }
        string lastPhase = "";

        /// <summary>봇이 이 시간(게임 시간, 초) 안에 못 끝내면 포기한다.</summary>
        public float TimeLimit = 900f;
        public bool GaveUp { get; private set; }
        public string GiveUpReason { get; private set; }
        public string Log => log.ToString();

        public RunBot(PlayerActor actor, int seed, Quirk quirk)
        {
            this.actor = actor;
            slime = actor.Controller;
            this.seed = seed;
            this.quirk = quirk;
            rng = new System.Random(seed * 7919 + 13);
        }

        GameSession Game => actor.Session;
        Vector3 Pos => slime.transform.position;

        // ---- 진행 ----
        public IEnumerator Run()
        {
            Note("시작 seed=" + seed + " quirk=" + quirk);
            while (!actor.Metrics.Ended)
            {
                if (clock > TimeLimit) { GiveUp("시간 한도 " + TimeLimit + "초"); break; }
                float before = clock;
                yield return Step();
                if (clock - before < 1e-4f) yield return Idle(0.05f);   // 한 단계가 시간을 쓰지 않았으면 한 프레임 이상 흘린다 (무한 루프 방지)
            }
            slime.SetWorldMove(Vector3.zero);
            Note("끝 ended=" + actor.Metrics.Ended + " clock=" + clock.ToString("0.0"));
        }

        void GiveUp(string reason) { GaveUp = true; GiveUpReason = reason; Note("포기: " + reason); }

        void Note(string s) { log.AppendLine("[" + clock.ToString("000.0") + "s] " + s); }

        void Phase(string name) { if (name != lastPhase) { lastPhase = name; Note("단계 " + name + " form=" + Game.Machine.Form + " pos=" + Pos.ToString("0.0") + " hp=" + Game.Health.Current.ToString("0")); } }

        IEnumerator Step()
        {
            var form = Game.Machine.Form;
            if (Game.Machine.IsStartingMimic) { yield return Idle(0.1f); yield break; }
            if (HostileThreatNearby()) { yield return Flee(); yield break; }
            if (form == Forms.Slime) yield return SlimePhase();
            else if (form == "mushroom") yield return MushroomPhase();
            else if (form == "duck") yield return DuckPhase();
            else if (form == "bear") yield return BearPhase();
            else yield return Idle(0.2f);
        }

        // ---- 슬라임 상태 ----
        IEnumerator SlimePhase()
        {
            var u = Game.Understanding;
            if (!didMushroom)
            {
                if (u.Get("mushroom") < 10f) { Phase("버섯 이해도"); yield return ClickMushrooms(); yield break; }
                Phase("버섯 모방");
                yield return TryBecome("mushroom", 40f);
                didMushroom = true;   // 40초 안에 못 되면 건너뛴다
                yield break;
            }
            if (!didDuck)
            {
                if (u.Get("duck") < 10f) { Phase("오리 이해도"); yield return GetDuckUnderstanding(); yield break; }
                if (u.Get("duck") < 60f) { actor.DebugDuckUnderstanding(); Note("F4: 오리 이해도 60%"); }
                Phase("오리 모방");
                yield return TryBecome("duck", 60f);
                if (Game.Machine.Form != "duck") didDuck = true;   // 못 되면 오리 구간을 슬라임으로 간다
                yield break;
            }
            bool broken = BreakableObstacle.All.All(o => o == null || o.IsBroken);
            if (broken) { Phase("통과"); yield return WalkTo(new Vector3(0f, 0f, 93f), 0.5f, 30f); yield break; }
            if (u.Get("bear") < 10f) { Phase("곰 이해도"); yield return GetBearUnderstanding(); yield break; }
            if (Pending(Quirk.BearHesitate)) { yield return BearHesitation(); yield break; }
            Phase("곰 모방");
            yield return TryBecome("bear", 60f);
        }

        IEnumerator ClickMushrooms()
        {
            var end = clock + 60f;
            while (clock < end && Game.Understanding.Get("mushroom") < 10f)
            {
                foreach (var m in Species("mushroom")) actor.TryClick(m);
                if (Game.Understanding.Get("mushroom") >= 10f) break;
                var near = Nearest("mushroom");
                if (Vector3.Distance(Pos, near.transform.position) > 6.5f) yield return WalkToward(near.transform.position, 6.4f, 4f);
                else yield return Idle(0.3f);
            }
            slime.SetWorldMove(Vector3.zero);
        }

        IEnumerator GetDuckUnderstanding()
        {
            // 무리를 10m 안, 감시 반경·시야 거리(8m) 밖에서 본다: 클릭 3마리(+15%)
            var end = clock + 90f;
            var spot = new Vector3(-1f, 0f, 44f);
            while (clock < end && Game.Understanding.Get("duck") < 10f)
            {
                if (Vector3.Distance(Pos, spot) > 1f && DuckZoneSouth(Pos)) { yield return WalkTo(spot, 0.8f, 20f); }
                else if (!DuckZoneSouth(Pos)) { yield return WalkTo(new Vector3(0f, 0f, 36f), 1f, 40f); yield return WalkTo(spot, 0.8f, 20f); }
                foreach (var d in Species("duck").Where(x => x.GetComponent<DuckBehavior>().flockId == 0)) actor.TryClick(d);
                if (Game.Understanding.Get("duck") >= 10f) break;
                // 클릭 거리 밖이면 8.3m까지만 가까이 간다
                var flock = Species("duck").Where(x => x.GetComponent<DuckBehavior>().flockId == 0 && !Clicked(x)).ToList();
                if (flock.Count > 0)
                {
                    var f = flock.OrderBy(x => Vector3.Distance(Pos, x.transform.position)).First();
                    float dist = Vector3.Distance(Pos, f.transform.position);
                    if (dist > 9.7f && NearestDuckDistance() > 8.6f) yield return WalkToward(f.transform.position, 9.3f, 3f);
                }
                yield return Idle(0.4f);
            }
            slime.SetWorldMove(Vector3.zero);
        }

        bool Clicked(MonsterBrain b) => false;   // 클릭은 한 곳당 1회라 거절당하면 그냥 넘어간다 (TryClick이 false)

        static bool DuckZoneSouth(Vector3 p) => p.z >= 38f && p.z <= 47f;

        float NearestDuckDistance()
        {
            float best = 1e9f;
            foreach (var d in Species("duck")) best = Mathf.Min(best, Vector3.Distance(Pos, d.transform.position));
            return best;
        }

        IEnumerator GetBearUnderstanding()
        {
            var bear = Nearest("bear");
            var spot = WorldLayout.BearObservePoint;
            var end = clock + 90f;
            while (clock < end && Game.Understanding.Get("bear") < 10f)
            {
                if (Vector3.Distance(Pos, spot) > 0.8f) { yield return WalkViaToObservePoint(); }
                actor.TryClick(bear);
                yield return Idle(0.5f);
            }
            slime.SetWorldMove(Vector3.zero);
            Note("곰 이해도 " + Game.Understanding.Get("bear").ToString("0"));
        }

        /// <summary>오리 지대 남쪽(오리에게서 9m 넘게)에서 오리가 모두 평온해질 때까지 기다린다 (최대 30초).</summary>
        IEnumerator WaitDucksCalm()
        {
            float end = clock + 30f;
            while (clock < end && Species("duck").Any(d => d.AI.Stage != AlertStage.Calm)) yield return Idle(0.5f);
        }

        IEnumerator WalkViaToObservePoint()
        {
            // 오리 지대를 동쪽 가장자리로 지난다 (수풀과 가림 바위를 피해서)
            if (Pos.z < 44f) { yield return WaitDucksCalm(); yield return WalkTo(new Vector3(5f, 0f, 44f), 1f, 30f); }
            if (Pos.z < 59f) yield return WalkTo(new Vector3(5.5f, 0f, 55f), 1f, 20f);
            if (Pos.z < 62f) yield return WalkTo(new Vector3(5.5f, 0f, 62.5f), 0.8f, 10f);
            yield return WalkTo(WorldLayout.BearObservePoint, 0.4f, 10f);
        }

        /// <summary>곰 앞 지연 (실수): 곰 정면 5m에서 몇 초 머문다.</summary>
        IEnumerator BearHesitation()
        {
            Done(Quirk.BearHesitate);
            Phase("곰 앞 지연 (실수)");
            var bear = Nearest("bear");
            float until = clock + 10f;
            while (clock < until && bear.AI.Stage == AlertStage.Calm)
            {
                var front = bear.transform.position + bear.transform.forward * 4f;
                front.x = Mathf.Clamp(front.x, -6f, 6f); front.z = Mathf.Clamp(front.z, 64f, 74f);
                yield return WalkTo(front, 0.5f, 1f);
            }
            slime.SetWorldMove(Vector3.zero);
            Note("곰 앞 지연 끝: 곰 단계=" + bear.AI.Stage + " 의심도=" + bear.AI.Suspicion.ToString("0") + " 거리=" + Vector3.Distance(Pos, bear.transform.position).ToString("0.0"));
        }

        // ---- 모방 ----
        IEnumerator TryBecome(string species, float maxSeconds)
        {
            float end = clock + maxSeconds;
            while (clock < end && Game.Machine.Form != species && !actor.Metrics.Ended)
            {
                if (HostileThreatNearby()) { yield return Flee(); continue; }
                var target = SpeciesNearestTo(species);
                if (target == null) break;
                if (species == "bear" && (Pos.z < 61.5f || target.AI.Stage != AlertStage.Calm))
                {
                    // 곰이 경계 중이거나 아직 멀다: 안전 관찰 지점으로 물러나 곰이 평온해질 때까지 기다린다
                    if (Pos.z < 61.5f) { yield return WaitDucksCalm(); yield return WalkViaToObservePoint(); }
                    else yield return WalkTo(WorldLayout.BearObservePoint, 0.4f, 8f);
                    float calmEnd = clock + 25f;
                    while (clock < calmEnd && target.AI.Stage != AlertStage.Calm && !HostileThreatNearby()) yield return Idle(0.5f);
                    continue;
                }
                float dist = Vector3.Distance(Pos, target.transform.position);
                if (dist > 3.6f)
                {
                    // 대상의 뒤쪽(시야 밖)으로 돌아 들어간다
                    Vector3 behind = target.transform.position - target.transform.forward * 2.6f;
                    behind.y = 0f;
                    yield return WalkToUntil(behind, 0.3f, 3f, () => Vector3.Distance(Pos, target.transform.position) <= 3.4f && Behind(target));
                    continue;
                }
                if (actor.NearestInMimicRange != null && !AllInRangeCalm()) { slime.SetWorldMove(Vector3.zero); yield return Idle(0.4f); continue; }
                if (!actor.TryMimic()) { yield return Idle(0.3f); continue; }
                Note("E: " + species + " 모방 시작 (거리 " + dist.ToString("0.0") + ")");
                float t = 0f;
                while (Game.Machine.Form != species && Game.Machine.IsStartingMimic && t < 2f) { yield return Idle(0.05f); t += 0.05f; }
                if (Game.Machine.Form == species) { Note(species + " 형태가 되었다"); yield break; }
                Note("모방 취소됨 (대상이 의심)");
                yield return Idle(1.0f + (float)rng.NextDouble());
            }
        }

        bool Behind(MonsterBrain m)
        {
            Vector3 to = Pos - m.transform.position; to.y = 0f;
            return Vector3.Angle(m.transform.forward, to) > 70f;   // 시야각 120도의 절반(60도)보다 넓게 벗어남
        }

        bool AllInRangeCalm()
        {
            foreach (var m in actor.Monsters)
                if (m != null && m.AI != null && Vector3.Distance(Pos, m.transform.position) <= DataHotReload.Store.Current.Tuning.mimicRange && m.AI.Stage != AlertStage.Calm) return false;
            return true;
        }

        // ---- 버섯 형태 ----
        IEnumerator MushroomPhase()
        {
            Phase("버섯 형태");
            if (Pending(Quirk.MushroomReleaseInSight))
            {
                Done(Quirk.MushroomReleaseInSight);
                // 버섯 앞(시야 안)으로 걸어 나가서 해제한다
                var m = Nearest("mushroom");
                float until = clock + 8f;
                while (clock < until && !m.CanSee(actor.Eye, slime.transform))
                {
                    Vector3 front = m.transform.position + m.transform.forward * 2.5f; front.y = 0f;
                    yield return WalkTo(front, 0.4f, 1f);
                }
                Note("실수: 버섯 시야 안에서 해제 (보임=" + m.CanSee(actor.Eye, slime.transform) + ")");
                actor.ReleaseMimic();
                yield break;
            }
            // 안전한 해제: 8m 안에서 시야가 닿는 몬스터가 없을 때 (최대 12초 기다리고, 그래도 안 되면 그대로 한다)
            float end = clock + 12f;
            while (clock < end && Witnessed()) yield return Idle(0.3f);
            Note("버섯 형태 해제 witnessed=" + Witnessed());
            actor.ReleaseMimic();
            yield return Idle(0.2f);
            didMushroom = true;
        }

        bool Witnessed()
        {
            var r = DataHotReload.Store.Current.Tuning.releaseRadius;
            foreach (var m in actor.Monsters)
            {
                if (m == null || m.AI == null) continue;
                if (Vector3.Distance(Pos, m.transform.position) <= r && m.CanSee(actor.Eye, slime.transform)) return true;
            }
            return false;
        }

        // ---- 오리 형태 ----
        IEnumerator DuckPhase()
        {
            Phase("오리 형태 길목");
            var u = Game.Understanding;
            if (Pos.z < 50.5f || Pos.x < -4f) yield return WalkTo(WorldLayout.PathSectionB, 0.6f, 30f);
            if (Pending(Quirk.DuckReleaseInSight) && Game.Machine.Form == "duck")
            {
                Done(Quirk.DuckReleaseInSight);
                float until = clock + 6f;
                while (clock < until && !Witnessed()) yield return Idle(0.3f);
                Note("실수: 오리 시야 안(B 구간)에서 해제 witnessed=" + Witnessed());
                actor.ReleaseMimic();
                didDuck = true;
                yield break;
            }
            yield return WalkTo(new Vector3(1.8f, 0f, 53.2f), 0.6f, 10f);
            yield return WalkTo(WorldLayout.PathSectionA, 0.6f, 10f);
            if (Game.Machine.Form != "duck") yield break;
            if (u.IsUnlocked("duck", "call_signal")) { actor.UseSkill(); Note("울음 신호 (A 구간) " + actor.LastSkillResult); }
            if (Pending(Quirk.PatrolReleaseInSight))
            {
                Done(Quirk.PatrolReleaseInSight);
                float uw = clock + 8f;
                while (clock < uw && !Witnessed()) yield return Idle(0.3f);
                Note("실수: 오리 시야 안(A 구간)에서 해제");
                actor.ReleaseMimic();
                didDuck = true;
                yield break;
            }
            yield return WalkTo(new Vector3(4.5f, 0f, 59.5f), 0.6f, 10f);
            yield return WalkTo(new Vector3(4.5f, 0f, 62.5f), 0.6f, 10f);
            yield return WalkTo(WorldLayout.BearObservePoint, 0.4f, 10f);
            float end = clock + 10f;
            while (clock < end && Witnessed() && Game.Machine.Form == "duck") yield return Idle(0.3f);
            Note("오리 형태 해제 witnessed=" + Witnessed());
            actor.ReleaseMimic();
            didDuck = true;
            yield return Idle(0.2f);
        }

        // ---- 곰 형태 ----
        IEnumerator BearPhase()
        {
            Phase("곰 형태");
            var obs = BreakableObstacle.All.FirstOrDefault(o => o != null && !o.IsBroken);
            if (obs != null)
            {
                yield return WalkTo(new Vector3(0f, 0f, 73.4f), 0.4f, 20f);
                int guard = 0;
                while (obs != null && !obs.IsBroken && Game.Machine.Form == "bear" && guard++ < 12)
                {
                    bool used = actor.UseSkill();
                    Note("앞발 " + (used ? "사용" : "거부 " + actor.LastSkillResult) + " 장애물 " + obs.Rules.Current.ToString("0"));
                    yield return Idle(1.05f);
                }
            }
            if (Game.Machine.Form != "bear") yield break;
            yield return WalkTo(new Vector3(0f, 0f, 93f), 0.5f, 30f);
        }

        // ---- 위협 피하기 ----
        bool HostileThreatNearby()
        {
            foreach (var m in actor.Monsters)
            {
                if (m == null || m.AI == null || m.speciesId == "mushroom") continue;
                if (m.AI.Stage == AlertStage.Hostile && Vector3.Distance(Pos, m.transform.position) < 9f) return true;
            }
            return false;
        }

        IEnumerator Flee()
        {
            Phase("도주");
            // 오리가 쫓으면 오리 지대 남쪽(z 32)까지, 곰이 쫓으면 앞마당 밖 오리 지대 쪽(z 54)까지 간다 (몬스터는 자기 구역 밖으로 못 나온다: 9m 넘게 벗어나야 위협이 끝난다)
            bool bearThreat = Pos.z >= 63f;
            Vector3 exit = bearThreat ? new Vector3(6f, 0f, 54f) : new Vector3(0f, 0f, 32f);
            float end = clock + 8f;
            while (clock < end && HostileThreatNearby())
            {
                // 가림 바위(z 61.4, x -3~3)를 돌아 나온다
                if (Pos.z > 61f && Pos.z < 64f && Mathf.Abs(Pos.x) < 4f) { yield return WalkToUntil(new Vector3(4.8f, 0f, Pos.z), 0.4f, 2f, null); yield return WalkToUntil(new Vector3(4.8f, 0f, 59.5f), 0.4f, 2f, null); }
                yield return WalkToUntil(exit, 0.5f, 0.5f, null);
            }
            slime.SetWorldMove(Vector3.zero);
        }

        // ---- 도우미 ----
        IEnumerable<MonsterBrain> Species(string id) => actor.Monsters.Where(m => m != null && m.AI != null && m.speciesId == id);

        MonsterBrain Nearest(string id) => Species(id).OrderBy(m => Vector3.Distance(Pos, m.transform.position)).First();

        MonsterBrain SpeciesNearestTo(string id)
        {
            var list = Species(id);
            if (id == "duck") list = list.Where(m => m.GetComponent<DuckBehavior>().flockId == 0);   // 무리 오리 (순찰 오리가 아닌)
            return list.OrderBy(m => Vector3.Distance(Pos, m.transform.position)).FirstOrDefault();
        }

        IEnumerator Idle(float seconds)
        {
            slime.SetWorldMove(Vector3.zero);
            float t = 0f;
            while (t < seconds) { yield return null; float dt = Time.deltaTime; t += dt; clock += dt; }
        }

        IEnumerator WalkTo(Vector3 target, float tol, float timeout) => WalkToUntil(target, tol, timeout, null);

        IEnumerator WalkToward(Vector3 target, float stopDistance, float timeout) =>
            WalkToUntil(target, 0.1f, timeout, () => Vector3.Distance(Pos, target) <= stopDistance);

        IEnumerator WalkToUntil(Vector3 target, float tol, float timeout, Func<bool> stop)
        {
            float t = 0f;
            target.y = 0f;
            while (t < timeout && !actor.Metrics.Ended)
            {
                Vector3 to = target - Pos; to.y = 0f;
                if (to.magnitude <= tol) break;
                if (stop != null && stop()) break;
                slime.SetWorldMove(to);
                yield return null;
                float dt = Time.deltaTime; t += dt; clock += dt;
                if (Game.Machine.IsStartingMimic) break;
            }
            slime.SetWorldMove(Vector3.zero);
            if (t <= 0f) { yield return null; clock += Time.deltaTime; }   // 이미 도착했어도 한 프레임은 흘린다 (호출하는 쪽 루프가 멈추지 않게)
        }
    }
}
