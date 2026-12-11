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
        GUIStyle label, small;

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

            // 현재 형태
            string form = s.Machine.IsStartingMimic ? "Slime (mimicking...)" : s.Machine.Form == Forms.Slime ? "Slime" : "Form: " + s.Machine.Form;
            if (s.Spore.Active) form += "  [spore heal " + s.Spore.Remaining.ToString("0.0") + "s]";
            GUI.Label(new Rect(x, 134, 420, 24), form, label);

            GUI.Label(new Rect(x, Screen.height - 44, 900, 24),
                "WASD move | Left click: inspect (10m) | E mimic (4m) | Q release | F skill | F1 return | F2 +10% | F3 -10 HP", small);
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
