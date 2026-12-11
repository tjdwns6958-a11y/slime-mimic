using UnityEngine;

namespace Slime
{
    /// <summary>
    /// IMGUI HUD (착수 값): 체력 막대, 버섯 이해도 막대(10/30/60/100 눈금), 현재 형태, 조작 안내, 체력 50% 미만 붉은 비네팅.
    /// 기본 IMGUI 글꼴에 한글이 없어 글자는 영문으로 둔다. 표시만 하고 규칙은 PlayerActor/GameSession에 있다.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        PlayerActor actor;
        Texture2D vignette;
        GUIStyle label, small, msg, endMsg, summaryTitle, objStyle, markStyle;

        void Awake()
        {
            vignette = MakeVignette(128);
        }

        void OnDestroy() { if (vignette != null) Destroy(vignette); }

        PlayerActor Actor
        {
            get
            {
                if (actor == null) actor = FindFirstObjectByType<PlayerActor>();
                return actor;
            }
        }

        void OnGUI()
        {
            var a = Actor;
            if (a == null || a.Session == null) return;
            var s = a.Session;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                label.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                small.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            }

            float warn = s.Health.WarningIntensity;
            if (warn > 0f)
            {
                GUI.color = new Color(1f, 0f, 0f, Mathf.Lerp(0.35f, 0.9f, warn));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette);
                GUI.color = Color.white;
            }

            // 체력 막대
            const float x = 20f, w = 260f;
            GUI.Label(new Rect(x, 14, 200, 24), "HP " + Mathf.CeilToInt(s.Health.Current) + " / " + Mathf.CeilToInt(s.Health.Max), label);
            Bar(new Rect(x, 40, w, 18), s.Health.Ratio, s.Health.IsWarning ? new Color(0.9f, 0.2f, 0.2f) : new Color(0.3f, 0.85f, 0.4f));
            Tick(new Rect(x, 40, w, 18), s.Health.Max > 0 ? DataHotReload.Store.Current.Tuning.forceReleaseHealthRatio : 0f);

            // 버섯 이해도 막대
            float u = s.Understanding.Get("mushroom");
            GUI.Label(new Rect(x, 66, 260, 24), "Mushroom understanding " + Mathf.FloorToInt(u) + "%", label);
            var ur = new Rect(x, 92, w, 14);
            Bar(ur, u / 100f, new Color(0.9f, 0.45f, 0.3f));
            foreach (var p in new[] { 10f, 30f, 60f, 100f }) Tick(ur, p / 100f);
            var unlocks = s.Understanding.IsUnlocked("mushroom", "mimic") ? "mimic OK" : "mimic at 10%";
            if (s.Understanding.IsUnlocked("mushroom", "spore_heal")) unlocks += " | F: spore heal";
            GUI.Label(new Rect(x, 108, 320, 22), unlocks, small);

            // 오리 이해도 막대 (10/30/60/100 눈금)
            float du = s.Understanding.Get("duck");
            GUI.Label(new Rect(x, 134, 260, 24), "Duck understanding " + Mathf.FloorToInt(du) + "%", label);
            var dr = new Rect(x, 160, w, 14);
            Bar(dr, du / 100f, new Color(0.95f, 0.8f, 0.25f));
            foreach (var p in new[] { 10f, 30f, 60f, 100f }) Tick(dr, p / 100f);
            var duckUnlocks = s.Understanding.IsUnlocked("duck", "mimic") ? "mimic OK" : "mimic at 10%";
            if (s.Understanding.IsUnlocked("duck", "read_dialogue")) duckUnlocks += " | read dialogue (30%)";
            if (s.Understanding.IsUnlocked("duck", "call_signal")) duckUnlocks += " | F: call signal";
            GUI.Label(new Rect(x, 176, 420, 22), duckUnlocks, small);

            // 곰 이해도 막대 (10/30/60/100 눈금)
            float bu = s.Understanding.Get("bear");
            GUI.Label(new Rect(x, 202, 260, 24), "Bear understanding " + Mathf.FloorToInt(bu) + "%", label);
            var br = new Rect(x, 228, w, 14);
            Bar(br, bu / 100f, new Color(0.6f, 0.4f, 0.25f));
            foreach (var p in new[] { 10f, 30f, 60f, 100f }) Tick(br, p / 100f);
            var bearUnlocks = s.Understanding.IsUnlocked("bear", "mimic") ? "mimic OK" : "mimic at 10%";
            if (s.Understanding.IsUnlocked("bear", "paw_attack")) bearUnlocks += " | F: paw attack";
            GUI.Label(new Rect(x, 244, 420, 22), bearUnlocks, small);

            // 현재 형태
            string form = s.Machine.IsStartingMimic ? "Slime (mimicking...)" : s.Machine.Form == Forms.Slime ? "Slime" : "Form: " + s.Machine.Form;
            if (s.Spore.Active) form += "  [spore heal " + s.Spore.Remaining.ToString("0.0") + "s]";
            if (s.CallSignal.Active) form += "  [call signal " + s.CallSignal.Remaining.ToString("0.0") + "s]";
            else if (s.CallSignal.CooldownRemaining > 0f && s.Machine.Form == CallSignal.FormId) form += "  [call cooldown " + s.CallSignal.CooldownRemaining.ToString("0.0") + "s]";
            if (s.Paw.Active) form += "  [paw noise " + s.Paw.NoiseRemaining.ToString("0.0") + "s]";
            else if (s.Paw.CooldownRemaining > 0f && s.Machine.Form == PawAttack.FormId) form += "  [paw cooldown " + s.Paw.CooldownRemaining.ToString("0.0") + "s]";
            GUI.Label(new Rect(x, 270, 520, 24), form, label);

            // 스킬 거부 안내 (한글 글꼴이 필요해 OS 글꼴을 쓴다)
            if (Time.time < a.SkillMessageUntil)
            {
                if (msg == null)
                {
                    msg = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, font = KoreanFont.Get() };
                    msg.normal.textColor = new Color(1f, 0.9f, 0.4f);
                }
                GUI.Label(new Rect(x, 298, 760, 28), SkillMessage(a.LastSkillResult, s.Machine.Form, s), msg);
            }

            DrawObjective(a, s);

            // 한 판 종료 요약 화면 (6단계, 11-5): 판이 끝나면 기록을 보이고 F1로 처음부터 다시 시작한다
            if (a.Metrics != null && a.Metrics.Ended) DrawSummary(a.Metrics);

            GUI.Label(new Rect(x, Screen.height - 44, 1200, 24),
                "WASD move | Left click: inspect (10m) | E mimic (4m) | Q release | F skill | F1 return | F2 +10% mushroom | F3 -10 HP | F4 duck 60%", small);
        }

        // 목표 안내 (사용자 평가 "목표가 안 보임" 대응): 화면 위 가운데에 지금 할 일, 목표 위치에 표식이나 방향 화살표
        void DrawObjective(PlayerActor a, GameSession s)
        {
            bool broken = false;
            foreach (var o in BreakableObstacle.All) if (o != null && o.IsBroken) { broken = true; break; }
            var step = ObjectiveGuide.Compute(a.transform.position.z, broken, s.GoalReached, s, WorldLayout.ObjectiveZones);
            if (step == ObjectiveStep.Done) return;
            if (objStyle == null)
            {
                objStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, font = KoreanFont.Get(), alignment = TextAnchor.MiddleCenter, wordWrap = true };
                objStyle.normal.textColor = new Color(1f, 0.95f, 0.5f);
                markStyle = new GUIStyle(objStyle) { fontSize = 40 };
            }
            string text = "목표 " + ObjectiveGuide.Number(step) + "/" + ObjectiveGuide.Total + "   " + ObjectiveGuide.Text(step);
            float w = Mathf.Min(980f, Screen.width - 480f);   // 왼쪽 이해도 막대(약 440px)를 피한다
            var panel = new Rect(Mathf.Max((Screen.width - w) * 0.5f, 460f), 12f, w, 60f);
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(panel, text, objStyle);

            var cam = Camera.main;
            if (cam == null) return;
            var target = WorldLayout.ObjectiveTarget(step) + Vector3.up * 1.5f;
            // 버섯·곰 모방 단계는 고정 위치 대신 가장 가까운 그 종을 가리킨다
            string near = step == ObjectiveStep.ObserveMushroom || step == ObjectiveStep.MimicMushroom ? "mushroom" : step == ObjectiveStep.MimicBear ? "bear" : null;
            if (near != null)
            {
                float best = float.MaxValue;
                foreach (var b in a.Monsters)
                {
                    if (b == null || b.speciesId != near) continue;
                    float dd = (b.transform.position - a.transform.position).sqrMagnitude;
                    if (dd < best) { best = dd; target = b.transform.position + Vector3.up * 1.5f; }
                }
            }
            var sp = cam.WorldToScreenPoint(target);
            var gui = new Vector2(sp.x, Screen.height - sp.y);
            const float margin = 60f;
            bool onScreen = sp.z > 0f && gui.x > margin && gui.x < Screen.width - margin && gui.y > margin + 50f && gui.y < Screen.height - margin;
            if (onScreen)
            {
                float bob = Mathf.Sin(Time.time * 4f) * 8f;
                GUI.Label(new Rect(gui.x - 30f, gui.y - 60f + bob, 60f, 50f), "▼", markStyle);
                return;
            }
            // 화면 밖: 화면 중심(슬라임) 둘레 원 위에 목표 쪽 화살표 (가장자리는 왼쪽 위 HUD와 겹친다)
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var dir = gui - center;
            if (sp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            dir.Normalize();
            var pos = center + dir * Mathf.Min(Screen.width, Screen.height) * 0.4f;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f;   // "▲"는 위(-y)를 가리킨다
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, pos);
            GUI.Label(new Rect(pos.x - 30f, pos.y - 25f, 60f, 50f), "▲", markStyle);
            GUI.matrix = m;
        }

        /// <summary>한 판 요약 화면의 줄들 (제목, 소요 시간, 의심 횟수, 적대 경험, 사망 수, 이해도 변화, 안내). 시험도 이 줄을 본다.</summary>
        public static string[] SummaryLines(RunMetrics m)
        {
            int total = Mathf.RoundToInt(m.Elapsed);
            string hostile = m.ReleaseHostiles > 0
                ? "해제 적대 " + m.ReleaseHostiles + "회" + (m.LoopExperienced ? ", 수색까지 겪음" : "") + (m.RehostileAfterSearch > 0 ? ", 재적대 " + m.RehostileAfterSearch + "회" : "")
                : "없음";
            return new[]
            {
                "한 판 종료: 곰 영역을 통과했다",
                "소요 시간   " + (total / 60) + "분 " + (total % 60).ToString("00") + "초",
                "의심 이상 진입   " + m.SuspicionEntries + "회",
                "적대 경험   " + hostile,
                "사망   " + m.Deaths + "회",
                "이해도 변화   버섯 +" + Mathf.RoundToInt(m.UnderstandingGain("mushroom")) + "%  오리 +" + Mathf.RoundToInt(m.UnderstandingGain("duck")) + "%  곰 +" + Mathf.RoundToInt(m.UnderstandingGain("bear")) + "%",
                "F1: 처음부터 다시 시작 (이해도는 유지)",
            };
        }

        void DrawSummary(RunMetrics m)
        {
            if (endMsg == null)
            {
                endMsg = new GUIStyle(GUI.skin.label) { fontSize = 28, font = KoreanFont.Get(), alignment = TextAnchor.MiddleLeft };
                endMsg.normal.textColor = Color.white;
                summaryTitle = new GUIStyle(endMsg) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                summaryTitle.normal.textColor = new Color(1f, 0.95f, 0.5f);
            }
            var lines = SummaryLines(m);
            float w = Mathf.Min(900f, Screen.width - 40f), lineH = 48f, h = lineH * lines.Length + 40f;
            float x0 = (Screen.width - w) * 0.5f, y0 = (Screen.height - h) * 0.5f;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(x0, y0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            for (int i = 0; i < lines.Length; i++)
            {
                var r = new Rect(x0 + 30f, y0 + 20f + lineH * i, w - 60f, lineH);
                GUI.Label(r, lines[i], i == 0 ? summaryTitle : endMsg);
            }
        }

        /// <summary>스킬 거부 안내 문구: 형태에 맞는 스킬 이름으로 보인다. 새 스킬(종)을 추가하면 아래 name·unlock 분기에 형태를 더한다. 없는 형태는 "스킬"과 "더 높은 이해도"로 기본 처리된다.</summary>
        public static string SkillMessage(SkillResult r, string form, GameSession s)
        {
            string name = form == SporeHeal.FormId ? "포자 회복" : form == CallSignal.FormId ? "울음 신호" : form == PawAttack.FormId ? "앞발 공격" : "스킬";
            if (r == SkillResult.Locked)
            {
                // 해금 이해도는 understanding.json 표에서 읽는다 (값이 바뀌면 문구도 따라온다)
                string unlock = form == SporeHeal.FormId ? "버섯 이해도 " + Pct(s, form, SporeHeal.SkillId)
                    : form == CallSignal.FormId ? "오리 이해도 " + Pct(s, form, CallSignal.SkillId) + " (F4: 디버그 " + Pct(s, form, CallSignal.SkillId) + ")"
                    : form == PawAttack.FormId ? "곰 이해도 " + Pct(s, form, PawAttack.SkillId) : "더 높은 이해도";
                return name + "은(는) " + unlock + "부터 쓸 수 있다";
            }
            float cd = form == PawAttack.FormId ? s.Paw.CooldownRemaining : s.CallSignal.CooldownRemaining;
            return name + " 재사용 대기 중 (" + cd.ToString("0.0") + "초)";
        }

        static string Pct(GameSession s, string species, string skillId)
        {
            float p = s.Understanding.UnlockPercent(species, skillId);
            return p < 0f ? "?" : p.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        static void Bar(Rect r, float ratio, Color fill)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(ratio), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Tick(Rect r, float ratio)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(r.x + r.width * ratio - 1f, r.y - 2f, 2f, r.height + 4f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static Texture2D MakeVignette(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;   // 모서리 1
                    float a = Mathf.Clamp01((r - 0.45f) / 0.55f);
                    t.SetPixel(x, y, new Color(1f, 0f, 0f, a * a));
                }
            t.Apply();
            return t;
        }
    }
}
