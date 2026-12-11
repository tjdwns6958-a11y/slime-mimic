using System;
using System.Collections.Generic;
using System.Globalization;

namespace Slime
{
    /// <summary>
    /// 한 판 지표 수집기 (6단계, 11-6). 순수 C#. 규칙 코드는 바꾸지 않고 3~5단계가 이미 내보내는 이벤트(몬스터 단계 전환,
    /// 모방 시작, 체력 0, 종료 지점)에 구독만 해서 센다. 시간은 게임 시간(Tick의 dt 합)이다.
    ///
    /// 정의 (05절 6단계 착수 값에 같은 내용을 기록):
    /// - 의심 진입: 개체별 평온 → 의심 전환마다 1회. 해제 목격으로 평온 → 적대로 바로 뛴 개체도 1회(규칙으로 들어간 것).
    ///   전파로 따라 적대가 된 개체는 세지 않는다. 첫 모방 ❓ 스크립트는 단계 전환이 아니라 세지 않는다.
    /// - 첫 모방 시간: 판 시작부터 그 판의 첫 모방 시작 동작이 끝나 형태가 바뀐 순간까지 (없으면 -1).
    /// - 루프 겪음: 해제 목격으로 적대가 된 바로 그 개체가 적대 → 수색까지 갔는가 (후속 PR: 전파로 적대가 된 이웃이나 해제와 무관한 적대 개체의 수색은 세지 않는다).
    /// - 수색 뒤 재적대: 수색 → 적대 전환 횟수. 수색이 시간 끝으로 평온이 된 횟수는 따로 센다.
    /// - 사망: 체력 0(Died)만. F1 복귀는 사망이 아니다. 사망으로 판이 끝나지 않고 종료 지점(GoalReachedEvent)에서만 끝난다.
    /// </summary>
    public class RunMetrics
    {
        public static readonly string[] SpeciesIds = { "mushroom", "duck", "bear" };

        readonly GameSession session;
        readonly Dictionary<string, float> understandingAtStart = new Dictionary<string, float>();

        public float Elapsed { get; private set; }
        public bool Ended { get; private set; }
        public float FirstMimicSeconds { get; private set; } = -1f;
        public int SuspicionEntries { get; private set; }
        public bool LoopExperienced { get; private set; }
        public int RehostileAfterSearch { get; private set; }
        /// <summary>적대 → 수색 전환 횟수 (원인 무관, 참고용).</summary>
        public int HostileSearches { get; private set; }
        public int SearchesEndedCalm { get; private set; }
        public int Deaths { get; private set; }
        /// <summary>해제 목격으로 적대가 된 횟수 (판 요약의 "적대 경험").</summary>
        public int ReleaseHostiles { get; private set; }

        /// <summary>이 판에서 해제 목격으로 적대가 된 개체 (루프 겪음 판정용).</summary>
        readonly HashSet<MonsterAI> releaseHostileIndividuals = new HashSet<MonsterAI>();

        /// <summary>판이 끝난 순간 한 번.</summary>
        public event Action RunEnded;

        public RunMetrics(GameSession session)
        {
            this.session = session;
            session.Machine.MimicStarted += OnMimicStarted;
            session.Health.Died += OnDied;
            session.GoalReachedEvent += End;
            StartRun();
        }

        /// <summary>몬스터 한 마리의 단계 전환을 센다 (등록할 때 한 번).</summary>
        public void Track(MonsterAI m) { m.StageChanged += OnStageChanged; }

        public void Untrack(MonsterAI m) { m.StageChanged -= OnStageChanged; }

        /// <summary>새 판 시작: 모든 수치를 0으로 하고 이해도 기준선을 새로 잡는다 (구독은 유지).</summary>
        public void StartRun()
        {
            Elapsed = 0f;
            Ended = false;
            FirstMimicSeconds = -1f;
            SuspicionEntries = 0;
            LoopExperienced = false;
            RehostileAfterSearch = 0;
            HostileSearches = 0;
            SearchesEndedCalm = 0;
            Deaths = 0;
            ReleaseHostiles = 0;
            releaseHostileIndividuals.Clear();
            understandingAtStart.Clear();
            foreach (var id in SpeciesIds) understandingAtStart[id] = session.Understanding.Get(id);
        }

        public void Tick(float dt)
        {
            if (!Ended) Elapsed += dt;
        }

        /// <summary>이 판에서 종의 이해도가 오른 양 (%p).</summary>
        public float UnderstandingGain(string speciesId)
        {
            understandingAtStart.TryGetValue(speciesId, out float start);
            return session.Understanding.Get(speciesId) - start;
        }

        void End()
        {
            if (Ended) return;
            Ended = true;
            RunEnded?.Invoke();
        }

        void OnMimicStarted(string form)
        {
            if (Ended || FirstMimicSeconds >= 0f) return;
            FirstMimicSeconds = Elapsed;
        }

        void OnDied()
        {
            if (!Ended) Deaths++;
        }

        void OnStageChanged(MonsterAI m, AlertStage old, AlertStage now)
        {
            if (Ended) return;
            if (old == AlertStage.Calm && now == AlertStage.Suspicious) SuspicionEntries++;
            if (now == AlertStage.Hostile && old != AlertStage.Searching && old != AlertStage.Hostile && m.WitnessedRelease)
            {
                // 해제 목격으로 바로 적대 (전파로 따라온 개체는 WitnessedRelease가 꺼져 있다)
                ReleaseHostiles++;
                releaseHostileIndividuals.Add(m);
                if (old == AlertStage.Calm) SuspicionEntries++;
            }
            if (old == AlertStage.Hostile && now == AlertStage.Searching) { HostileSearches++; if (releaseHostileIndividuals.Contains(m)) LoopExperienced = true; }
            if (old == AlertStage.Searching && now == AlertStage.Hostile) RehostileAfterSearch++;
            if (old == AlertStage.Searching && now == AlertStage.Calm) SearchesEndedCalm++;
        }

        // ---- 기록 (CSV 한 줄) ----
        public const string CsvHeader = "label,seconds,firstMimicSeconds,suspicionEntries,releaseHostiles,loop,hostileSearches,rehostileAfterSearch,searchesEndedCalm,deaths,mushroomGain,duckGain,bearGain";

        public string CsvLine(string label)
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join(",", new[]
            {
                label,
                Elapsed.ToString("0.0", c),
                FirstMimicSeconds.ToString("0.0", c),
                SuspicionEntries.ToString(c),
                ReleaseHostiles.ToString(c),
                LoopExperienced ? "1" : "0",
                HostileSearches.ToString(c),
                RehostileAfterSearch.ToString(c),
                SearchesEndedCalm.ToString(c),
                Deaths.ToString(c),
                UnderstandingGain("mushroom").ToString("0.0", c),
                UnderstandingGain("duck").ToString("0.0", c),
                UnderstandingGain("bear").ToString("0.0", c),
            });
        }
    }
}
