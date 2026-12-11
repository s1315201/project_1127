using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class HunterSchool
{
    enum RescuePhase { Briefing, Search, Escort, Complete }

    Transform rescueStage, rescueBottle;
    RescueHiker chen, yu;
    RescuePhase rescuePhase;
    Vector3 rescuePosition;
    float rescueYaw, rescueStep;
    string rescueNote;
    float rescueNoteUntil;
    AudioSource rescueWhistle;
    TrackSign currentRescueSign;
    bool noticedRescueBottle;

    static Vector2 TrailPosition(Vector3 p) => new(p.x, p.z);
    Vector3 TrailGround(Vector2 p) => new(p.x, Ground(p.x, p.y), p.y);

    void BeginRescue()
    {
        rescuePhase = RescuePhase.Briefing;
        rescuePosition = TrailGround(CampCenter + new Vector2(0,-2.6f));
        rescueYaw = 0;
        view.transform.position = rescuePosition + Vector3.up * 1.67f;
        BuildRescueSite();
    }

    void BuildRescueSite()
    {
        rescueStage = Group("山林救援", stage, Vector3.zero);
        yu = BuildRescueHiker("小語", TrailGround(CampCenter + new Vector2(-.75f, -.12f)), true);
        yu.Root.rotation = Quaternion.Euler(0, 158, 0);
        BuildTrackingRoutes();
        Vector2 refuge = trackingBranch[trackingBranch.Length-1];
        Vector2 towardTrail = trackingBranch[trackingBranch.Length-2] - refuge;
        chen = BuildRescueHiker("阿辰", TrailGround(refuge), false);
        chen.Root.rotation = Quaternion.LookRotation(new Vector3(towardTrail.x,0,towardTrail.y));
        var wood = Paint("Camp timber", "563E2C");

        Vector2 fireCenter = CampCenter + new Vector2(.88f, .23f);
        var fire = Group("營火", rescueStage, TrailGround(fireCenter));
        woodsObstacles.Add((fireCenter,.65f));
        var stone = Paint("Campfire stones", "655D49");
        var ember = Paint("Flames", "E78638");
        var flame = Paint("Flame center", "FFCF68");
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4;
            Piece("Fire ring", fire, PrimitiveType.Sphere, stone,
                new(.41f * Mathf.Cos(angle), .07f, .41f * Mathf.Sin(angle)), new(.26f,.19f,.24f));
        }
        Piece("Firewood", fire, PrimitiveType.Cylinder, wood, new(0,.13f,0), new(.11f,.33f,.11f), 0,25,90);
        Piece("Firewood", fire, PrimitiveType.Cylinder, wood, new(0,.16f,0), new(.10f,.31f,.10f), 0,-48,90);
        Piece("Outer flame", fire, PrimitiveType.Sphere, ember, new(0,.30f,0), new(.24f,.45f,.20f), 0,0,13);
        Piece("Flame core", fire, PrimitiveType.Sphere, flame, new(-.015f,.26f,-.065f), new(.12f,.28f,.12f), 0,0,-9);
        var fireLight = Group("Campfire light", fire, new(0,.71f,0)).gameObject.AddComponent<Light>();
        fireLight.color = new(1,.62f,.25f);
        fireLight.range = 5;
        fireLight.intensity = 2.2f;

        rescueBottle = Group("登山水壺", rescueStage, TrailGround(trackingBranch[trackingBranch.Length-2]));
        var mossGreen = Paint("Bottle green", "5D7853");
        Piece("Bottle", rescueBottle, PrimitiveType.Cylinder, mossGreen,
            new(0,.134f,0), new(.14f,.12f,.14f), 0,0,-12);
        Piece("Bottle lid", rescueBottle, PrimitiveType.Cylinder, wood,
            new(.028f,.263f,0), new(.085f,.03f,.085f), 0,0,-12);

        BuildCharacterFill();
        rescueWhistle = Group("阿辰的求救哨", chen.Root, new(0,.9f,0)).gameObject.AddComponent<AudioSource>();
        rescueWhistle.playOnAwake = false;
        rescueWhistle.spatialBlend = 1;
        rescueWhistle.rolloffMode = AudioRolloffMode.Linear;
        rescueWhistle.maxDistance = 32;
        rescueWhistle.clip = TrackingWhistle();
        yu.LookToward(rescuePosition,0);
        chen.LookToward(rescuePosition,0);
    }

    float RescueDistance(Transform target) =>
        Vector2.Distance(TrailPosition(rescuePosition), TrailPosition(target.position));

    void UpdateRescue(float dt, Keyboard keyboard)
    {
        if (LessonEnding || rescueStage == null) return;

        var pad = Gamepad.current;
        Vector2 movement = pad?.leftStick.ReadValue() ?? Vector2.zero;
        float turning = pad?.rightStick.x.ReadValue() ?? 0;
        if (movement.sqrMagnitude < .20f * .20f) movement = Vector2.zero;
        if (Mathf.Abs(turning) < .20f) turning = 0;
        if (keyboard != null)
        {
            bool left = keyboard.aKey.isPressed, right = keyboard.dKey.isPressed;
            bool forward = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            bool back = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
            bool turnLeft = keyboard.leftArrowKey.isPressed, turnRight = keyboard.rightArrowKey.isPressed;
            if (left || right || forward || back || turnLeft || turnRight)
            {
                movement = new((right ? 1 : 0) - (left ? 1 : 0), (forward ? 1 : 0) - (back ? 1 : 0));
                turning = (turnRight ? 1 : 0) - (turnLeft ? 1 : 0);
            }
        }
        rescueYaw = Mathf.Repeat(rescueYaw + Mathf.Clamp(turning,-1,1) * 116f * dt, 360f);
        Vector2 previous = TrailPosition(rescuePosition);
        Vector2 destination = GetRescueDestination(previous, movement, rescueYaw, dt);
        float moved = Vector2.Distance(previous, destination);
        if (moved > .0003f)
            rescuePosition = TrailGround(destination);

        UpdateRescueProximity();

        UpdateTrackingAudio(moved, keyboard?.qKey.wasPressedThisFrame == true
            || pad?.leftShoulder.wasPressedThisFrame == true);
        if (rescuePhase == RescuePhase.Escort) EscortChen(dt);
        UpdateCharacterFill();
        yu.LookToward(rescuePosition,dt);
        if (rescuePhase == RescuePhase.Search || chen.Cutout != null)
            chen.LookToward(rescuePosition,dt);
    }

    Vector2 GetRescueDestination(Vector2 previous, Vector2 movement, float yaw, float dt)
    {
        Vector2 step = Vector2.ClampMagnitude(movement,1) * (2.7f * Mathf.Min(dt,.05f));
        Quaternion heading = Quaternion.Euler(0,yaw,0);
        Vector2 forward = TrailPosition(heading * new Vector3(0,0,step.y));
        Vector2 sideways = TrailPosition(heading * new Vector3(step.x,0,0));
        Vector2 destination = previous + forward + sideways;
        if (CanWalkRescue(destination)) return destination;
        if (step.x == 0 || step.y == 0) return previous;
        if (CanWalkRescue(previous + forward)) return previous + forward;
        return CanWalkRescue(previous + sideways) ? previous + sideways : previous;
    }

    void UpdateRescueProximity()
    {
        if (rescuePhase == RescuePhase.Briefing && RescueDistance(yu.Root) < 2.05f)
        {
            rescuePhase = RescuePhase.Search;
            ShowRescueNote("營火後方｜缺角鞋印、兩短一長的哨聲");
            return;
        }
        if (rescuePhase != RescuePhase.Search) return;
        if (RescueDistance(chen.Root) < 1.7f)
        {
            rescuePhase = RescuePhase.Escort;
            chen.Pose(0);
            lastEscortFootstep = TrailPosition(chen.Root.position);
            ShowRescueNote("放慢腳步，帶阿辰回營火");
            rescueWhistle.Stop();
        }
        else if (!noticedRescueBottle && RescueDistance(rescueBottle) < 1.5f)
        {
            noticedRescueBottle = true;
            ShowRescueNote("阿辰的水壺｜停下聽哨聲");
        }
        else
        {
            var sign = NearestTrack();
            if (sign != null && sign != currentRescueSign) ShowRescueNote(sign.Description);
            currentRescueSign = sign;
        }
    }

    void ShowRescueNote(string note)
    {
        rescueNote = note;
        rescueNoteUntil = age + 4.5f;
    }

    void EscortChen(float dt)
    {
        Vector2 current = TrailPosition(chen.Root.position);
        Vector2 player = TrailPosition(rescuePosition);
        float gap = Vector2.Distance(current,player);
        if (chenFootsteps.Count == 0 && (lastEscortFootstep-current).sqrMagnitude > .01f)
            lastEscortFootstep = current;
        if (gap < 5.3f && Vector2.Distance(player,lastEscortFootstep) >= .27f
            && ClearRescueSegment(lastEscortFootstep,player))
        {
            chenFootsteps.Enqueue(player);
            lastEscortFootstep = player;
        }
        if (gap < 5.3f && gap > 1.18f && chenFootsteps.Count > 0)
        {
            Vector2 waypoint = chenFootsteps.Peek();
            Vector2 next = Vector2.MoveTowards(current, waypoint, 1.62f * dt);
            if ((next - current).sqrMagnitude > .000001f)
            {
                Vector3 forward = new(next.x - current.x, 0, next.y - current.y);
                chen.Root.rotation = Quaternion.RotateTowards(chen.Root.rotation, Quaternion.LookRotation(forward), 290 * dt);
                chen.Root.position = TrailGround(next);
                rescueStep += Vector2.Distance(current, next) * 8.8f;
                chen.Pose(Mathf.Sin(rescueStep) * 25);
            }
            if (next == waypoint) chenFootsteps.Dequeue();
        }
        else chen.Pose(0);

        if (Vector2.Distance(player,CampCenter) > 2.5f || Vector2.Distance(current,CampCenter) > 2.7f) return;
        rescuePhase = RescuePhase.Complete;
        Pass(Lesson.Rescue);
        sounds.PlayOneShot(rewardSound);
        EndLesson("山林救援成功｜阿辰安全回到營地");
    }

    void DrawRescue(float w, float h)
    {
        string status = rescuePhase == RescuePhase.Briefing ? "走近小語開始搜索"
            : rescuePhase == RescuePhase.Search ? "尋找阿辰"
            : rescuePhase == RescuePhase.Escort ? "護送阿辰回營地" : "阿辰已安全回營";
        string note = age < rescueNoteUntil ? rescueNote : null;
        if (rescuePhase == RescuePhase.Escort && RescueDistance(chen.Root) >= 5)
            note = "等阿辰跟上";
        if (rescuePhase == RescuePhase.Search && age < trackingCueUntil)
            note = trackingCue;
        float width = Mathf.Min(w-76,480);
        float height = note == null ? 37 : 64;
        float top = h-36-height;
        Panel(38,top,width,height);
        Text(status,53,top+4,width-30,28,body,Gold);
        if (note != null) Text(note,53,top+34,width-30,26,small,Paper);
    }

}
