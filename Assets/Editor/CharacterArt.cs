using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Character look: low-poly body with arms and legs, one 256x128 texture per character
// (PS2-era style). Meshes are generated here; textures come from Tools/gen_character_textures.py.
public static class CharacterArt
{
    const string TexDir = "Assets/Textures/Characters";
    const string MeshDir = "Assets/Models/Characters";
    const string MatDir = "Assets/Materials/Characters";
    const int FreshmanVariants = 4, SenpaiVariants = 3;
    const float AtlasW = 256f, AtlasH = 128f;

    struct Ring
    {
        public float y, rx, rz, v, z;
        public Ring(float y, float rx, float rz, float v, float z = 0f) { this.y = y; this.rx = rx; this.rz = rz; this.v = v; this.z = z; }
    }

    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    // Builds the body under `vis` and returns the head transform.
    public static Transform Build(Transform vis, bool senpai, int index)
    {
        var mat = CharacterMaterial(senpai, index);
        var rnd = new System.Random(index * 7919 + (senpai ? 13 : 1));
        float height = senpai ? 1.03f + (float)rnd.NextDouble() * 0.04f : 0.95f + (float)rnd.NextDouble() * 0.08f;
        float build = senpai ? 1.06f + (float)rnd.NextDouble() * 0.08f : 0.94f + (float)rnd.NextDouble() * 0.12f;

        var rig = new GameObject("Rig").transform;
        rig.SetParent(vis, false);
        var scaler = new GameObject("Body").transform;
        scaler.SetParent(rig, false);
        scaler.localScale = new Vector3(height * build, height, height * build);

        Part("Pelvis", M("Pelvis"), mat, scaler, Vector3.zero);
        Part("Torso", M("Torso"), mat, scaler, Vector3.zero);
        Part("Neck", M("Neck"), mat, scaler, Vector3.zero);
        var head = Part("Head", M("Head"), mat, scaler, new Vector3(0f, 1.6f, 0.012f));
        head.localScale = new Vector3(0.96f / build, 0.96f, 0.96f / build); // keep heads the same width
        Part("Cap", M("Cap"), mat, head, Vector3.zero);
        var brim = Part("Brim", M("Brim"), mat, head, new Vector3(0f, 0.052f, 0.15f));
        brim.localRotation = Quaternion.Euler(9f, 0f, 0f);

        var limbs = vis.gameObject.AddComponent<NpcLimbs>();
        limbs.rig = rig;
        for (int side = -1; side <= 1; side += 2)
        {
            string s = side < 0 ? "L" : "R";
            var arm = Part("Arm" + s, M("UpperArm"), mat, scaler, new Vector3(side * 0.222f, 1.39f, 0f));
            var fore = Part("Forearm" + s, M("Forearm"), mat, arm, new Vector3(0f, -0.27f, 0f));
            var leg = Part("Leg" + s, M("Thigh"), mat, scaler, new Vector3(side * 0.088f, 0.9f, 0f));
            var shin = Part("Shin" + s, M("Shin"), mat, leg, new Vector3(0f, -0.42f, 0f));
            Part("Shoe" + s, M("Shoe"), mat, shin, new Vector3(0f, -0.44f, 0.05f));
            if (side < 0) { limbs.armL = arm; limbs.forearmL = fore; limbs.legL = leg; limbs.shinL = shin; }
            else { limbs.armR = arm; limbs.forearmR = fore; limbs.legR = leg; limbs.shinR = shin; }
        }
        limbs.ApplyPose(0f, 0f, 0f, 0f);

        // Raycast target for "look at an NPC and press E", and something to bump into.
        var col = new GameObject("Collider").AddComponent<CapsuleCollider>();
        col.transform.SetParent(vis, false);
        col.center = new Vector3(0f, 0.87f * height, 0f);
        col.height = 1.74f * height;
        col.radius = 0.24f;
        return head;
    }

    static Transform Part(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.receiveShadows = false; // PS2-style: people cast a shadow but are not shadowed themselves
        return go.transform;
    }

    // ---------- materials / textures ----------

    static Material CharacterMaterial(bool senpai, int index)
    {
        string name = senpai ? "Senpai" + index % SenpaiVariants : "Freshman" + index % FreshmanVariants;
        if (materials.TryGetValue(name, out var cached) && cached != null) return cached;
        EnsureFolder(MatDir);

        string texPath = $"{TexDir}/{name}.png";
        var imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (imp == null)
        {
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
        }
        if (imp != null && (imp.maxTextureSize != 256 || imp.wrapMode != TextureWrapMode.Clamp || imp.filterMode != FilterMode.Bilinear))
        {
            imp.maxTextureSize = 256;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear; // PS2 GTA: small textures, bilinear filtered
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null) Debug.LogError("[CharacterArt] Missing texture " + texPath + " (run Tools/gen_character_textures.py)");

        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", 0f);
        m.SetColor("_SpecColor", Color.black);
        EditorUtility.SetDirty(m);
        materials[name] = m;
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ---------- meshes ----------

    static Mesh M(string name)
    {
        if (meshes.TryGetValue(name, out var cached) && cached != null) return cached;
        Mesh built;
        switch (name)
        {
            case "Head":
                built = Lathe(new[]
                {
                    HeadRing(0, 0.02f, 0.022f), HeadRing(4, 0.055f, 0.062f), HeadRing(11, 0.083f, 0.094f),
                    HeadRing(18, 0.093f, 0.105f), HeadRing(24, 0.096f, 0.108f), HeadRing(30, 0.096f, 0.108f),
                    HeadRing(36, 0.094f, 0.105f), HeadRing(40, 0.092f, 0.102f), HeadRing(43, 0.089f, 0.099f),
                    HeadRing(46, 0.085f, 0.095f), HeadRing(51, 0.077f, 0.088f, 0.003f), HeadRing(56, 0.064f, 0.076f, 0.008f),
                    HeadRing(61, 0.046f, 0.058f, 0.008f), HeadRing(64, 0.036f, 0.046f, 0.004f),
                }, 16, Px(0, 0, 128, 64), 0.5f, true, true, HeadAngles, HeadWarp);
                break;
            case "Cap":
                built = Lathe(new[]
                {
                    new Ring(0.142f, 0.02f, 0.022f, 0.02f), new Ring(0.128f, 0.07f, 0.078f, 0.25f),
                    new Ring(0.095f, 0.099f, 0.109f, 0.6f), new Ring(0.045f, 0.104f, 0.115f, 0.97f),
                }, 10, Px(160, 64, 64, 32), 0.5f, true, false);
                break;
            case "Brim":
                built = Box(new Vector3(0.16f, 0.012f, 0.11f), Px(128, 96, 32, 32));
                break;
            case "Neck":
                built = Lathe(new[] { new Ring(1.51f, 0.056f, 0.06f, 0f), new Ring(1.41f, 0.064f, 0.066f, 1f) }, 8, Px(224, 64, 32, 32), 0.5f, false, false);
                break;
            case "Torso":
                built = Lathe(new[]
                {
                    new Ring(1.47f, 0.07f, 0.065f, 0.01f), new Ring(1.447f, 0.14f, 0.085f, 0.04f),
                    new Ring(1.415f, 0.2f, 0.105f, 0.1f), new Ring(1.3f, 0.2f, 0.134f, 0.3f, 0.006f),
                    new Ring(1.17f, 0.178f, 0.124f, 0.6f), new Ring(1.04f, 0.166f, 0.12f, 0.9f),
                    new Ring(0.99f, 0.166f, 0.12f, 0.99f),
                }, 12, Px(128, 0, 128, 64), 0.25f, true, false);
                break;
            case "Pelvis":
                built = Lathe(new[]
                {
                    new Ring(1.03f, 0.168f, 0.12f, 0.02f), new Ring(0.93f, 0.178f, 0.128f, 0.45f),
                    new Ring(0.83f, 0.15f, 0.115f, 0.98f),
                }, 10, Px(160, 96, 64, 32), 0.25f, false, true);
                break;
            case "UpperArm":
                built = Lathe(new[]
                {
                    new Ring(0.062f, 0.018f, 0.022f, 0.02f), new Ring(0.048f, 0.044f, 0.05f, 0.05f), new Ring(0.015f, 0.064f, 0.07f, 0.12f),
                    new Ring(-0.07f, 0.063f, 0.066f, 0.3f), new Ring(-0.27f, 0.047f, 0.05f, 0.98f),
                }, 8, Px(0, 64, 32, 64), 0.5f, true, true);
                break;
            case "Forearm":
                built = Lathe(new[]
                {
                    new Ring(0.01f, 0.046f, 0.049f, 0.02f), new Ring(-0.07f, 0.05f, 0.051f, 0.22f),
                    new Ring(-0.22f, 0.034f, 0.037f, 0.68f), new Ring(-0.26f, 0.024f, 0.046f, 0.8f),
                    new Ring(-0.31f, 0.024f, 0.05f, 0.92f), new Ring(-0.345f, 0.014f, 0.036f, 0.99f),
                }, 8, Px(32, 64, 32, 64), 0.5f, true, true);
                break;
            case "Thigh":
                built = Lathe(new[]
                {
                    new Ring(0.04f, 0.07f, 0.08f, 0.02f), new Ring(-0.08f, 0.088f, 0.094f, 0.25f),
                    new Ring(-0.42f, 0.064f, 0.068f, 0.98f),
                }, 8, Px(64, 64, 32, 64), 0.5f, true, true);
                break;
            case "Shin":
                built = Lathe(new[]
                {
                    new Ring(0.02f, 0.064f, 0.068f, 0.02f), new Ring(-0.09f, 0.07f, 0.075f, 0.24f),
                    new Ring(-0.135f, 0.05f, 0.054f, 0.36f), new Ring(-0.24f, 0.054f, 0.06f, 0.6f),
                    new Ring(-0.41f, 0.04f, 0.044f, 0.98f),
                }, 8, Px(96, 64, 32, 64), 0.5f, true, true);
                break;
            case "Shoe":
                built = Box(new Vector3(0.095f, 0.08f, 0.25f), Px(128, 64, 32, 32));
                break;
            default:
                throw new System.ArgumentException(name);
        }
        var mesh = Save(name, built);
        meshes[name] = mesh;
        return mesh;
    }

    static Mesh Save(string name, Mesh built)
    {
        EnsureFolder(MeshDir);
        string path = $"{MeshDir}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            built.name = name;
            AssetDatabase.CreateAsset(built, path);
            return built;
        }
        existing.Clear();
        existing.vertices = built.vertices;
        existing.uv = built.uv;
        existing.triangles = built.triangles;
        existing.RecalculateNormals();
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        return existing;
    }

    // x, y, w, h in atlas pixels with the origin at the top-left -> (uMin, vTop, uMax, vBottom).
    static Vector4 Px(float x, float y, float w, float h)
    {
        const float inset = 0.5f;
        return new Vector4((x + inset) / AtlasW, 1f - (y + inset) / AtlasH, (x + w - inset) / AtlasW, 1f - (y + h - inset) / AtlasH);
    }

    // A surface of revolution with elliptical rings, top ring first. The texture wraps once around;
    // `frontU` is where the +Z (front) direction falls across the rectangle.
    // The head's texture rows are linear in height, so a ring can be placed by texture row.
    static Ring HeadRing(float px, float rx, float rz, float z = 0f)
    {
        return new Ring(0.128f - px / 64f * 0.258f, rx, rz, px / 64f, z);
    }

    // Vertex columns of the head, in degrees from the front: dense around the nose and eyes.
    static readonly float[] HeadAngles = { -180, -150, -120, -95, -72, -50, -28, -10, 0, 10, 28, 50, 72, 95, 120, 150, 180 };

    // Texture row -> forward push at 0 / 10 / 28 / 50 degrees: brow ridge, eye sockets, nose, lips, chin.
    static readonly Dictionary<int, float[]> HeadProfile = new Dictionary<int, float[]>
    {
        { 18, new[] { 0.002f, 0.002f, 0.001f, 0f } },
        { 24, new[] { 0.007f, 0.006f, 0.005f, 0.001f } },
        { 30, new[] { 0.004f, -0.003f, -0.008f, -0.004f } },
        { 36, new[] { 0.016f, 0.004f, 0f, 0.003f } },
        { 40, new[] { 0.028f, 0.01f, 0.002f, 0.002f } },
        { 43, new[] { 0.01f, 0.007f, 0.001f, 0f } },
        { 46, new[] { 0.008f, 0.007f, 0f, 0f } },
        { 51, new[] { 0.004f, 0.003f, 0f, 0f } },
        { 56, new[] { 0.01f, 0.008f, 0.003f, 0f } },
        { 61, new[] { 0.004f, 0.003f, 0f, 0f } },
    };

    static Vector3 HeadWarp(float v, float angle, Vector3 p)
    {
        int px = Mathf.RoundToInt(v * 64f);
        float a = Mathf.Abs(angle);
        if (HeadProfile.TryGetValue(px, out var push))
        {
            int col = a < 1f ? 0 : a < 11f ? 1 : a < 29f ? 2 : a < 51f ? 3 : -1;
            if (col >= 0) p.z += push[col];
        }
        if (px >= 46 && px <= 56 && a > 60f && a < 100f) p.x *= 1.07f; // square jaw
        if (px >= 46 && a >= 119f) { p.z *= 0.84f; p.x *= 0.9f; }      // back of the neck
        return p;
    }

    static Mesh Lathe(Ring[] rings, int segs, Vector4 uv, float frontU, bool capTop, bool capBottom,
        float[] angles = null, System.Func<float, float, Vector3, Vector3> warp = null)
    {
        if (angles != null) segs = angles.Length - 1;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        int stride = segs + 1;
        foreach (var r in rings)
        {
            for (int j = 0; j <= segs; j++)
            {
                float t = angles != null ? angles[j] / 360f + frontU : (float)j / segs;
                float th = (t - frontU) * Mathf.PI * 2f;
                var pos = new Vector3(-Mathf.Sin(th) * r.rx, r.y, Mathf.Cos(th) * r.rz + r.z);
                if (warp != null) pos = warp(r.v, (t - frontU) * 360f, pos);
                verts.Add(pos);
                uvs.Add(new Vector2(Mathf.Lerp(uv.x, uv.z, t), Mathf.Lerp(uv.y, uv.w, r.v)));
            }
        }
        for (int i = 0; i < rings.Length - 1; i++)
        {
            Vector3 axis = new Vector3(0f, (rings[i].y + rings[i + 1].y) * 0.5f, (rings[i].z + rings[i + 1].z) * 0.5f);
            for (int j = 0; j < segs; j++)
            {
                int a = i * stride + j, b = a + 1, c = a + stride, d = c + 1;
                AddTri(verts, tris, a, c, b, axis);
                AddTri(verts, tris, b, c, d, axis);
            }
        }
        if (capTop) AddCap(verts, uvs, tris, rings[0], 0, segs, uv, Vector3.up);
        if (capBottom) AddCap(verts, uvs, tris, rings[rings.Length - 1], (rings.Length - 1) * stride, segs, uv, Vector3.down);
        return Finish(verts, uvs, tris);
    }

    static void AddCap(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Ring r, int start, int segs, Vector4 uv, Vector3 dir)
    {
        int centre = verts.Count;
        verts.Add(new Vector3(0f, r.y, r.z));
        uvs.Add(new Vector2((uv.x + uv.z) * 0.5f, Mathf.Lerp(uv.y, uv.w, r.v)));
        for (int j = 0; j < segs; j++)
        {
            int a = start + j, b = start + j + 1;
            Vector3 n = Vector3.Cross(verts[a] - verts[centre], verts[b] - verts[centre]);
            if (Vector3.Dot(n, dir) >= 0f) { tris.Add(centre); tris.Add(a); tris.Add(b); }
            else { tris.Add(centre); tris.Add(b); tris.Add(a); }
        }
    }

    // Adds the triangle wound so that it faces away from `axis`.
    static void AddTri(List<Vector3> verts, List<int> tris, int a, int b, int c, Vector3 axis)
    {
        Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
        if (n.sqrMagnitude < 1e-14f) return;
        Vector3 mid = (verts[a] + verts[b] + verts[c]) / 3f;
        Vector3 outward = mid - axis;
        outward.y = 0f;
        if (Vector3.Dot(n, outward) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }

    static Mesh Box(Vector3 size, Vector4 uv)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 h = size * 0.5f;
        Vector3[] normals = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
        foreach (var n in normals)
        {
            Vector3 up = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, n);
            int s = verts.Count;
            for (int k = 0; k < 4; k++)
            {
                float sx = (k == 0 || k == 3) ? -1f : 1f, sy = k < 2 ? -1f : 1f;
                verts.Add(Vector3.Scale(n + right * sx + up * sy, h));
                uvs.Add(new Vector2(sx < 0 ? uv.x : uv.z, sy < 0 ? uv.w : uv.y));
            }
            Vector3 fn = Vector3.Cross(verts[s + 1] - verts[s], verts[s + 2] - verts[s]);
            if (Vector3.Dot(fn, n) >= 0f) { tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); }
            else { tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); }
        }
        return Finish(verts, uvs, tris);
    }

    static Mesh Finish(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ---------- preview (does not save the scene) ----------

    public static void RebuildAndPreview()
    {
        SceneBuilder.BuildScene();
        RenderPreview();
    }

    // Renders a few stills of the characters to Logs/CharacterPreview for checking the look.
    [MenuItem("BaseballPrison/Render Character Preview")]
    public static void RenderPreview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Ground.unity", OpenSceneMode.Single);
        string dir = "Logs/CharacterPreview";
        Directory.CreateDirectory(dir);
        var npcs = Object.FindObjectsByType<Npc>(FindObjectsSortMode.InstanceID);
        System.Array.Sort(npcs, (a, b) => string.CompareOrdinal(a.name, b.name));
        // two first-years, the three seniors, then first-years walking / running / sitting
        if (npcs.Length >= 8)
        {
            int n = npcs.Length;
            npcs = new[] { npcs[0], npcs[1], npcs[n - 3], npcs[n - 2], npcs[n - 1], npcs[2], npcs[3], npcs[4] };
        }
        var stage = new Vector3(0f, 0f, 30f);
        for (int i = 0; i < npcs.Length && i < 8; i++)
        {
            npcs[i].transform.position = stage + new Vector3((i - 3.5f) * 0.75f, 0f, 0f);
            npcs[i].transform.rotation = Quaternion.Euler(0f, 180f + (i - 3.5f) * 12f, 0f);
            var limbs = npcs[i].GetComponentInChildren<NpcLimbs>();
            if (limbs == null) continue;
            if (i == 5) limbs.ApplyPose(0f, 1.2f, 1f, 0f);
            if (i == 6) limbs.ApplyPose(0f, 1.2f, 1f, 1f);
            if (i == 7) { limbs.transform.localPosition = new Vector3(0f, -0.6f, 0f); limbs.ApplyPose(1f, 0f, 0f, 0f); }
        }
        var camGo = new GameObject("PreviewCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 50f;
        Shot(cam, stage + new Vector3(0f, 1.3f, -4.6f), stage + new Vector3(0f, 0.95f, 0f), dir + "/group.png");
        Shot(cam, stage + new Vector3(-1.3f, 1.55f, -1.15f), stage + new Vector3(-1.5f, 1.5f, 0f), dir + "/face.png");
        Shot(cam, stage + new Vector3(3.6f, 1.0f, -2.2f), stage + new Vector3(1.6f, 0.8f, 0f), dir + "/poses.png");
        cam.fieldOfView = 35f;
        Shot(cam, stage + new Vector3(-0.55f, 1.68f, -1.0f), stage + new Vector3(-1.2f, 1.56f, 0f), dir + "/close.png");
        Shot(cam, stage + new Vector3(-2.6f, 1.6f, -0.9f), stage + new Vector3(-1.6f, 1.52f, 0f), dir + "/close2.png");
        cam.fieldOfView = 50f;
        Shot(cam, stage + new Vector3(0.4f, 1.5f, 3.2f), stage + new Vector3(0f, 1.0f, 0f), dir + "/back.png");
        cam.fieldOfView = 65f;
        Shot(cam, new Vector3(-8f, 1.65f, -4f), new Vector3(2f, 1.2f, 30f), dir + "/wide_field.png");
        Shot(cam, new Vector3(4f, 1.65f, 12f), new Vector3(-12f, 4f, -30f), dir + "/wide_school.png");
        Shot(cam, new Vector3(-50f, 1.65f, 20f), new Vector3(-70f, 2.5f, 40f), dir + "/wide_fence.png");
        Shot(cam, new Vector3(-7f, 1.65f, 2f), new Vector3(-15f, 1.1f, -5f), dir + "/bench_third.png");
        Shot(cam, new Vector3(0f, 1.65f, 0f), new Vector3(15f, 1.2f, -5f), dir + "/bench_first.png");
        Shot(cam, new Vector3(0f, 16f, 22f), new Vector3(0f, 0f, -3f), dir + "/bench_overview.png");
        Object.DestroyImmediate(camGo);
        Debug.Log("[CharacterArt] Preview written to " + dir);
    }

    static void Shot(Camera cam, Vector3 from, Vector3 lookAt, string path)
    {
        const int w = 640, h = 480;
        cam.transform.position = from;
        cam.transform.LookAt(lookAt);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
