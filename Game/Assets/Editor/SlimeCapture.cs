// Unity 프로젝트의 Assets/Editor/ 에 복사해서 쓰는 템플릿.
// Invoke-Unity.ps1 -Mode Screenshot 이 호출한다: 씬을 열고 카메라로 렌더링해 PNG 로 저장한다.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SlimeCapture
{
    public static void Run()
    {
        try
        {
            // 새 Library(예: -UseCopy)에서는 셰이더가 비동기로 컴파일돼 단색 회색 자리표시자가 찍히므로,
            // 렌더링 전에 비동기 컴파일을 끄고 동기로 컴파일한다.
            ShaderUtil.allowAsyncCompilation = false;
            string outPath = Arg("-captureOut") ?? "capture.png";
            if (!int.TryParse(Arg("-captureWidth") ?? "1280", out int w) || w <= 0 ||
                !int.TryParse(Arg("-captureHeight") ?? "720", out int h) || h <= 0)
                throw new ArgumentException("-captureWidth / -captureHeight 는 양의 정수여야 합니다.");
            string scene = Arg("-captureScene");

            if (!string.IsNullOrEmpty(scene))
            {
                if (!File.Exists(scene))
                    throw new FileNotFoundException("씬 파일이 없습니다 (프로젝트 기준 경로): " + scene);
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            }

            var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                var go = new GameObject("CaptureCamera");
                cam = go.AddComponent<Camera>();
                cam.transform.position = new Vector3(0, 8, -8);
                cam.transform.LookAt(Vector3.zero);
            }

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;

            // Screen Space - Overlay UI 는 카메라 렌더링에 안 잡히므로, 촬영하는 동안만
            // Screen Space - Camera 로 바꿔 이 카메라로 그리게 하고 끝나면 되돌린다.
            var overlays = new System.Collections.Generic.List<(Canvas c, RenderMode mode, Camera cam, float dist)>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                overlays.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f;
            }
            Canvas.ForceUpdateCanvases();

            // URP는 편집 모드 첫 렌더에서 재질별 값이 반영되지 않아 모든 물체가 한 색으로 찍히는 일이 있어 두 번 그린다 (2026-12-11 시험).
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());

            foreach (var o in overlays)
            {
                o.c.renderMode = o.mode;
                o.c.worldCamera = o.cam;
                o.c.planeDistance = o.dist;
            }
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            Debug.Log("CAPTURE_OK " + outPath + " (overlay canvases: " + overlays.Count + ")");
        }
        catch (Exception e)
        {
            Debug.LogError("CAPTURE_FAIL " + e);
            EditorApplication.Exit(1);
        }
    }

    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
}
