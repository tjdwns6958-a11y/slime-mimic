using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Slime
{
    /// <summary>
    /// 플레이어를 GameSession(순수 C# 규칙)에 연결하는 얇은 MonoBehaviour (3단계).
    /// 매 프레임: 몬스터 감지(Observation 갱신) → 이해도 관찰 → 세션 틱 → 속도와 형태 표시. 입력(SlimeInput)과 자동 시나리오 시험은 아래 공개 메서드를 부른다.
    /// 규칙은 모두 GameSession 안에 있고 여기에는 거리·시야 계산과 표시 연결만 있다.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(SlimeController))]
    public class PlayerActor : MonoBehaviour
    {
        public GameSession Session { get; private set; }
        public SlimeController Controller { get; private set; }
        /// <summary>플레이어가 지금 내는 소음 (감지의 소음 슬롯). 버섯 스킬은 소음이 없어 3단계에서는 늘 없음이다.</summary>
        public NoiseLevel Noise = NoiseLevel.None;
        /// <summary>포자 회복 표시용 재질 (씬 생성기가 채운다).</summary>
        public Material sporeMaterial;
        /// <summary>울음 신호 표시용 재질 (씬 생성기가 채운다).</summary>
        public Material callMaterial;
        /// <summary>앞발 공격 표시용 재질 (씬 생성기가 채운다).</summary>
        public Material pawMaterial;
        /// <summary>마지막 스킬 사용 결과와 거부 안내 문구를 보이는 시각 (HUD가 본다).</summary>
        public SkillResult LastSkillResult { get; private set; } = SkillResult.Used;
        public float SkillMessageUntil { get; private set; }
        /// <summary>마지막으로 시작한 모방 범위 안 몬스터 수와 가장 가까운 개체 (HUD와 시험이 본다).</summary>
        public MonsterBrain NearestInMimicRange { get; private set; }

        public IReadOnlyList<MonsterBrain> Monsters => monsters;

        readonly List<MonsterBrain> monsters = new List<MonsterBrain>();
        readonly Dictionary<MonsterAI, MonsterBrain> byAI = new Dictionary<MonsterAI, MonsterBrain>();
        readonly Dictionary<MonsterBrain, ClickHighlight> highlights = new Dictionary<MonsterBrain, ClickHighlight>();
        readonly List<MonsterAI> inRange = new List<MonsterAI>();
        FormVisual visual;
        bool started;

        public Vector3 Eye => transform.position + Vector3.up * 0.5f;

        void Awake()
        {
            Controller = GetComponent<SlimeController>();
            visual = GetComponent<FormVisual>();
            Session = new GameSession(DataHotReload.Store);
            Metrics = new RunMetrics(Session);
            Metrics.RunEnded += OnRunEnded;
            Session.Health.Died += OnDiedAfterRunEnded;   // 구독 순서가 중요: 세션 복귀와 지표 사망 집계(Ended 중이면 세지 않음)보다 뒤
            Session.WitnessProvider = BuildWitnesses;
            Session.ReturnedToCheckpoint += OnReturned;
            Session.Machine.MimicStarted += form => visual?.SetForm(form, DataHotReload.Store.Current.Tuning.transformSeconds);
            Session.Machine.Released += _ => visual?.SetForm(Forms.Slime, DataHotReload.Store.Current.Tuning.transformSeconds);
            Session.FirstMimicEvent += OnFirstMimic;
        }

        void Start()
        {
            started = true;
            // 순서 고정: 전파는 등록 순서로 돈다 (FindObjectsByType 순서는 보장되지 않는다)
            var found = FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None);
            // 등록 순서는 MonsterBrain.TickOrder와 같은 규칙(id 순, 같으면 이름 순)이다. 둘은 함께 바꾼다.
            System.Array.Sort(found, (a, b) => { int c = string.CompareOrdinal(a.Id, b.Id); return c != 0 ? c : string.CompareOrdinal(a.name, b.name); });
            foreach (var b in found) Register(b);
        }

        /// <summary>몬스터를 감지와 규칙 대상에 등록한다 (이미 등록돼 있으면 무시).</summary>
        public void Register(MonsterBrain b)
        {
            if (monsters.Contains(b)) return;
            monsters.Add(b);
            var hl = b.GetComponent<ClickHighlight>();
            if (hl == null) hl = b.gameObject.AddComponent<ClickHighlight>();   // 11-2 윤곽선 강조: 씬을 고치지 않고 런타임에 붙인다
            highlights[b] = hl;
            if (b.AI == null) return;   // Awake 전이면 시작 때 다시 등록된다
            byAI[b.AI] = b;
            Session.AddMonster(b.AI);
            Metrics.Track(b.AI);
        }

        void OnDestroy()
        {
            foreach (var b in monsters) if (b != null && b.AI != null) { Session.Monsters.Remove(b.AI); Metrics.Untrack(b.AI); }
        }

        /// <summary>한 판 지표 (6단계). 이벤트 구독으로만 센다.</summary>
        public RunMetrics Metrics { get; private set; }
        /// <summary>한 판이 끝날 때 지표를 Game/Builds/Metrics/run-*.csv에 남길까 (배치 모드의 시험에서는 끈다).</summary>
        public static bool WriteRunCsv = true;

        /// <summary>요약 화면(판 종료) 중에 체력이 0이 되면 새 판으로 처리한다 (복귀만 하고 요약이 동굴 위에 남는 어긋남 방지).</summary>
        void OnDiedAfterRunEnded() { if (Metrics.Ended) RestartRun(); }

        void OnRunEnded()
        {
            if (!WriteRunCsv || Application.isBatchMode) return;
            try
            {
                string root = Application.isEditor ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Metrics"))
                                                   : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Metrics"));
                Directory.CreateDirectory(root);
                string file = Path.Combine(root, "run-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                File.WriteAllText(file, RunMetrics.CsvHeader + "\n" + Metrics.CsvLine("run") + "\n");
            }
            catch (System.Exception e) { Debug.LogWarning("한 판 기록을 쓰지 못했다: " + e.Message); }
        }

        /// <summary>
        /// 새 판 시작 (종료 요약 화면에서 F1): 체크포인트로 돌아가 몬스터를 초기화하고(이해도는 유지), 깬 장애물을 되살리고, 지표를 0으로 한다.
        /// 판 중의 F1과 사망 복귀(DebugReturn)는 5단계 그대로 깬 길을 유지한다.
        /// </summary>
        public void RestartRun()
        {
            Session.ReturnToCheckpoint();
            foreach (var o in BreakableObstacle.All) if (o != null) o.Revive();
            Metrics.StartRun();
        }

        void Update()
        {
            if (!started) return;
            var d = DataHotReload.Store.Current;
            float dt = Time.deltaTime;
            string form = Session.Machine.Form;
            // 소음 슬롯: 직접 지정한 값과 스킬이 내는 소음 중 큰 쪽
            var noise = (NoiseLevel)Mathf.Max((int)Noise, (int)Session.CurrentNoise);
            bool callSignal = Session.CallSignal.Active;

            inRange.Clear();
            NearestInMimicRange = null;
            float best = float.MaxValue;
            foreach (var b in monsters)
            {
                if (b == null || b.AI == null) continue;
                b.Sense(transform, form, noise, monsters, dt, callSignal);
                float dist = Vector3.Distance(transform.position, b.transform.position);
                if (dist <= d.Tuning.mimicRange)
                {
                    inRange.Add(b.AI);
                    if (dist < best) { best = dist; NearestInMimicRange = b; }
                }
                bool inClickSight = Session.Machine.State == SlimeState.Slime && dist <= d.Tuning.clickDistance && !MonsterBrain.Blocked(Eye, b.Eye, transform);
                ObserveForUnderstanding(b, dist, dt, inClickSight);
                if (highlights.TryGetValue(b, out var hl)) hl.Set(inClickSight && !Session.Understanding.HasClicked(b.speciesId, b.Id));
            }

            Session.Tick(dt, inRange);
            Session.CheckGoal(transform.position.z, WorldLayout.GoalZ);
            Metrics.Tick(dt);
            Controller.CurrentSpeed = Session.CurrentSpeed;
            if (visual != null) visual.Squish = Session.Machine.IsStartingMimic;
        }

        void ObserveForUnderstanding(MonsterBrain b, float dist, float dt, bool seen)
        {
            bool outsideVigilance = dist > b.AI.Species.vigilanceRadius;
            Session.Understanding.Observe(b.speciesId, b.Id, dt, seen && outsideVigilance);
        }

        // ---- 입력이 부르는 동작 ----

        /// <summary>생태 발견 클릭. 대상까지 10m 이내이고 시야가 막히지 않았을 때 한 곳당 1회 이해도 +5.</summary>
        public bool TryClick(MonsterBrain b)
        {
            if (b == null) return false;
            float dist = Vector3.Distance(transform.position, b.transform.position);
            bool inSight = !MonsterBrain.Blocked(Eye, b.Eye, transform);
            return Session.Understanding.TryClick(b.speciesId, b.Id, dist, inSight);
        }

        /// <summary>마우스 위치의 몬스터를 골라 클릭한다 (화면에서 가장 가까운 개체, 최대 pickPixels).</summary>
        public bool ClickAt(Vector2 screenPosition, float pickPixels = 90f)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            MonsterBrain best = null;
            float bestPx = pickPixels;
            foreach (var b in monsters)
            {
                if (b == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(b.transform.position + Vector3.up * 0.6f);
                if (sp.z <= 0f) continue;
                float px = Vector2.Distance(screenPosition, sp);
                if (px < bestPx) { bestPx = px; best = b; }
            }
            return TryClick(best);
        }

        /// <summary>E: 4m 안 가장 가까운 개체의 종으로 모방을 시작한다.</summary>
        public bool TryMimic() => Session.TryStartMimic(NearestInMimicRange != null ? NearestInMimicRange.AI : null, inRange);

        /// <summary>Q: 모방 해제 (목격자 처리 포함).</summary>
        public bool ReleaseMimic() => Session.Release(false);

        /// <summary>F: 현재 형태의 스킬 (버섯 포자 회복, 오리 울음 신호, 곰 앞발 공격). 거부되면 사유를 HUD 안내용으로 남긴다.</summary>
        public bool UseSkill()
        {
            var r = Session.UseSkill();
            LastSkillResult = r;
            if (r == SkillResult.Used)
            {
                string form = Session.Machine.Form;
                if (form == CallSignal.FormId) SporePuff.Spawn(transform.position + Vector3.up * 0.9f, callMaterial != null ? callMaterial : sporeMaterial, 3f);   // 울음 신호 표시
                else if (form == PawAttack.FormId) PawStrike();
                else SporePuff.Spawn(transform.position + Vector3.up * 0.8f, sporeMaterial, 1.2f);   // 포자 회복 표시
            }
            else if (r == SkillResult.Locked || r == SkillResult.Cooldown) SkillMessageUntil = Time.time + 2.5f;
            return r == SkillResult.Used;
        }

        /// <summary>앞발 공격의 효과: 반경 pawRadius 안 가장 가까운 부서지는 장애물에 pawDamage (없으면 허공 앞발, 소음만 난다).</summary>
        void PawStrike()
        {
            var t = DataHotReload.Store.Current.Tuning;
            var target = BreakableObstacle.Nearest(transform.position, t.pawRadius);
            if (target != null) target.Hit(t.pawDamage);
            LastPawTarget = target;
            SporePuff.Spawn(transform.position + transform.forward * 0.9f + Vector3.up * 0.5f, pawMaterial != null ? pawMaterial : sporeMaterial, 1.6f);   // 앞발 표시
        }

        /// <summary>마지막 앞발 공격이 맞춘 장애물 (허공이면 null, 시험이 본다).</summary>
        public BreakableObstacle LastPawTarget { get; private set; }

        /// <summary>F2: 버섯 이해도 +10 (디버그).</summary>
        public void DebugAddUnderstanding() => Session.Understanding.Add("mushroom", DataHotReload.Store.Current.Tuning.debugUnderstandingGain);

        /// <summary>F4: 오리 이해도를 60%로 (디버그, 4-8의 디버그 이해도). 이미 60% 이상이면 그대로.</summary>
        public float DebugDuckTarget
        {
            get
            {
                float p = Session.Understanding.UnlockPercent(CallSignal.FormId, CallSignal.SkillId);   // 울음 신호 해금 이해도 (understanding.json)
                return p < 0f ? 60f : p;
            }
        }
        public void DebugDuckUnderstanding() => Session.Understanding.Add("duck", Mathf.Max(0f, DebugDuckTarget - Session.Understanding.Get("duck")));

        /// <summary>F3: 피해 10 (디버그, 3단계에는 피해원이 없다).</summary>
        public void DebugDamage() => Session.Health.Damage(DataHotReload.Store.Current.Tuning.debugDamage);

        /// <summary>F1: 체크포인트 복귀 (체력 0과 같은 경로).</summary>
        public void DebugReturn() { if (Metrics.Ended) RestartRun(); else Session.ReturnToCheckpoint(); }

        // ---- 연결 ----
        IEnumerable<ReleaseWitness> BuildWitnesses()
        {
            var list = new List<ReleaseWitness>(monsters.Count);
            bool inCave = WorldLayout.InCave(transform.position);
            foreach (var b in monsters)
            {
                if (b == null || b.AI == null) continue;
                float dist = Vector3.Distance(transform.position, b.transform.position);
                list.Add(new ReleaseWitness(b.AI, dist, !inCave && b.CanSee(Eye, transform)));
            }
            return list;
        }

        void OnReturned()
        {
            Controller.ReturnToCheckpoint();
            foreach (var b in monsters) if (b != null) b.ResetSenses();
            visual?.SetForm(Forms.Slime, 0f);
        }

        void OnFirstMimic(string speciesId)
        {
            // 11-2: 첫 변신 직후 그 종 머리 위에 ❓ 한 번. 의심도 지표와 무관한 스크립트 연출.
            foreach (var b in monsters)
            {
                if (b == null || b.speciesId != speciesId) continue;
                var icon = b.GetComponent<MonsterIconView>();
                if (icon != null) icon.ShowScripted(QuestionGlyph.Text, QuestionGlyph.Color, 2.5f);
            }
            ScriptedQuestionCount++;
        }

        /// <summary>첫 모방 ❓ 이벤트가 일어난 횟수 (시험용, 정상은 0 또는 1).</summary>
        public int ScriptedQuestionCount { get; private set; }
    }

    /// <summary>❓ 표시 글자. 기본 폰트에 이모지가 없으면 눈에 띄는 색의 물음표로 대신한다.</summary>
    public static class QuestionGlyph
    {
        public static string Text => HasEmoji ? "\u2753" : "?";
        public static Color Color => HasEmoji ? Color.white : new Color(1f, 0.35f, 0.85f);

        static bool? hasEmoji;
        static bool HasEmoji
        {
            get
            {
                if (hasEmoji == null)
                {
                    var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    hasEmoji = f != null && f.HasCharacter('\u2753');
                }
                return hasEmoji.Value;
            }
        }
    }
}
