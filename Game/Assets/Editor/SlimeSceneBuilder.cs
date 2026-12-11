using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Slime;

/// <summary>1단계 씬과 입력 액션 자산을 코드로 만든다. 실행: -Mode Execute -Method SlimeSceneBuilder.Build</summary>
public static class SlimeSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string ActionsPath = "Assets/Input/Slime.inputactions";
    const string MatDir = "Assets/Materials";

    public static void Build()
    {
        Directory.CreateDirectory("Assets/Input");
        Directory.CreateDirectory(MatDir);
        var actions = BuildInputActions();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var light = new GameObject("Directional Light");
        var l = light.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.2f;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 평지 (x -20~20, z -20~100, y=0). Plane 기본 크기 10x10.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, 0f, 40f);
        ground.transform.localScale = new Vector3(4f, 1f, 12f);
        ground.GetComponent<Renderer>().sharedMaterial = Mat("Ground", new Color(0.35f, 0.42f, 0.3f));

        Color[] zoneColors = {
            new Color(0.55f, 0.75f, 0.45f), new Color(0.75f, 0.7f, 0.4f),
            new Color(0.55f, 0.6f, 0.8f), new Color(0.8f, 0.5f, 0.5f) };
        for (int i = 0; i < 4; i++)
        {
            var zone = new GameObject("Zone" + (i + 1));
            zone.transform.position = new Vector3(0f, 0f, WorldLayout.ZoneCenterZ[i]);
            var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tile.name = "Floor";
            tile.transform.SetParent(zone.transform, false);
            tile.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            tile.transform.localScale = new Vector3(WorldLayout.ZoneSize, 0.02f, WorldLayout.ZoneSize);
            Object.DestroyImmediate(tile.GetComponent<Collider>());
            tile.GetComponent<Renderer>().sharedMaterial = Mat("Zone" + (i + 1), zoneColors[i]);
        }

        BuildCave();

        var slime = new GameObject("Slime");
        slime.transform.SetPositionAndRotation(WorldLayout.Checkpoint, Quaternion.identity);
        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        body.name = "Body";
        body.transform.SetParent(slime.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = Mat("Slime", new Color(0.3f, 0.9f, 0.5f));
        slime.AddComponent<SlimeController>();
        var mushForm = BuildMushroomForm(slime.transform, "MushroomForm", Mat("MushroomCap", new Color(0.85f, 0.25f, 0.2f)), Mat("MushroomStem", new Color(0.93f, 0.88f, 0.75f)));
        var visual = slime.AddComponent<FormVisual>();
        visual.slimeBody = body.transform;
        visual.mushroomBody = mushForm;
        var duckForm = BuildDuckForm(slime.transform, "DuckForm", Mat("DuckBody", new Color(0.97f, 0.88f, 0.35f)), Mat("DuckBeak", new Color(0.95f, 0.5f, 0.1f)));
        visual.duckBody = duckForm;
        var actorComp = slime.AddComponent<PlayerActor>();
        actorComp.sporeMaterial = Mat("Spore", new Color(0.8f, 1f, 0.6f));
        actorComp.callMaterial = Mat("CallSignal", new Color(1f, 0.9f, 0.4f));
        var input = slime.AddComponent<SlimeInput>();
        input.actions = actions;

        BuildMushrooms();
        BuildDucks();
        new GameObject("HUD").AddComponent<GameHud>();

        BuildCamera(slime.transform);

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("SlimeSceneBuilder: " + ScenePath + " 생성 완료");
    }

    /// <summary>踰꾩꽢 = 罹≪뒓 以꾧린 + 諛섍뎄(?⑹옉??援? 媛??꾨━誘명떚釉? 肉뚮━(?먯젏)?먯꽌 ?ш린瑜?以꾩씠怨??ㅼ슱 ???덈떎.</summary>
    static Transform BuildMushroomForm(Transform parent, string name, Material cap, Material stem)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        var s = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        s.name = "Stem";
        s.transform.SetParent(root, false);
        s.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        s.transform.localScale = new Vector3(0.4f, 0.35f, 0.4f);
        Object.DestroyImmediate(s.GetComponent<Collider>());
        s.GetComponent<Renderer>().sharedMaterial = stem;
        var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        c.name = "Cap";
        c.transform.SetParent(root, false);
        c.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        c.transform.localScale = new Vector3(0.95f, 0.5f, 0.95f);
        Object.DestroyImmediate(c.GetComponent<Collider>());
        c.GetComponent<Renderer>().sharedMaterial = cap;
        return root;
    }

    /// <summary>오리 형태 = 몸(눕힌 캡슐) + 머리(캡슐) + 부리(상자). 원점(발)에서 +Z가 앞이다. 플레이어 형태와 몬스터가 함께 쓴다.</summary>
    static Transform BuildDuckForm(Transform parent, string name, Material body, Material beak)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        var b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        b.name = "Body";
        b.transform.SetParent(root, false);
        b.transform.localPosition = new Vector3(0f, 0.38f, 0f);
        b.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        b.transform.localScale = new Vector3(0.5f, 0.4f, 0.5f);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.GetComponent<Renderer>().sharedMaterial = body;
        var h = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        h.name = "Head";
        h.transform.SetParent(root, false);
        h.transform.localPosition = new Vector3(0f, 0.78f, 0.3f);
        h.transform.localScale = new Vector3(0.3f, 0.2f, 0.3f);
        Object.DestroyImmediate(h.GetComponent<Collider>());
        h.GetComponent<Renderer>().sharedMaterial = body;
        var k = GameObject.CreatePrimitive(PrimitiveType.Cube);
        k.name = "Beak";
        k.transform.SetParent(root, false);
        k.transform.localPosition = new Vector3(0f, 0.74f, 0.5f);
        k.transform.localScale = new Vector3(0.14f, 0.06f, 0.2f);
        Object.DestroyImmediate(k.GetComponent<Collider>());
        k.GetComponent<Renderer>().sharedMaterial = beak;
        return root;
    }

    /// <summary>구역 3 오리 지대: 호수, 수풀(레이캐스트를 막는 낮은 장애물), 오리 4마리 (무리 3 + 순찰 1).</summary>
    static void BuildDucks()
    {
        var body = Mat("DuckBody", new Color(0.97f, 0.88f, 0.35f));
        var beak = Mat("DuckBeak", new Color(0.95f, 0.5f, 0.1f));
        var bubble = MatUnlit("DialogueBubble", new Color(0.08f, 0.08f, 0.12f));

        var lake = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lake.name = "Lake";
        lake.transform.position = WorldLayout.LakeCenter;
        lake.transform.localScale = WorldLayout.LakeScale;
        Object.DestroyImmediate(lake.GetComponent<Collider>());
        lake.GetComponent<Renderer>().sharedMaterial = Mat("Lake", new Color(0.2f, 0.45f, 0.8f));

        var bush = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bush.name = "Bush";   // 콜라이더를 남겨 시야 레이캐스트를 막는다
        bush.transform.SetPositionAndRotation(WorldLayout.BushCenter, Quaternion.Euler(0f, WorldLayout.BushYaw, 0f));
        bush.transform.localScale = WorldLayout.BushScale;
        bush.GetComponent<Renderer>().sharedMaterial = Mat("Bush", new Color(0.15f, 0.45f, 0.18f));

        for (int i = 0; i < WorldLayout.DuckFlockSpawns.Length; i++)
        {
            var go = NewDuck("Duck_" + (i + 1), WorldLayout.DuckFlockSpawns[i], body, beak, bubble);
            var db = go.AddComponent<DuckBehavior>();
            db.flockId = 0; db.order = i; db.flockHome = WorldLayout.DuckFlockHome;
        }
        var patrol = NewDuck("Duck_Patrol", WorldLayout.DuckPatrolA, body, beak, bubble);
        var pb = patrol.AddComponent<DuckBehavior>();
        pb.flockId = -1; pb.patrol = true; pb.patrolA = WorldLayout.DuckPatrolA; pb.patrolB = WorldLayout.DuckPatrolB;
    }

    static GameObject NewDuck(string name, Vector3 pos, Material body, Material beak, Material bubble)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 90f, 0f));   // 서쪽 호수 반대(+X, 길목)를 본다
        BuildDuckForm(go.transform, "Form", body, beak);
        var brain = go.AddComponent<MonsterBrain>();
        brain.speciesId = "duck";
        brain.individualId = name.ToLowerInvariant();
        var icon = go.AddComponent<MonsterIconView>();
        icon.height = 1.7f;
        var dlg = go.AddComponent<DuckDialogueView>();
        dlg.height = 2.4f;
        dlg.bubbleMaterial = bubble;
        return go;
    }

    static void BuildMushrooms()
    {
        var cap = Mat("MushroomCap", new Color(0.85f, 0.25f, 0.2f));
        var stem = Mat("MushroomStem", new Color(0.93f, 0.88f, 0.75f));
        var spore = Mat("Spore", new Color(0.8f, 1f, 0.6f));
        for (int i = 0; i < WorldLayout.MushroomSpawns.Length; i++)
        {
            var go = new GameObject("Mushroom_" + (i + 1));
            go.transform.SetPositionAndRotation(WorldLayout.MushroomSpawns[i], Quaternion.Euler(0f, 180f, 0f));   // ?숆뎬 履?-Z)??蹂몃떎
            BuildMushroomForm(go.transform, "Form", cap, stem);
            var brain = go.AddComponent<MonsterBrain>();
            brain.speciesId = "mushroom";
            brain.individualId = "mushroom_" + (i + 1);
            go.AddComponent<MushroomBehavior>().sporeMaterial = spore;
            go.AddComponent<MonsterIconView>();
        }
    }

    static void BuildCave()
    {
        var cave = new GameObject("Cave");
        float h = WorldLayout.CaveWallHeight, t = 0.3f;
        float zc = (WorldLayout.CaveZMin + WorldLayout.CaveZMax) * 0.5f;
        float depth = WorldLayout.CaveZMax - WorldLayout.CaveZMin;
        float w = WorldLayout.CaveHalfWidth * 2f;
        var mat = Mat("CaveWall", new Color(0.4f, 0.37f, 0.35f));
        Wall(cave, "WallWest", new Vector3(-WorldLayout.CaveHalfWidth, h / 2, zc), new Vector3(t, h, depth), mat);
        Wall(cave, "WallEast", new Vector3(WorldLayout.CaveHalfWidth, h / 2, zc), new Vector3(t, h, depth), mat);
        Wall(cave, "WallSouth", new Vector3(0f, h / 2, WorldLayout.CaveZMin), new Vector3(w, h, t), mat);
        // 입구는 +Z쪽. 북쪽 벽은 가운데 2m를 비운다.
        float side = (w - WorldLayout.CaveEntranceWidth) / 2f;
        float off = WorldLayout.CaveEntranceWidth / 2f + side / 2f;
        Wall(cave, "WallNorthLeft", new Vector3(-off, h / 2, WorldLayout.CaveZMax), new Vector3(side, h, t), mat);
        Wall(cave, "WallNorthRight", new Vector3(off, h / 2, WorldLayout.CaveZMax), new Vector3(side, h, t), mat);
    }

    static void Wall(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
        w.name = name;
        w.transform.SetParent(parent.transform, false);
        w.transform.localPosition = pos;
        w.transform.localScale = scale;
        w.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static void BuildCamera(Transform target)
    {
        var rot = Quaternion.Euler(WorldLayout.CameraPitch, WorldLayout.CameraYaw, 0f);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = WorldLayout.CameraOrthoSize;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.12f, 0.15f);
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>();
        camGo.transform.rotation = rot;
        camGo.transform.position = target.position - rot * Vector3.forward * WorldLayout.CameraDistance;

        var vcamGo = new GameObject("CM Follow Camera");
        vcamGo.transform.rotation = rot;
        vcamGo.transform.position = camGo.transform.position;
        var vcam = vcamGo.AddComponent<CinemachineCamera>();
        vcam.Follow = target;
        var lens = vcam.Lens;
        lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
        lens.OrthographicSize = WorldLayout.CameraOrthoSize;
        lens.NearClipPlane = 0.3f;
        lens.FarClipPlane = 100f;
        vcam.Lens = lens;
        var follow = vcamGo.AddComponent<CinemachineFollow>();
        follow.FollowOffset = -(rot * Vector3.forward) * WorldLayout.CameraDistance;
        var tracker = follow.TrackerSettings;
        tracker.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
        tracker.PositionDamping = Vector3.one * WorldLayout.CameraDamping;
        follow.TrackerSettings = tracker;
    }

    static Material Mat(string name, Color c)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MatUnlit(string name, Color c)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    static InputActionAsset BuildInputActions()
    {
        var asset = ScriptableObject.CreateInstance<InputActionAsset>();
        asset.name = "Slime";
        var map = asset.AddActionMap("Gameplay");

        var move = map.AddAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddBinding("<Gamepad>/leftStick");

        map.AddAction("Interact", InputActionType.Button, "<Mouse>/leftButton");
        map.AddAction("Mimic", InputActionType.Button, "<Keyboard>/e");
        map.AddAction("Release", InputActionType.Button, "<Keyboard>/q");
        map.AddAction("Skill1", InputActionType.Button, "<Keyboard>/f");
        map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape"); // 바인딩만, 동작은 후속 단계
        map.AddAction("DebugReturn", InputActionType.Button, "<Keyboard>/f1");
        map.AddAction("DebugUnderstanding", InputActionType.Button, "<Keyboard>/f2");
        map.AddAction("DebugDamage", InputActionType.Button, "<Keyboard>/f3");
        map.AddAction("DebugDuckUnderstanding", InputActionType.Button, "<Keyboard>/f4");

        File.WriteAllText(ActionsPath, asset.ToJson());
        Object.DestroyImmediate(asset);
        AssetDatabase.ImportAsset(ActionsPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
    }
}
