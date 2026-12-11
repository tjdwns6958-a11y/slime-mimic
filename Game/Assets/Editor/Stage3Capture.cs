using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Slime;

/// <summary>3단계 구역 2 스크린샷(변신 전·후). 실행: -Mode Execute -Graphics -Method Stage3Capture.Run -ExtraArgs -captureBefore,경로,-captureAfter,경로</summary>
public static class Stage3Capture
{
    public static void Run()
    {
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            string before = Arg("-captureBefore") ?? "before.png";
            string after = Arg("-captureAfter") ?? "after.png";
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);

            var slime = UnityEngine.Object.FindFirstObjectByType<SlimeController>();
            slime.transform.position = new Vector3(0.5f, 0f, 14f);
            var cam = Camera.main;
            var rot = Quaternion.Euler(WorldLayout.CameraPitch, WorldLayout.CameraYaw, 0f);
            Vector3 focus = new Vector3(0f, 0f, 16.5f);
            cam.transform.rotation = rot;
            cam.transform.position = focus - rot * Vector3.forward * WorldLayout.CameraDistance;
            cam.orthographicSize = 7.5f;

            var fv = slime.GetComponent<FormVisual>();
            fv.SetForm(Forms.Slime, 0f);   // 편집 모드에서는 Awake가 안 돌아 초기 크기를 직접 맞춘다
            Render(cam, before);
            fv.SetForm("mushroom", 0f);
            Render(cam, after);
            Debug.Log("STAGE3_CAPTURE_OK " + before + " " + after);
        }
        catch (Exception e)
        {
            Debug.LogError("STAGE3_CAPTURE_FAIL " + e);
            EditorApplication.Exit(1);
        }
    }

    static void Render(Camera cam, string path)
    {
        const int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();   // URP 첫 렌더 단색 문제 회피 (SlimeCapture와 같은 이유)
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = prev;
    }

    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
}
