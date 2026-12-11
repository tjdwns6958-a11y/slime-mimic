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
        GUIStyle label, small, msg, endMsg;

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

            // 프로토타입 종료 (연출은 6단계)
            if (s.GoalReached)
            {
                if (endMsg == null)
                {
                    endMsg = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, font = KoreanFont.Get(), alignment = TextAnchor.MiddleCenter };
                    endMsg.normal.textColor = new Color(1f, 0.95f, 0.5f);
                }
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(0, Screen.height * 0.4f, Screen.width, 90f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 90f), "프로토타입 한 판 종료: 곰 영역을 통과했다 (F1: 처음부터)", endMsg);
            }

            GUI.Label(new Rect(x, Screen.height - 44, 1200, 24),
                "WASD move | Left click: inspect (10m) | E mimic (4m) | Q release | F skill | F1 return | F2 +10% mushroom | F3 -10 HP | F4 duck 60%", small);
        }

        /// <summary>스킬 거부 안내 문구: 형태에 맞는 스킬 이름으로 보인다.</summary>
        public static string SkillMessage(SkillResult r, string form, GameSession s)
        {
            string name = form == "mushroom" ? "포자 회복" : form == CallSignal.FormId ? "울음 신호" : form == PawAttack.FormId ? "앞발 공격" : "스킬";
            if (r == SkillResult.Locked)
            {
                string unlock = form == "mushroom" ? "버섯 이해도 10%" : form == CallSignal.FormId ? "오리 이해도 60% (F4: 디버그 60%)" : form == PawAttack.FormId ? "곰 이해도 10%" : "더 높은 이해도";
                return name + "은(는) " + unlock + "부터 쓸 수 있다";
            }
            float cd = form == PawAttack.FormId ? s.Paw.CooldownRemaining : s.CallSignal.CooldownRemaining;
            return name + " 재사용 대기 중 (" + cd.ToString("0.0") + "초)";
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
