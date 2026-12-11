using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class HunterSchool : MonoBehaviour
{
    static readonly Color Fog = new(.56f, .68f, .60f);
    readonly Dictionary<string, Material> materials = new();
    readonly Dictionary<PrimitiveType, Mesh> shapes = new();
    readonly Dictionary<Material, List<CombineInstance>> scenery = new();
    [SerializeField] Transform stage, bow;
    [SerializeField] MeshRenderer forestFloor;
    [SerializeField] Camera view;
    [SerializeField] LineRenderer limbs, cord;
    Vector3 eye = new(0, 2.05f, -5.4f);

    Material Paint(string name, string hex)
    {
        if (materials.TryGetValue(name, out var existing)) return existing;
        ColorUtility.TryParseHtmlString("#" + hex, out var tint);
        var material = new Material(surfaceShader != null ? surfaceShader : Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = tint };
        material.SetFloat("_Smoothness", .13f);
        materials.Add(name, material);
        return material;
    }

    Mesh Shape(PrimitiveType shape)
    {
        if (shapes.TryGetValue(shape, out var mesh)) return mesh;
        var sample = GameObject.CreatePrimitive(shape);
        mesh = sample.GetComponent<MeshFilter>().sharedMesh;
        sample.SetActive(false);
        if (Application.isPlaying)
            Destroy(sample);
        else
            DestroyImmediate(sample);
        shapes.Add(shape, mesh);
        return mesh;
    }

    Transform Model(string label, Transform parent, PrimitiveType shape, Material paint, Vector3 position, Vector3 size, Quaternion rotation)
    {
        var item = new GameObject(label).transform;
        item.SetParent(parent, false);
        item.SetLocalPositionAndRotation(position, rotation);
        item.localScale = size;
        item.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(shape);
        item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
        return item;
    }

    void Detail(PrimitiveType shape, Material paint, Vector3 position, Vector3 size, Quaternion rotation)
    {
        if (!scenery.TryGetValue(paint, out var parts)) scenery.Add(paint, parts = new());
        parts.Add(new CombineInstance { mesh = Shape(shape), transform = Matrix4x4.TRS(position, rotation, size) });
    }

    void Branch(Material paint, Vector3 start, Vector3 end, float thickness)
    {
        var difference = end - start;
        Detail(PrimitiveType.Cylinder, paint, (start + end) / 2, new(thickness, difference.magnitude / 2, thickness),
            Quaternion.FromToRotation(Vector3.up, difference));
    }

    float Ground(float x, float z)
    {
        float edges = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Abs(x) - 3) / 16));
        return -.18f + Mathf.PerlinNoise(x * .12f + 15, z * .13f + 9) * (.34f + edges * 4)
            + Mathf.Max(0, z - 23) * .07f + edges * .3f;
    }

    void BuildForest()
    {
        stage = new GameObject("花東山林").transform;
        view = Camera.main;
        view.transform.position = eye;
        view.fieldOfView = 49;
        view.farClipPlane = 260;
        view.allowHDR = false;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Fog;
        view.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Fog;
        RenderSettings.fogDensity = .023f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new(.68f, .76f, .81f);
        RenderSettings.ambientEquatorColor = new(.37f, .46f, .32f);
        RenderSettings.ambientGroundColor = new(.23f, .20f, .14f);
        foreach (var light in stage.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Light>()))
        {
            if (light.type != LightType.Directional) continue;
            light.transform.rotation = Quaternion.Euler(34, -42, 0);
            light.color = new(1f, .82f, .59f);
            light.intensity = 1.65f;
            light.shadows = LightShadows.Soft;
        }

        var terrain = new GameObject("山徑與坡地");
        terrain.transform.SetParent(stage, false);
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int z = 0; z <= 138; z++)
        for (int x = 0; x <= 120; x++)
        {
            float px = x - 60, pz = z - 18;
            vertices.Add(new Vector3(px, Ground(px, pz), pz));
            uv.Add(new Vector2(px / 120 + .5f, (pz + 18) / 138));
            if (x == 120 || z == 138) continue;
            int a = z * 121 + x;
            triangles.AddRange(new[] { a, a + 121, a + 1, a + 1, a + 121, a + 122 });
        }
        var groundMesh = new Mesh();
        groundMesh.SetVertices(vertices);
        groundMesh.SetUVs(0, uv);
        groundMesh.SetTriangles(triangles, 0);
        groundMesh.RecalculateNormals();
        terrain.AddComponent<MeshFilter>().sharedMesh = groundMesh;
        var soil = Paint("Forest floor", "FFFFFF");
        var texture = new Texture2D(1024, 1024);
        var pixels = new Color32[1024 * 1024];
        var moss = new Color(.23f, .30f, .16f);
        var earth = new Color(.54f, .40f, .25f);
        for (int y = 0; y < 1024; y++)
        for (int x = 0; x < 1024; x++)
        {
            float p = Mathf.PerlinNoise(x * .037f, y * .037f);
            float center = 512 + Mathf.Sin(y * .028f) * 5;
            float path = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(20, 39, Mathf.Abs(x - center) + p * 9));
            pixels[y * 1024 + x] = Color.Lerp(moss, earth, path) * (.73f + p * .37f + Mathf.PerlinNoise(x * .4f, y * .4f) * .22f);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        soil.mainTexture = texture;
        forestFloor = terrain.AddComponent<MeshRenderer>();
        forestFloor.sharedMaterial = soil;

        var bark = Paint("Bark", "493226");
        var bamboo = Paint("Bamboo", "637143");
        var nodes = Paint("Bamboo joints", "383F25");
        var leaves = new[] { Paint("Canopy shadow", "254B33"), Paint("Canopy", "3E6742"), Paint("Canopy tips", "678452"), Paint("Sunlit foliage", "92934F") };
        var rock = Paint("Slate", "626A58");
        var random = new System.Random(342);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        Quaternion Turn() => Quaternion.Euler(Range(-25, 25), Range(0, 360), Range(-25, 25));

        for (int i = 0; i < 195; i++)
        {
            float z = Range(-9, 83);
            float x = Range(4.2f, 42) * (i % 2 == 0 ? 1 : -1);
            var foot = new Vector3(x, Ground(x,z), z);
            float h = Range(3.9f, 10.8f);
            var crown = foot + new Vector3(Range(-1.2f, 1.2f), h, Range(-1, 1));
            Branch(bark, foot, crown, h * .063f);
            for (int j = 0; j < 5; j++)
            {
                var tip = crown + new Vector3(Range(-2.7f, 2.7f), Range(-1.2f, 1.8f), Range(-2.3f, 2.3f));
                Branch(bark, Vector3.Lerp(foot, crown, .58f), tip, .14f);
                Detail(PrimitiveType.Sphere, leaves[(i+j)%4], tip, new(Range(2, 4.9f), Range(1.2f, 2.8f), Range(2, 4.5f)), Turn());
            }
        }
        for (int cluster = 0; cluster < 28; cluster++)
        {
            float cx = Range(4.4f, 11f) * (cluster % 2 == 0 ? 1 : -1), cz = Range(-6, 33);
            for (int i = 0; i < 7; i++)
            {
                float x = cx + Range(-.65f, .65f), z = cz + Range(-.9f,.9f), h = Range(4, 8.2f);
                var foot = new Vector3(x, Ground(x, z), z);
                var top = foot + new Vector3(Range(-.7f,.7f), h, Range(-.55f,.55f));
                Branch(bamboo, foot, top, .105f);
                for (int j = 1; j < 9; j++)
                {
                    var joint = Vector3.Lerp(foot, top, j / 9f);
                    Branch(nodes, joint, joint + Vector3.up * .028f, .118f);
                    if (j < 4) continue;
                    float sign = j % 2 == 0 ? 1 : -1;
                    Detail(PrimitiveType.Sphere, leaves[(i+j)%4], joint + new Vector3(.42f * sign, -.06f, 0),
                        new(1.1f, .10f, .37f), Quaternion.Euler(0, Range(-65,65), -18 * sign));
                }
            }
        }
        for (int i = 0; i < 640; i++)
        {
            float x = Range(2.6f, 21) * (i % 2 == 0 ? 1 : -1), z = Range(-8, 47);
            var foot = new Vector3(x, Ground(x,z), z);
            if (i % 9 == 0)
            {
                float size = Range(.25f, 1.4f);
                Detail(PrimitiveType.Sphere, rock, foot, new(size * 1.5f, size * .72f, size), Turn());
                continue;
            }
            for (int blade = 0; blade < 4; blade++)
            {
                float angle = blade * 90 + Range(0, 55);
                Quaternion tilt = Quaternion.Euler(0, angle, 0) * Quaternion.Euler(0, 0, 47);
                Detail(PrimitiveType.Sphere, leaves[(i+blade)%4], foot + tilt * Vector3.up * .18f,
                    new(.055f, Range(.25f,.69f), .12f), tilt);
            }
        }

        var fallen = Paint("Dry leaves", "9D6338");
        var gravel = Paint("Path gravel", "927B5B");
        for (int i = 0; i < 490; i++)
        {
            float z = Range(-5, 20), x = Range(-3.4f, 3.4f);
            var at = new Vector3(x, Ground(x,z) + .015f, z);
            float size = Range(.035f,.19f);
            Detail(PrimitiveType.Cube, i % 3 == 0 ? gravel : fallen, at,
                new(size,.013f,size*.62f), Quaternion.Euler(0,Range(0,360),Range(-6,6)));
        }

        var timber = Paint("Split timber", "745038");
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 5; i++)
            {
                float x = side * 3.15f, z = -2 + i * 2.25f;
                var foot = new Vector3(x, Ground(x,z), z);
                Branch(timber, foot, foot + Vector3.up * .89f, .21f);
                if (i == 4) continue;
                var next = new Vector3(x, Ground(x,z+2.25f), z+2.25f);
                Branch(bamboo, foot + Vector3.up * .67f, next + Vector3.up * .67f, .095f);
                Branch(bamboo, foot + Vector3.up * .40f, next + Vector3.up * .40f, .073f);
            }
        }
        FlushScenery(stage);
        BuildRange();
    }

    void FlushScenery(Transform parent)
    {
        foreach (var batch in scenery)
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(batch.Value.ToArray());
            var group = new GameObject(batch.Key.name);
            group.transform.SetParent(parent, false);
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.AddComponent<MeshRenderer>().sharedMaterial = batch.Key;
        }
        scenery.Clear();
    }
}
