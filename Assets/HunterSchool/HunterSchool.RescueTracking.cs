using System.Collections.Generic;
using UnityEngine;

public sealed partial class HunterSchool
{
    enum TrackKind { WornBoot, Hoof, Paw }

    sealed class TrackSign
    {
        public Vector2 Position;
        public string Description;
    }

    readonly List<TrackSign> trackingSigns = new();
    Vector2[][] forestBranches;
    Vector2[] trackingBranch, escortRoute;
    AudioSource playerSteps, animalSteps;
    float nextTrackingWhistle, nextAnimal, playerStepDistance, listenUntil, trackingCueUntil;
    string trackingCue;

    void BuildTrackingRoutes()
    {
        int side = Random.value < .5f ? -1 : 1;
        bool fartherNorth = Random.value < .5f;
        Vector2 Turn(float x, float z) => new(side*x,z);
        Vector2 fork = Turn(3.5f,63);
        Vector2 bend = fartherNorth ? Turn(11,82) : Turn(19,77);
        Vector2 basin = fartherNorth ? Turn(17,98) : Turn(30,85);
        Vector2 refuge = fartherNorth ? Turn(18,111) : Turn(37,92);
        trackingBranch = new[]
        {
            fork, Turn(7,72), bend, basin, refuge
        };
        var hoofBranch = new[] { fork, Turn(-6,68), Turn(-14,78), Turn(-19,87) };
        var pawBranch = new[] { bend, Turn(7,90), Turn(-2,95), Turn(-12,96) };
        forestBranches = new[] { trackingBranch, hoofBranch, pawBranch };
        escortRoute = new[]
        {
            refuge, basin, bend, trackingBranch[1], fork, CampCenter
        };

        PlaceTrackSign(CampCenter,fork,.72f,TrackKind.WornBoot);
        PlaceTrackSign(fork,trackingBranch[1],.30f,TrackKind.WornBoot);
        PlaceTrackSign(bend,basin,.32f,TrackKind.WornBoot);
        PlaceTrackSign(basin,refuge,.70f,TrackKind.WornBoot);
        PlaceTrackSign(fork,hoofBranch[1],.63f,TrackKind.Hoof);
        PlaceTrackSign(bend,pawBranch[1],.60f,TrackKind.Paw);

        BuildRescueWoods(refuge,basin);
        // Broken rocks screen the refuge while leaving several approaches around it.
        var shale = Paint("Rescue ridge shale","57614E");
        var fern = Paint("Dark ridge vegetation","3B5234");
        for (int i = 0; i < 4; i++)
        {
            Vector2 spot = refuge + Turn(-3.4f+i*1.6f,-3.7f+(i%2)*.63f);
            if (!AwayFromRescueTrail(spot, 1.8f)) continue;
            Piece("稜線岩石",rescueStage,PrimitiveType.Sphere,shale,TrailGround(spot)+Vector3.up*.90f,
                new(2.9f,3.5f-i*.19f,1.96f),12,i*28,11);
            woodsObstacles.Add((spot,1.15f));
            Piece("岩縫灌木",rescueStage,PrimitiveType.Sphere,fern,TrailGround(spot)+Vector3.up*1.70f,
                new(1.96f,1.28f,1.18f),4,i*26,19);
        }

        playerSteps = Group("玩家踩過落葉",view.transform,Vector3.zero).gameObject.AddComponent<AudioSource>();
        playerSteps.playOnAwake = false;
        playerSteps.clip = Tone("Leaf step",87,.19f,.25f,true);
        Vector2 rustleOrigin = pawBranch[pawBranch.Length-2];
        animalSteps = Group("動物離開樹叢",rescueStage,TrailGround(rustleOrigin)+Vector3.up*.45f)
            .gameObject.AddComponent<AudioSource>();
        animalSteps.playOnAwake = false;
        animalSteps.spatialBlend = 1;
        animalSteps.rolloffMode = AudioRolloffMode.Linear;
        animalSteps.minDistance = 1.5f;
        animalSteps.maxDistance = 15;
        animalSteps.clip = Tone("Soft animal rustle",175,.66f,.36f,true);
    }

    void BuildFootpath(Vector2 start, Vector2 end, Material soil, Transform parent)
    {
        Vector2 direction = end - start;
        Vector2 edge = Vector2.Perpendicular(direction.normalized);
        int slices = Mathf.CeilToInt(direction.magnitude * 3);
        var vertices = new Vector3[(slices + 1)*3];
        var triangles = new int[slices*12];
        for (int i = 0; i <= slices; i++)
        {
            Vector2 center = Vector2.Lerp(start,end,i/(float)slices);
            float width = .68f + .16f * Mathf.Sin(center.x*1.7f+center.y*1.3f);
            vertices[i*3] = TrailGround(center-edge*width)+Vector3.up*.027f;
            vertices[i*3+1] = TrailGround(center)+Vector3.up*.035f;
            vertices[i*3+2] = TrailGround(center+edge*width)+Vector3.up*.027f;
            if (i == slices) continue;
            for (int j = 0; j < 2; j++)
            {
                int vertex = i*3+j, index = i*12+j*6;
                triangles[index] = vertex;
                triangles[index+1] = vertex+1;
                triangles[index+2] = vertex+3;
                triangles[index+3] = vertex+1;
                triangles[index+4] = vertex+4;
                triangles[index+5] = vertex+3;
            }
        }
        var mesh = new Mesh { name = "Forest footpath", vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        var path = Group("林間小徑",parent,Vector3.zero).gameObject;
        path.AddComponent<MeshFilter>().sharedMesh = mesh;
        path.AddComponent<MeshRenderer>().sharedMaterial = soil;
    }

    void PlaceTrackSign(Vector2 start, Vector2 end, float fraction, TrackKind kind)
    {
        Vector2 forward = (end-start).normalized;
        Vector2 right = new(forward.y,-forward.x);
        Vector2 center = Vector2.Lerp(start,end,fraction);
        string description = kind == TrackKind.WornBoot ? "缺角鞋印｜看鞋尖方向"
            : kind == TrackKind.Hoof ? "分瓣蹄印｜野豬"
            : "四趾爪印｜小動物";
        trackingSigns.Add(new TrackSign { Position = center, Description = description });
        var mud = Paint("Damp forest mud","826949");
        var ink = Paint("Compressed mud in tracks","3C2E22");
        float yaw = Mathf.Atan2(forward.x,forward.y) * Mathf.Rad2Deg;
        var patch = Group("足跡泥地", rescueStage, TrailGround(center));
        Piece("Exposed damp soil",patch,PrimitiveType.Sphere,mud,new(0,.046f,0),new(.98f,.027f,1.85f),0,yaw,0);
        float stride = kind == TrackKind.WornBoot ? .44f : .27f;
        const int printCount = 4;
        for (int i = 0; i < printCount; i++)
        {
            Vector2 point = center + forward*((i-(printCount-1)*.5f)*stride) + right*(i%2 == 0 ? -.14f : .13f);
            var print = Group("足印", rescueStage, TrailGround(point)+Vector3.up*.066f);
            print.rotation = Quaternion.Euler(0,yaw+(i%2 == 0 ? -5 : 8),0);
            if (kind == TrackKind.WornBoot)
            {
                Piece("Sole",print,PrimitiveType.Sphere,ink,new(0,0,.042f),new(.147f,.014f,.204f));
                Piece("Worn heel",print,PrimitiveType.Cube,ink,new(i%2 == 0 ? .010f : -.024f,0,-.103f),
                    new(i%2 == 0 ? .102f : .065f,.012f,.074f));
                for (int tread = 0; tread < 3; tread++)
                    Piece("Sole tread marks",print,PrimitiveType.Cube,mud,new(0,.008f,-.004f+tread*.038f),
                        new(.098f,.003f,.012f));
            }
            else if (kind == TrackKind.Hoof)
            {
                for (int toe = -1; toe <= 1; toe += 2)
                    Piece("Split hoof",print,PrimitiveType.Sphere,ink,new(toe*.037f,0,0),new(.060f,.012f,.115f),0,-toe*16,0);
            }
            else
            {
                Piece("Paw pad",print,PrimitiveType.Sphere,ink,new(0,0,-.028f),new(.091f,.012f,.065f));
                for (int toe = 0; toe < 4; toe++)
                    Piece("Toe pad",print,PrimitiveType.Sphere,ink,new((toe-1.5f)*.030f,0,.046f-.014f*Mathf.Abs(toe-1.5f)),
                        new(.029f,.011f,.039f));
            }
        }
    }

    bool CanWalkRescue(Vector2 position) =>
        WalkableWoodsGround(position) && !OverlapsHiker(position, chen.Root);

    TrackSign NearestTrack()
    {
        TrackSign nearest = null;
        float closest = 1.65f*1.65f;
        Vector2 here = TrailPosition(rescuePosition);
        foreach (var sign in trackingSigns)
        {
            float distance = (sign.Position - here).sqrMagnitude;
            if (distance >= closest) continue;
            nearest = sign;
            closest = distance;
        }
        return nearest;
    }

    AudioClip TrackingWhistle()
    {
        const int rate = 22050;
        var samples = new float[rate];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i/(float)rate;
            // Two short pulses, then a longer one. Animal noises never use this rhythm.
            float phase = time < .22f ? time : time < .47f ? time-.26f : time-.53f;
            float length = time < .47f ? .15f : .34f;
            float envelope = Mathf.Clamp01(phase*115) * Mathf.Clamp01((length-phase)*28);
            samples[i] = .39f * envelope * Mathf.Sin(2*Mathf.PI*(1230*time+36*time*time));
        }
        var clip = AudioClip.Create("Rescue two short one long",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void UpdateTrackingAudio(float moved, bool listen)
    {
        bool moving = moved > .0003f;
        playerStepDistance += moved;
        if (moving && playerStepDistance >= .79f)
        {
            playerSteps.pitch = Random.Range(.85f,1.11f);
            playerSteps.PlayOneShot(playerSteps.clip);
            playerStepDistance -= .79f;
        }
        if (rescuePhase != RescuePhase.Search) return;
        if (listen)
        {
            listenUntil = age + 5.5f;
            trackingCue = "靜聽｜兩短一長";
            trackingCueUntil = age + 2.8f;
        }
        bool listening = !moving && age < listenUntil;
        float distance = RescueDistance(chen.Root);
        float range = listening ? 31 : 19;
        if (distance < range && (age >= nextTrackingWhistle || listen && listening && !rescueWhistle.isPlaying))
        {
            rescueWhistle.volume = moving ? .45f : .82f;
            rescueWhistle.Play();
            nextTrackingWhistle = age + Random.Range(3.2f,5.1f);
            if (listening) DescribeTrackingSound(chen.Root,"哨聲",distance);
        }
        if (RescueDistance(animalSteps.transform) < 12 && age >= nextAnimal)
        {
            animalSteps.Play();
            nextAnimal = age + Random.Range(4.6f,7.1f);
            if (listening && age >= trackingCueUntil)
                DescribeTrackingSound(animalSteps.transform,"踩葉聲",RescueDistance(animalSteps.transform));
        }
    }

    void DescribeTrackingSound(Transform source, string sound, float distance)
    {
        Vector3 relative = Quaternion.Euler(0,-rescueYaw,0) * (source.position-rescuePosition);
        string direction = Mathf.Abs(relative.x) > Mathf.Abs(relative.z)*.80f
            ? (relative.x < 0 ? "偏左" : "偏右") : (relative.z < 0 ? "後方" : "前方");
        trackingCue = sound + "｜" + direction + (distance < 9 ? "（近）" : "（遠）");
        trackingCueUntil = age + 2.2f;
    }
}
