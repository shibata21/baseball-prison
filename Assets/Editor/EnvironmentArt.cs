using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// World look: tiling textures on the ground, fences, school and trees, and the warm morning haze.
// Runs at the end of SceneBuilder.BuildScene. Textures come from Tools/gen_world_textures.py.
public static class EnvironmentArt
{
    const string TexDir = "Assets/Textures/World";
    const string MatDir = "Assets/Materials";
    const string MeshDir = "Assets/Models/World";

    struct Spec
    {
        public string tex;
        public float metres;   // size of one texture tile in the world; 0 = keep the mesh's own UVs
        public Vector2 tiling; // used when metres is 0
        public bool cutout;
        public Color tint;
        public Spec(string tex, float metres, bool cutout = false, float tx = 1f, float ty = 1f, float grey = 1f)
        {
            this.tex = tex; this.metres = metres; this.cutout = cutout; tiling = new Vector2(tx, ty);
            tint = new Color(grey, grey, grey, 1f);
        }
    }

    static readonly Dictionary<string, Spec> specs = new Dictionary<string, Spec>
    {
        { "Grass", new Spec("Grass", 6f) },
        { "Grass2", new Spec("Grass", 6f, false, 1f, 1f, 0.88f) },
        { "Dirt", new Spec("Dirt", 5f) },
        { "Fence", new Spec("Fence", 3f, true) },
        { "Net", new Spec("Net", 2f, true) },
        { "School", new Spec("Concrete", 8f) },
        { "Window", new Spec("Window", 0f) },
        { "Wood", new Spec("Wood", 1.2f) },
        { "Roof", new Spec("Roof", 2f) },
        { "Trunk", new Spec("Bark", 0f, false, 3f, 2f) },
        { "Leaf", new Spec("Leaf", 0f, false, 4f, 2f) },
    };

    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

    public static void Apply()
    {
        meshes.Clear();
        var byMaterial = new Dictionary<Material, Spec>();
        foreach (var kv in specs)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{kv.Key}.mat");
            if (mat == null) continue;
            var s = kv.Value;
            var tex = LoadTexture(s.tex, s.cutout);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", s.tint);
            mat.SetTextureScale("_BaseMap", s.metres > 0f ? Vector2.one : s.tiling);
            mat.SetFloat("_Smoothness", 0f);
            mat.SetColor("_SpecColor", Color.black);
            if (s.cutout)
            {
                // Alpha-blended wire mesh: far away it melts into a thin film instead of sparkling.
                mat.SetFloat("_AlphaClip", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            byMaterial[mat] = s;
        }

        var world = GameObject.Find("World");
        if (world != null)
        {
            BuildDugouts(world.transform);
            foreach (var mr in world.GetComponentsInChildren<MeshRenderer>())
            {
                if (mr.sharedMaterial == null || !byMaterial.TryGetValue(mr.sharedMaterial, out var s) || s.metres <= 0f) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                mf.sharedMesh = Projected(mf.sharedMesh, mr.transform.lossyScale, s.metres);
            }
        }

        ApplyAtmosphere();
    }

    // Replaces the placeholder plank with roofed team benches on the third-base and first-base sides,
    // close to home plate and turned to face the infield.
    static void BuildDugouts(Transform world)
    {
        var oldBench = world.Find("Bench");
        var oldRoof = world.Find("BenchRoof");
        if (oldBench != null) Object.DestroyImmediate(oldBench.gameObject);
        if (oldRoof != null) Object.DestroyImmediate(oldRoof.gameObject);

        var wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Wood.mat");
        var tin = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Roof.mat");
        const string steelPath = MatDir + "/Steel.mat";
        var steel = AssetDatabase.LoadAssetAtPath<Material>(steelPath);
        if (steel == null)
        {
            steel = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(steel, steelPath);
        }
        steel.SetColor("_BaseColor", new Color(0.2f, 0.22f, 0.21f));
        steel.SetFloat("_Smoothness", 0f);
        steel.SetColor("_SpecColor", Color.black);
        EditorUtility.SetDirty(steel);

        Dugout(world, "BenchThird", new Vector3(-15f, 0f, -5f), 45f, wood, tin, steel);
        Dugout(world, "BenchFirst", new Vector3(15f, 0f, -5f), -45f, wood, tin, steel);
    }

    // Open side faces +Z (the field). Local origin is on the ground under the middle of the seat.
    static void Dugout(Transform world, string name, Vector3 pos, float yaw, Material wood, Material tin, Material steel)
    {
        var root = new GameObject(name).transform;
        root.SetParent(world, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0f, yaw, 0f);

        const float width = 9f, depth = 2.2f, back = -1.3f, wallH = 2.2f;
        // two long benches with a gap in the middle
        for (int side = -1; side <= 1; side += 2)
        {
            float cx = side * 2.15f;
            Box(root, "Seat", new Vector3(cx, 0.44f, 0f), new Vector3(3.9f, 0.05f, 0.36f), wood, true);
            Box(root, "SeatFront", new Vector3(cx, 0.4f, 0.17f), new Vector3(3.9f, 0.08f, 0.03f), wood, false);
            Box(root, "BackRest", new Vector3(cx, 0.8f, -0.21f), new Vector3(3.9f, 0.14f, 0.03f), wood, false).localRotation = Quaternion.Euler(-8f, 0f, 0f);
            Box(root, "BackRest2", new Vector3(cx, 0.62f, -0.19f), new Vector3(3.9f, 0.1f, 0.03f), wood, false).localRotation = Quaternion.Euler(-8f, 0f, 0f);
            for (int i = -1; i <= 1; i++)
            {
                float lx = cx + i * 1.75f;
                Box(root, "LegFront", new Vector3(lx, 0.21f, 0.14f), new Vector3(0.05f, 0.42f, 0.05f), steel, false);
                Box(root, "LegBack", new Vector3(lx, 0.44f, -0.2f), new Vector3(0.05f, 0.88f, 0.05f), steel, false);
                Box(root, "LegFoot", new Vector3(lx, 0.025f, -0.03f), new Vector3(0.05f, 0.05f, 0.42f), steel, false);
            }
        }
        // shelter: tin back and side walls, sloping tin roof on steel posts
        Box(root, "BackWall", new Vector3(0f, wallH * 0.5f, back), new Vector3(width, wallH, 0.06f), tin, true);
        Box(root, "SideWallL", new Vector3(-width * 0.5f, wallH * 0.5f, back + depth * 0.5f), new Vector3(0.06f, wallH, depth), tin, true);
        Box(root, "SideWallR", new Vector3(width * 0.5f, wallH * 0.5f, back + depth * 0.5f), new Vector3(0.06f, wallH, depth), tin, true);
        Box(root, "Roof", new Vector3(0f, wallH + 0.22f, back + depth * 0.5f + 0.15f), new Vector3(width + 0.5f, 0.06f, depth + 0.7f), tin, false).localRotation = Quaternion.Euler(-7f, 0f, 0f);
        for (int i = -1; i <= 1; i++)
            Box(root, "Post", new Vector3(i * (width * 0.5f - 0.03f), (wallH + 0.4f) * 0.5f, back + depth), new Vector3(0.08f, wallH + 0.4f, 0.08f), steel, i != 0);
        Box(root, "RoofBeam", new Vector3(0f, wallH + 0.36f, back + depth), new Vector3(width, 0.08f, 0.08f), steel, false);
        // kit shelf along the back wall
        Box(root, "Shelf", new Vector3(0f, 1.55f, back + 0.2f), new Vector3(width - 0.4f, 0.04f, 0.36f), wood, false);
    }

    static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go.transform;
    }

    // Early-morning haze, warm and low in contrast (PS2 GTA look).
    static void ApplyAtmosphere()
    {
        Color haze = new Color(0.82f, 0.77f, 0.67f);
        Color skyTop = new Color(0.56f, 0.66f, 0.78f);
        const string skyPath = MatDir + "/Sky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        var skyShader = Shader.Find("BaseballPrison/GradientSky");
        if (sky == null && skyShader != null)
        {
            sky = new Material(skyShader);
            AssetDatabase.CreateAsset(sky, skyPath);
        }
        if (sky != null)
        {
            sky.SetColor("_Top", skyTop);
            sky.SetColor("_Horizon", haze);
            sky.SetFloat("_Exponent", 0.6f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = haze;
        RenderSettings.fogStartDistance = 30f;
        RenderSettings.fogEndDistance = 190f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.64f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.47f);
        RenderSettings.ambientGroundColor = new Color(0.4f, 0.34f, 0.26f);

        var sunGo = GameObject.Find("Sun");
        if (sunGo != null && sunGo.TryGetComponent<Light>(out var sun))
        {
            sun.color = new Color(1f, 0.84f, 0.62f);
            sun.intensity = 0.95f;
            sun.shadowStrength = 0.6f;
        }
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = haze;
        }
    }

    static Texture2D LoadTexture(string name, bool cutout)
    {
        string path = $"{TexDir}/{name}.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            imp = AssetImporter.GetAtPath(path) as TextureImporter;
        }
        if (imp == null)
        {
            Debug.LogError("[EnvironmentArt] Missing texture " + path + " (run Tools/gen_world_textures.py)");
            return null;
        }
        if (imp.maxTextureSize != 256 || imp.wrapMode != TextureWrapMode.Repeat || imp.mipMapsPreserveCoverage || imp.anisoLevel != 4)
        {
            imp.maxTextureSize = 256;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.alphaIsTransparency = cutout;
            imp.mipMapsPreserveCoverage = false;
            imp.alphaTestReferenceValue = 0.45f;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // A copy of the mesh whose UVs repeat every `metres` of world size (box projection), so the
    // texture keeps the same scale on objects of any size.
    static Mesh Projected(Mesh src, Vector3 scale, float metres)
    {
        string key = $"{src.name}_{scale.x:0.##}x{scale.y:0.##}x{scale.z:0.##}_{metres:0.##}".Replace(' ', '_');
        if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;

        var verts = src.vertices;
        var normals = src.normals;
        var uvs = new Vector2[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 p = Vector3.Scale(verts[i], scale);
            Vector3 n = normals[i];
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            Vector2 uv = ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            uvs[i] = uv / metres + new Vector2(0.5f, 0.5f);
        }

        if (!AssetDatabase.IsValidFolder(MeshDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
            AssetDatabase.CreateFolder("Assets/Models", "World");
        }
        string path = $"{MeshDir}/{key}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = key;
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = src.triangles;
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        meshes[key] = mesh;
        return mesh;
    }
}
