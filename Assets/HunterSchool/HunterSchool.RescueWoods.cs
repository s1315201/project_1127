using System.Collections.Generic;
using UnityEngine;

public sealed partial class HunterSchool
{
    static readonly Vector2 CampCenter = new(0, 52);
    static readonly Rect RescueBounds = Rect.MinMaxRect(-56, -14, 56, 116);
    readonly List<(Vector2 center, float radius)> woodsObstacles = new();
    readonly Queue<Vector2> chenFootsteps = new();
    Vector2 lastEscortFootstep;
    Light characterFill;

    bool WalkableWoodsGround(Vector2 position)
    {
        if (!RescueBounds.Contains(position)) return false;
        if (OverlapsHiker(position, yu.Root)) return false;
        foreach (var obstacle in woodsObstacles)
            if ((position-obstacle.center).sqrMagnitude < obstacle.radius*obstacle.radius) return false;
        return true;
    }

    static bool OverlapsHiker(Vector2 position, Transform hiker) =>
        (TrailPosition(hiker.position) - position).sqrMagnitude < .74f * .74f;

    bool AwayFromRescueTrail(Vector2 point, float clearance)
    {
        for (int i = 1; i < escortRoute.Length; i++)
        {
            Vector2 start = escortRoute[i - 1], segment = escortRoute[i] - start;
            float along = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            if ((point - start - segment * along).sqrMagnitude < clearance * clearance) return false;
        }
        return true;
    }

    bool ClearRescueSegment(Vector2 from, Vector2 to)
    {
        int steps = Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/.17f));
        for (int i = 1; i <= steps; i++)
            if (!WalkableWoodsGround(Vector2.Lerp(from,to,i/(float)steps))) return false;
        return true;
    }

    void BuildRescueRidges()
    {
        var corners = new[]
        {
            RescueBounds.min, new Vector2(RescueBounds.xMax, RescueBounds.yMin),
            RescueBounds.max, new Vector2(RescueBounds.xMin, RescueBounds.yMax)
        };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var edgeOffsets = new int[corners.Length + 1];
        for (int edge = 0; edge < corners.Length; edge++)
        {
            Vector2 start = corners[edge], end = corners[(edge + 1) % corners.Length];
            Vector2 tangent = (end - start).normalized;
            Vector2 outward = new(tangent.y, -tangent.x);
            int segments = Mathf.CeilToInt(Vector2.Distance(start, end) / 1.3f);
            int first = edgeOffsets[edge] = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, i / (float)segments);
                float height = Mathf.Lerp(4.4f, 9.6f, Mathf.PerlinNoise(point.x * .19f + 12, point.y * .19f + 7));
                vertices.Add(TrailGround(point - outward * 1.25f) - Vector3.up * .05f);
                vertices.Add(TrailGround(point - outward * .12f) + Vector3.up * (height * .66f));
                vertices.Add(TrailGround(point + outward * 3.6f) + Vector3.up * height);
                if (i == segments) continue;
                int a = first + i * 3;
                triangles.AddRange(new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4,
                    a + 1, a + 4, a + 2, a + 2, a + 4, a + 5 });
            }
        }
        // Join the four strips at the corners.
        edgeOffsets[corners.Length] = vertices.Count;
        for (int i = 0; i < corners.Length; i++)
        {
            int nextEdge = edgeOffsets[i + 1];
            int a = nextEdge - 3, b = nextEdge % vertices.Count;
            triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1,
                a + 1, b + 1, a + 2, a + 2, b + 1, b + 2 });
        }
        var ridge = Group("山林邊界岩壁", rescueStage, Vector3.zero).gameObject;
        var mesh = new Mesh { name = "Rescue perimeter ridge" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        ridge.AddComponent<MeshFilter>().sharedMesh = mesh;
        ridge.AddComponent<MeshRenderer>().sharedMaterial = Paint("Mossy ridge stone", "475044");
    }

    void BuildRescueWoods(Vector2 refuge, Vector2 bottle)
    {
        var soil = Paint("Unbroken forest ground","FFFFFF");
        const int size = 512;
        var texture = new Texture2D(size,size);
        var pixels = new Color32[size*size];
        var moss = new Color(.29f,.33f,.20f);
        var needles = new Color(.43f,.36f,.24f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float patch = Mathf.PerlinNoise(x*.057f,y*.057f);
            float grain = Mathf.PerlinNoise(x*.71f+11,y*.66f+19);
            pixels[y*size+x] = Color.Lerp(moss,needles,Mathf.SmoothStep(.05f,.90f,patch)) * (.75f + grain*.42f);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        soil.mainTexture = texture;
        forestFloor.sharedMaterial = soil;
        RenderSettings.fogDensity = .038f;
        RenderSettings.ambientSkyColor = new(.61f,.68f,.72f);
        RenderSettings.ambientGroundColor = new(.26f,.25f,.20f);
        BuildRescueRidges();

        var bark = Paint("Deep forest cedar bark","544437");
        var leaf = Paint("Deep forest canopy","354E37");
        var darkLeaf = Paint("Cedar shade","293D2E");
        var understory = Paint("Forest undergrowth","3A5035");
        var fern = Paint("Fern frond","54683F");
        var stone = Paint("Deep forest slate","555951");
        var mulch = Paint("Forest leaf litter","665340");
        var random = new System.Random(1152);
        float Range(float min, float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
        bool ClearGround(Vector2 point, float gap) =>
            Vector2.Distance(point,CampCenter) > 3.6f + gap
            && Vector2.Distance(point,refuge) > 2.5f + gap
            && Vector2.Distance(point,bottle) > 1.5f + gap
            && trackingSigns.TrueForAll(sign => Vector2.Distance(point,sign.Position) > 1.4f + gap);
        for (int i = 0; i < 560; i++)
        {
            var point = new Vector2(Range(-55,55),Range(29,115));
            if (!ClearGround(point,.65f) || !AwayFromRescueTrail(point,1.45f)) continue;
            if (woodsObstacles.Exists(tree => (tree.center - point).sqrMagnitude < 2.25f)) continue;
            float height = Range(4.4f,11), radius = Range(.20f,.43f);
            float crownWidth = Range(3.4f,6.2f);
            Vector3 basePoint = TrailGround(point);
            Vector3 top = basePoint + new Vector3(Range(-.35f,.35f),height,Range(-.4f,.4f));
            Branch(bark,basePoint,top,radius*2);
            woodsObstacles.Add((point,radius+.24f));
            Detail(PrimitiveType.Sphere, darkLeaf, top - Vector3.up * (height * .24f),
                new(crownWidth, height * .35f, crownWidth * .86f), Quaternion.Euler(0,Range(0,360),13));
            Detail(PrimitiveType.Sphere, leaf, top - Vector3.up * (height * .08f),
                new(crownWidth*.72f,height*.38f,crownWidth*.64f), Quaternion.Euler(0,Range(0,360),-10));
        }

        for (int i = 0; i < 845; i++)
        {
            var point = new Vector2(Range(-55,55),Range(31,115));
            if (!ClearGround(point,.1f)) continue;
            Vector3 at = TrailGround(point);
            if (i % 13 == 0 && AwayFromRescueTrail(point,1.7f))
            {
                float width = Range(.7f,1.7f);
                Detail(PrimitiveType.Sphere,stone,at+Vector3.up*.24f,
                    new(width,Range(.65f,1.3f),width*.8f),Quaternion.Euler(8,Range(0,360),12));
                woodsObstacles.Add((point,width*.47f));
            }
            else if (i % 5 == 0 && AwayFromRescueTrail(point,1.1f))
            {
                Detail(PrimitiveType.Sphere, understory, at + Vector3.up * .47f,
                    new(Range(1.1f,2.8f),Range(.65f,1.45f),Range(.9f,2f)),Quaternion.Euler(0,Range(0,360),12));
            }
            else if (i % 3 == 0)
            {
                for (int blade = 0; blade < 5; blade++)
                {
                    var angle = Quaternion.Euler(0,blade*72+Range(-12,12),43);
                    Detail(PrimitiveType.Sphere,fern,at+angle*Vector3.up*.26f,
                        new(.065f,Range(.4f,.8f),.14f),angle);
                }
            }
            else
                Detail(PrimitiveType.Cube,mulch,at+Vector3.up*.024f,new(Range(.08f,.37f),.017f,.10f),
                    Quaternion.Euler(0,Range(0,360),0));
        }
        FlushScenery(rescueStage);
    }

    void BuildCharacterFill()
    {
        characterFill = Group("反射天光",rescueStage,Vector3.zero).gameObject.AddComponent<Light>();
        characterFill.type = LightType.Point;
        characterFill.color = new(.83f,.89f,1);
        characterFill.range = 3.2f;
        characterFill.intensity = 1.25f;
        UpdateCharacterFill();
    }

    void UpdateCharacterFill()
    {
        Transform subject = RescueDistance(yu.Root) < 4 ? yu.Root : chen.Root;
        characterFill.enabled = RescueDistance(subject) < 4;
        if (characterFill.enabled)
            characterFill.transform.position = subject.position + subject.forward*.82f + Vector3.up*1.56f;
    }
}
