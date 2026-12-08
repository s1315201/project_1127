using System.Collections.Generic;
using UnityEngine;

public sealed partial class HunterSchool
{
    static readonly Vector2 CampCenter = new(0, 52);
    static readonly Vector2 WoodsCenter = new(0, 80);
    static readonly Vector2 WoodsRadius = new(45, 39);
    readonly List<(Vector2 center, float radius)> woodsObstacles = new();
    readonly Queue<Vector2> chenFootsteps = new();
    Vector2 lastEscortFootstep;
    Light characterFill;

    bool InsideWoods(Vector2 position)
    {
        Vector2 p = position - WoodsCenter;
        return new Vector2(p.x / WoodsRadius.x,p.y / WoodsRadius.y).sqrMagnitude < 1;
    }

    bool WalkableWoodsGround(Vector2 position)
    {
        if (!InsideWoods(position)) return false;
        foreach (var obstacle in woodsObstacles)
            if ((position-obstacle.center).sqrMagnitude < obstacle.radius*obstacle.radius) return false;
        return true;
    }

    bool ClearRescueSegment(Vector2 from, Vector2 to)
    {
        int steps = Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/.17f));
        for (int i = 1; i <= steps; i++)
            if (!WalkableWoodsGround(Vector2.Lerp(from,to,i/(float)steps))) return false;
        return true;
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
        RenderSettings.fogDensity = .046f;
        RenderSettings.ambientSkyColor = new(.72f,.77f,.79f);
        RenderSettings.ambientGroundColor = new(.36f,.31f,.25f);

        var bark = Paint("Deep forest cedar bark","544437");
        var leaf = Paint("Deep forest canopy","354E37");
        var fern = Paint("Fern frond","54683F");
        var stone = Paint("Deep forest slate","555951");
        var mulch = Paint("Forest leaf litter","665340");
        var random = new System.Random(1152);
        float Range(float min, float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
        bool ClearGround(Vector2 point, float gap) =>
            Vector2.Distance(point,CampCenter) > 6 + gap
            && Vector2.Distance(point,refuge) > 2.5f + gap
            && Vector2.Distance(point,bottle) > 1.5f + gap
            && trackingSigns.TrueForAll(sign => Vector2.Distance(point,sign.Position) > 1.4f + gap);

        for (int i = 0; i < 164; i++)
        {
            var point = WoodsCenter + new Vector2(Range(-45,45),Range(-39,39));
            if (!InsideWoods(point) || !ClearGround(point,.65f)) continue;
            float height = Range(4.5f,9), radius = Range(.17f,.30f);
            Vector3 basePoint = TrailGround(point);
            Branch(bark,basePoint,basePoint+new Vector3(Range(-.3f,.3f),height,Range(-.45f,.45f)),radius*2);
            woodsObstacles.Add((point,radius+.23f));
            for (int crown = 0; crown < 3; crown++)
                Detail(PrimitiveType.Sphere,leaf,basePoint+new Vector3(Range(-1.3f,1.3f),height*.83f+crown*.78f,Range(-1.3f,1.3f)),
                    new(Range(2.7f,4.9f),Range(1.5f,2.8f),Range(2.5f,4.3f)),Quaternion.Euler(0,Range(0,360),13));
        }

        for (int i = 0; i < 530; i++)
        {
            var point = WoodsCenter + new Vector2(Range(-45,45),Range(-39,39));
            if (!InsideWoods(point) || !ClearGround(point,.1f)) continue;
            Vector3 at = TrailGround(point);
            if (i % 13 == 0)
            {
                float width = Range(.7f,1.7f);
                Detail(PrimitiveType.Sphere,stone,at+Vector3.up*.24f,
                    new(width,Range(.65f,1.3f),width*.8f),Quaternion.Euler(8,Range(0,360),12));
                woodsObstacles.Add((point,width*.47f));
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
