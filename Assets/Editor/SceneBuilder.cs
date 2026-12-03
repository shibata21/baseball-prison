using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds the prototype scene from primitives and the Web build. Run from the menu or with
// -executeMethod SceneBuilder.BuildAll (batch mode).
public static class SceneBuilder
{
    const string ScenePath = "Assets/Scenes/Ground.unity";
    const string MatDir = "Assets/Materials";

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("BaseballPrison/Rebuild Scene")]
    public static void BuildScene()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets", "Materials");
        mats.Clear();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- Lighting / atmosphere: early-morning haze ----
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.9f, 0.78f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Hard;
        sunGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

        Color fog = new Color(0.74f, 0.79f, 0.84f);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.58f, 0.58f, 0.55f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.3f, 0.27f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fog;
        RenderSettings.fogStartDistance = 25f;
        RenderSettings.fogEndDistance = 140f;

        var world = new GameObject("World").transform;

        // ---- Field ----
        Prim(PrimitiveType.Plane, "Ground", new Vector3(0, 0, 40), new Vector3(14, 1, 14), Mat("Grass", new Color(0.36f, 0.5f, 0.27f)), world);
        Prim(PrimitiveType.Cube, "InfieldDirt", new Vector3(0, 0.01f, 19.4f), new Vector3(33, 0.02f, 33), Mat("Dirt", new Color(0.62f, 0.47f, 0.33f)), world, new Vector3(0, 45, 0), false);
        Prim(PrimitiveType.Cube, "InfieldGrass", new Vector3(0, 0.02f, 19.4f), new Vector3(24, 0.02f, 24), Mat("Grass2", new Color(0.33f, 0.47f, 0.25f)), world, new Vector3(0, 45, 0), false);
        Prim(PrimitiveType.Cylinder, "HomeDirt", new Vector3(0, 0.015f, 0), new Vector3(7, 0.01f, 7), Mat("Dirt", Color.white), world, null, false);
        Prim(PrimitiveType.Cylinder, "Mound", new Vector3(0, 0.06f, 18.4f), new Vector3(5, 0.06f, 5), Mat("Dirt", Color.white), world, null, false);
        var white = Mat("Chalk", new Color(0.95f, 0.95f, 0.92f));
        Prim(PrimitiveType.Cube, "HomePlate", new Vector3(0, 0.04f, 0), new Vector3(0.45f, 0.02f, 0.45f), white, world, new Vector3(0, 45, 0), false);
        Prim(PrimitiveType.Cube, "FirstBase", new Vector3(19.4f, 0.06f, 19.4f), new Vector3(0.4f, 0.08f, 0.4f), white, world, null, false);
        Prim(PrimitiveType.Cube, "SecondBase", new Vector3(0, 0.06f, 38.8f), new Vector3(0.4f, 0.08f, 0.4f), white, world, null, false);
        Prim(PrimitiveType.Cube, "ThirdBase", new Vector3(-19.4f, 0.06f, 19.4f), new Vector3(0.4f, 0.08f, 0.4f), white, world, null, false);
        float lineLen = 90f;
        Prim(PrimitiveType.Cube, "LineRight", new Vector3(lineLen * 0.5f * 0.7071f, 0.035f, lineLen * 0.5f * 0.7071f), new Vector3(0.1f, 0.02f, lineLen), white, world, new Vector3(0, 45, 0), false);
        Prim(PrimitiveType.Cube, "LineLeft", new Vector3(-lineLen * 0.5f * 0.7071f, 0.035f, lineLen * 0.5f * 0.7071f), new Vector3(0.1f, 0.02f, lineLen), white, world, new Vector3(0, -45, 0), false);

        // ---- Fences & backstop ----
        var fence = Mat("Fence", new Color(0.2f, 0.33f, 0.24f));
        Prim(PrimitiveType.Cube, "FenceBack", new Vector3(0, 1.5f, 100), new Vector3(130, 3, 0.4f), fence, world);
        Prim(PrimitiveType.Cube, "FenceLeft", new Vector3(-65, 1.5f, 40), new Vector3(0.4f, 3, 120), fence, world);
        Prim(PrimitiveType.Cube, "FenceRight", new Vector3(65, 1.5f, 40), new Vector3(0.4f, 3, 120), fence, world);
        Prim(PrimitiveType.Cube, "FenceFront", new Vector3(0, 1.5f, -20), new Vector3(130, 3, 0.4f), fence, world);
        Prim(PrimitiveType.Cube, "Backstop", new Vector3(0, 3, -10), new Vector3(22, 6, 0.3f), Mat("Net", new Color(0.45f, 0.47f, 0.48f)), world);

        // ---- School building beyond the front fence ----
        var wall = Mat("School", new Color(0.82f, 0.78f, 0.68f));
        var glass = Mat("Window", new Color(0.3f, 0.38f, 0.48f));
        Prim(PrimitiveType.Cube, "School", new Vector3(-5, 7, -34), new Vector3(70, 14, 12), wall, world);
        for (int floor = 0; floor < 3; floor++)
            for (int i = 0; i < 12; i++)
                Prim(PrimitiveType.Cube, "Window", new Vector3(-36 + i * 5.6f, 3 + floor * 4f, -27.95f), new Vector3(3.2f, 1.8f, 0.1f), glass, world, null, false);

        // ---- Bench & trees ----
        var wood = Mat("Wood", new Color(0.45f, 0.33f, 0.22f));
        Prim(PrimitiveType.Cube, "Bench", new Vector3(-30.7f, 0.25f, -4f), new Vector3(8, 0.5f, 0.6f), wood, world);
        Prim(PrimitiveType.Cube, "BenchRoof", new Vector3(-30.7f, 2.6f, -4.8f), new Vector3(9, 0.15f, 2.2f), Mat("Roof", new Color(0.3f, 0.32f, 0.36f)), world);
        var trunk = Mat("Trunk", new Color(0.35f, 0.25f, 0.18f));
        var leaf = Mat("Leaf", new Color(0.22f, 0.36f, 0.2f));
        var rnd = new System.Random(7);
        for (int i = 0; i < 14; i++)
        {
            float x = (i % 2 == 0 ? -1 : 1) * (70 + (float)rnd.NextDouble() * 8);
            float z = -10 + i * 8f;
            Prim(PrimitiveType.Cylinder, "Trunk", new Vector3(x, 2, z), new Vector3(0.6f, 2, 0.6f), trunk, world, null, false);
            Prim(PrimitiveType.Sphere, "Leaves", new Vector3(x, 5.2f, z), Vector3.one * (4 + (float)rnd.NextDouble() * 2), leaf, world, null, false);
        }

        // ---- Player ----
        var playerGo = new GameObject("Player");
        playerGo.transform.position = new Vector3(-8f, 0.05f, -4f);
        playerGo.transform.rotation = Quaternion.Euler(0, 20, 0);
        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
        var pivot = new GameObject("CameraPivot").transform;
        pivot.SetParent(playerGo.transform, false);
        pivot.localPosition = new Vector3(0, 1.6f, 0);
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(pivot, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = fog;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 65f;
        camGo.AddComponent<AudioListener>();
        var fpc = playerGo.AddComponent<FirstPersonController>();
        fpc.cameraPivot = pivot;
        var interaction = playerGo.AddComponent<PlayerInteraction>();
        interaction.cam = cam;

        // ---- NPCs (placeholder names) ----
        var skin = Mat("Skin", new Color(0.86f, 0.68f, 0.54f));
        var uniform = Mat("Uniform", new Color(0.93f, 0.93f, 0.9f));
        var capNavy = Mat("CapNavy", new Color(0.12f, 0.15f, 0.3f));
        var senpaiUniform = Mat("UniformSenpai", new Color(0.5f, 0.52f, 0.56f));
        var capBlack = Mat("CapBlack", new Color(0.08f, 0.08f, 0.08f));
        var eye = Mat("Eye", new Color(0.05f, 0.05f, 0.05f));
        var npcRoot = new GameObject("NPCs").transform;

        string[] freshNames = { "青木", "井上", "上田", "江藤", "大野", "加藤", "木村", "工藤", "小林", "斉藤", "清水" };
        string[] freshLines =
        {
            "朝7時集合って、早すぎだろ…",
            "先輩たち、もう来てるぞ。目合わせんなよ。",
            "早くボール触りてえな。",
            "昨日寝たの何時？ 俺4時間。",
            "入部したら野球できると思ってたんだけどな。",
            "7時になったら何があるんだろうな。",
            "あそこにいるの3年だよな。挨拶したほうがいいのかな。",
            "グローブ持ってきたけど、使うのかな。",
        };
        var freshmen = new List<Npc>();
        var r = new System.Random(3);
        for (int i = 0; i < freshNames.Length; i++)
        {
            var pos = new Vector3(-26f + (float)r.NextDouble() * 34f, 0, 2f + (float)r.NextDouble() * 22f);
            var lines = new[] { freshLines[i % freshLines.Length], freshLines[(i + 3) % freshLines.Length] };
            freshmen.Add(MakeNpc($"1年 {freshNames[i]}(仮)", pos, (float)r.NextDouble() * 360f, uniform, capNavy, skin, eye, lines, false, npcRoot));
        }

        string[] senpaiNames = { "3年 主将(仮)", "3年 副主将(仮)", "3年 先輩(仮)" };
        string[][] senpaiLines =
        {
            new[] { "……", "あ？ 何見てんだ1年。" },
            new[] { "挨拶はどうした。", "……" },
            new[] { "1年がフラフラしてんじゃねえよ。", "……" },
        };
        Vector3[] senpaiPos = { new Vector3(-30.7f, 0, -2f), new Vector3(-28.5f, 0, -2.5f), new Vector3(-33f, 0, -2.3f) };
        var senpais = new List<Npc>();
        for (int i = 0; i < senpaiNames.Length; i++)
            senpais.Add(MakeNpc(senpaiNames[i], senpaiPos[i], 10f + i * 30f, senpaiUniform, capBlack, skin, eye, senpaiLines[i], true, npcRoot));

        // ---- Director ----
        var director = new GameObject("Director").AddComponent<GameDirector>();
        director.player = fpc;
        director.interaction = interaction;
        director.freshmen = freshmen;
        director.senpais = senpais;

        // World textures and the morning haze live in EnvironmentArt.cs (look only).
        EnvironmentArt.Apply();

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneBuilder] Scene built: " + ScenePath);
    }

    static Npc MakeNpc(string name, Vector3 pos, float yaw, Material uniform, Material cap, Material skin, Material eye,
        string[] lines, bool senpai, Transform parent)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var vis = new GameObject("Visual").transform;
        vis.SetParent(root.transform, false);

        // Body, limbs, face and uniform textures live in CharacterArt.cs (look only).
        var head = CharacterArt.Build(vis, senpai, root.transform.GetSiblingIndex());

        var npc = root.AddComponent<Npc>();
        npc.displayName = name;
        npc.lines = lines;
        npc.isSenpai = senpai;
        npc.head = head;
        npc.visual = vis;
        return npc;
    }

    static Material Mat(string name, Color color)
    {
        if (mats.TryGetValue(name, out var cached)) return cached;
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    static GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Transform parent,
        Vector3? euler = null, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // PS2-ish: render at half resolution, upscale with point filtering, no MSAA.
    [MenuItem("BaseballPrison/Apply Retro Settings")]
    public static void ApplyRetroSettings()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset == null) continue;
            asset.renderScale = 0.5f;
            asset.upscalingFilter = UpscalingFilterSelection.Point;
            asset.msaaSampleCount = 1;
            EditorUtility.SetDirty(asset);
        }

        PlayerSettings.productName = "BASEBALL PRISON";
        PlayerSettings.defaultWebScreenWidth = 960;
        PlayerSettings.defaultWebScreenHeight = 600;
        // GitHub Pages cannot send Content-Encoding for prebuilt .gz files; it gzips .wasm/.js itself.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
        EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "disksize");
        PlayerSettings.WebGL.decompressionFallback = false;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("BaseballPrison/Build Web")]
    public static void BuildWeb()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Web",
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log($"[SceneBuilder] Build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    public static void BuildAll()
    {
        ApplyRetroSettings();
        BuildScene();
        BuildWeb();
    }
}
