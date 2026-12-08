using UnityEngine;

public sealed partial class HunterSchool
{
    readonly Transform[] boars = new Transform[3];
    readonly float[] boarDownUntil = new float[3];
    readonly Quaternion[] boarStandingPose = new Quaternion[3];
    const float BoarFallDuration = .24f;
    const float BoarGroundDuration = 2.5f;
    readonly Transform[,] boarLegs = new Transform[3, 4];
    readonly float[] boarSizes = { 1.10f, .72f, 1.29f };
    readonly float[] boarSpeeds = { 2.6f, 4.7f, 3.3f };
    int boarIndex, boarHits;
    readonly bool[] passed = new bool[3];
    int passedCount;
    float nextLessonAt = float.PositiveInfinity;
    string lessonResult;
    bool courseFinished;

    bool LessonEnding => !float.IsPositiveInfinity(nextLessonAt);

    void EndLesson(string message)
    {
        lessonResult = message;
        nextLessonAt = age + 2.6f;
    }

    void AdvanceCourse()
    {
        if (age < nextLessonAt) return;
        nextLessonAt = float.PositiveInfinity;
        if (lesson == Lesson.Weaving || lesson == Lesson.Rescue)
        {
            courseFinished = true;
            return;
        }
        SelectLesson(lesson == Lesson.Decision ? Lesson.Rescue : Lesson.Decision);
    }

    void Pass(Lesson completed)
    {
        int index = completed == Lesson.Rescue ? 2 : (int)completed;
        if (passed[index]) return;
        passed[index] = true;
        passedCount++;
    }

    float nextBoar = 4, boarAge, boarX;
    bool boarRunning, zoom;
    const float BoarWarning = 1.65f;
    const float CrossingEdge = 21;
    const float CrossingDistance = 11f;

    void BuildSchoolActivities()
    {
        var bristles = Paint("Boar dark bristles", "332920");
        var flank = Paint("Boar flank", "534031");
        var snout = Paint("Boar muzzle", "8A685C");
        var hoof = Paint("Boar hooves", "221C18");
        var tusk = Paint("Boar ivory", "D2B991");
        for (int i = 0; i < boars.Length; i++)
        {
            var pig = Group("奔跑野豬 " + (i + 1), stage, Vector3.zero);
            boars[i] = pig;
            pig.localScale = Vector3.one * boarSizes[i];
            Piece("Flank", pig, PrimitiveType.Sphere, flank, new(0,.87f,0), new(2.02f,1.16f,.78f),0,0,8);
            Piece("Shoulder", pig, PrimitiveType.Sphere, bristles, new(.50f,1.02f,0), new(1.17f,1.08f,.85f),0,0,-12);
            Piece("Head", pig, PrimitiveType.Sphere, flank, new(.98f,.89f,0), new(.92f,.62f,.58f),0,0,-23);
            Piece("Muzzle", pig, PrimitiveType.Sphere, snout, new(1.32f,.73f,0), new(.53f,.31f,.43f),0,0,-13);
            Piece("Nose", pig, PrimitiveType.Sphere, hoof, new(1.55f,.71f,0), new(.15f,.22f,.36f));
            Piece("Tail", pig, PrimitiveType.Sphere, bristles, new(-1.03f,.98f,0), new(.37f,.08f,.08f),0,0,27);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece("Ear", pig, PrimitiveType.Sphere, bristles, new(.85f,1.24f,side*.22f), new(.20f,.40f,.12f),side*22,0,14);
                Piece("Eye", pig, PrimitiveType.Sphere, hoof, new(1.11f,.99f,side*.249f), new(.077f,.06f,.034f));
                Piece("Tusk", pig, PrimitiveType.Sphere, tusk, new(1.32f,.71f,side*.203f), new(.082f,.235f,.06f),0,0,-38);
            }
            for (int spine = 0; spine < 13; spine++)
                Piece("Raised bristles", pig, PrimitiveType.Sphere, bristles, new(-.73f+spine*.106f,1.37f+spine*.017f,0),
                    new(.13f,.18f,.20f),0,0,30);

            for (int strand = 0; strand < 24; strand++)
            {
                float x = -.72f + strand % 8 * .17f;
                float y = .69f + strand / 8 * .18f;
                for (int side = -1; side <= 1; side += 2)
                    Piece("Coat markings",pig,PrimitiveType.Sphere,bristles,
                        new(x,y,side*(.37f-.063f*Mathf.Abs(x)-.16f*Mathf.Abs(y-.87f))),
                        new(.15f,.035f,.04f),0,0,18+strand%5*7);
            }

            for (int leg = 0; leg < 4; leg++)
            {
                var hip = Group("Moving leg",pig,new(leg < 2 ? -.62f : .64f,.68f,leg % 2 == 0 ? -.27f : .27f));
                boarLegs[i,leg] = hip;
                Piece("Upper leg", hip, PrimitiveType.Sphere, flank, new(0,-.19f,0), new(.25f,.51f,.22f));
                Piece("Shin", hip, PrimitiveType.Sphere, bristles, new(-.066f,-.39f,0), new(.14f,.34f,.14f),0,0,-16);
                Piece("Hoof", hip, PrimitiveType.Sphere, hoof, new(-.095f,-.54f,0), new(.20f,.13f,.16f));
            }
            pig.gameObject.SetActive(false);
        }

        BuildDecisionAndLoom();
    }

    void UpdateBoars(float dt)
    {
        if (boarIndex >= boars.Length || LessonEnding) return;
        if (!boarRunning)
        {
            nextBoar -= dt;
            if (nextBoar > 0) return;
            boarAge = 0;
            boarX = boarIndex == 1 ? CrossingEdge : -CrossingEdge;
            boarRunning = true;
            boars[boarIndex].gameObject.SetActive(true);
        }

        var pig = boars[boarIndex];
        float direction = boarIndex == 1 ? -1 : 1;
        boarAge += dt;
        float pace = boarSpeeds[boarIndex] * (.88f + .20f * Mathf.Sin(boarAge * 1.27f + boarIndex));
        boarX += direction * pace * dt;
        float z = CrossingDistance + boarIndex * 1.4f + Mathf.Sin(boarX * .16f) * .45f;
        float y = Ground(boarX,z) + Mathf.Abs(Mathf.Sin(boarAge * 9.2f)) * .11f;
        pig.SetPositionAndRotation(new(boarX,y,z),Quaternion.Euler(0,direction > 0 ? -4 : 176,Mathf.Sin(boarAge * 9.2f) * 2.7f));
        for (int leg = 0; leg < 4; leg++)
            boarLegs[boarIndex,leg].localRotation = Quaternion.Euler(0,0,
                Mathf.Sin(boarAge * 16 + (leg == 0 || leg == 3 ? 0 : Mathf.PI)) * 36);
        if (direction * boarX < CrossingEdge + 2) return;
        pig.gameObject.SetActive(false);
        FinishCrossing();
    }

    void FinishCrossing()
    {
        boarRunning = false;
        boarIndex++;
        nextBoar = Random.Range(2.8f,5.1f);
        if (boarIndex == boars.Length)
            EndLesson(boarHits >= 2 ? "竹弓射箭通過" : "竹弓射箭結束｜未命中兩頭");
    }

    void UpdateFallenBoars()
    {
        for (int i = 0; i < boars.Length; i++)
        {
            if (boarDownUntil[i] <= 0) continue;
            var pig = boars[i];
            if (age >= boarDownUntil[i])
            {
                pig.gameObject.SetActive(false);
                boarDownUntil[i] = 0;
                continue;
            }

            float elapsed = BoarFallDuration + BoarGroundDuration - (boarDownUntil[i] - age);
            float fall = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / BoarFallDuration));
            pig.rotation = boarStandingPose[i] * Quaternion.Euler(77 * fall, 0, 0);
        }
    }

    bool CheckRunningBoar(Vector3 from, Vector3 to)
    {
        if (!boarRunning) return false;
        Transform pig = boars[boarIndex];
        float plane = pig.position.z - .35f * boarSizes[boarIndex];
        if (from.z >= plane || to.z < plane) return false;
        var contact = Vector3.Lerp(from,to,Mathf.InverseLerp(from.z,to.z,plane));
        Vector3 offset = pig.InverseTransformPoint(contact);
        float x = (offset.x - .15f) / 1.3f, y = (offset.y - .90f) / .55f;
        if (x*x + y*y > 1f) return false;
        boarStandingPose[boarIndex] = pig.rotation;
        boarDownUntil[boarIndex] = age + BoarFallDuration + BoarGroundDuration;
        score += 75;
        boarHits++;
        if (boarHits == 2)
        {
            Pass(Lesson.Archery);
            feather = true;
            reward.gameObject.SetActive(true);
        }
        sounds.PlayOneShot(boarHits == 2 ? rewardSound : hitSound);
        Destroy(flyingArrow.gameObject);
        flyingArrow = null;
        pig.position = new Vector3(pig.position.x,Ground(pig.position.x,pig.position.z) + .08f,pig.position.z);
        FinishCrossing();
        if (LessonEnding) nextLessonAt = age + BoarFallDuration + BoarGroundDuration + .20f;
        Speak(boarHits == 2 ? "射箭過關！已獲得羽毛頭飾。" : $"命中奔跑的野豬。已命中 {boarHits} 頭。");
        return true;
    }

    void SelectLesson(Lesson selected)
    {
        if (lesson == selected) return;
        if (flyingArrow != null)
        {
            Destroy(flyingArrow.gameObject);
            flyingArrow = null;
        }
        foreach (var pig in boars) pig.gameObject.SetActive(false);
        lesson = selected;
        draw = 0;
        peak = 0;
        previousCharge = 0;
        suppressRelease = true;
        bow.gameObject.SetActive(selected == Lesson.Archery);
        observation.gameObject.SetActive(selected == Lesson.Decision);
        reward.gameObject.SetActive(feather && selected == Lesson.Archery);
        aimX = 0;
        aimY = 1.54f;
        zoom = false;
        loom.gameObject.SetActive(selected == Lesson.Weaving);
        if (selected == Lesson.Rescue) BeginRescue();
        if (selected == Lesson.Decision) ResetObservation();
        if (selected == Lesson.Archery)
            Speak("三頭野豬會依序跑過山徑，命中其中兩頭即可過關。");
    }

}
