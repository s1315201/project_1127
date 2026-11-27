using UnityEngine;

public sealed partial class HunterSchool
{
    readonly struct Encounter
    {
        public readonly string Clue;
        public readonly bool CanCapture;

        public Encounter(string clue, bool canCapture)
        {
            Clue = clue;
            CanCapture = canCapture;
        }
    }

    readonly Encounter[] encounters =
    {
        new("有幼獸跟著母獸｜開放期間",false),
        new("單獨的成年獸｜開放期間",true),
        new("單獨的成年獸｜禁獵期間",false),
        new("已觀察到懷孕母獸｜開放期間",false),
        new("獨行的成年獸｜開放期間",true),
        new("單獨的幼獸｜開放期間",false)
    };
    int encounterIndex, identifiedAnimals;
    float observationTime;
    bool trapOperated, trapTriggered, guardianFinished;
    Transform trapBarrier;
    Material trapLight;
    static readonly Color TrapIdle = new(.31f,.66f,.58f);
    static readonly Color TrapArmed = new(1f,.59f,.22f);
    string guardianFeedback;
    Transform[] animalStudy;
    readonly Transform[,] studyLegs = new Transform[3,4];
    Transform loom, shuttle;
    readonly Transform[] wovenRows = new Transform[8];
    int wovenCount;
    string loomFeedback = "從左邊開始。看下一格的圖樣，選擇向上或向下穿。";
    float decisionPace, responseTime;
    const float ObservationWindow = 5.6f;
    readonly bool[] weavePattern = new bool[4];
    int weaveErrors;
    float patternPreview = 3.8f, shuttleBeat;
    const float ShuttlePeriod = 1.24f;
    bool ShuttleReady => shuttleBeat >= .40f && shuttleBeat <= .74f;

    void BuildDecisionAndLoom()
    {
        animalStudy = new Transform[3];
        for (int i = 0; i < animalStudy.Length; i++)
        {
            var study = Instantiate(boars[i],observation,false);
            study.name = "野豬觀察模型 " + (i + 1);
            study.localPosition = new((i - 1) * .56f,.11f,.55f + (i % 2) * .12f);
            study.localScale = Vector3.one * (i == 1 ? .49f : .25f);
            study.localRotation = Quaternion.Euler(0,-16,0);
            animalStudy[i] = study;
            int leg = 0;
            foreach (Transform part in study)
                if (part.name == "Moving leg") studyLegs[i,leg++] = part;
        }
        var stone = Paint("Shelter stone","666D59");
        var shrub = Paint("Shelter shrub","465C37");
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 5; i++)
            {
                float x = side * (1.9f + i * .22f);
                Piece("溪石遮蔽物",observation,PrimitiveType.Sphere,stone,
                    new(x,.48f + (i % 2)*.15f,-.04f + (i % 3)*.19f),
                    new(.84f,1.20f,.86f),0,i*28,i*9-16);
                Piece("遮蔽物草叢",observation,PrimitiveType.Sphere,shrub,
                    new(x,.96f + (i % 3)*.15f,.10f),new(.84f,.53f,.68f),0,i*29,0);
            }
        }
        BuildTrainingTrap();
        ResetObservation();

        var oak = Paint("Loom wood","8C5838");
        var dark = Paint("Loom pegs","463223");
        var linen = Paint("Loom warp","E9CEA1");
        var red = Paint("Loom vermilion thread","A53F30");
        var teal = Paint("Loom indigo thread","3D626A");
        var ochre = Paint("Loom ochre thread","E0A752");
        loom = Group("織布工作台",stage,new(0,.03f,3.8f));
        for (int side = -1; side <= 1; side += 2)
        {
            Piece("Frame upright",loom,PrimitiveType.Cube,oak,new(side*.82f,1.03f,0),new(.12f,1.82f,.12f));
            Piece("Frame foot",loom,PrimitiveType.Cube,dark,new(side*.82f,.10f,.05f),new(.20f,.15f,.66f));
            Piece("Tension bar",loom,PrimitiveType.Cylinder,dark,new(0,1.2f + side*.51f,0),new(.10f,.87f,.10f),0,0,90);
        }
        for (int i = 0; i < 21; i++)
            Piece("Vertical warp",loom,PrimitiveType.Cylinder,linen,new((i-10)*.067f,1.20f,-.02f),new(.013f,.51f,.013f));
        for (int row = 0; row < wovenRows.Length; row++)
        {
            var band = Group("Woven row " + (row + 1),loom,new(0,.76f + row*.113f,-.03f));
            wovenRows[row] = band;
            for (int col = -10; col <= 10; col++)
            {
                int span = 7 - Mathf.Abs(row*2-7);
                var thread = Mathf.Abs(col) == span ? ochre : Mathf.Abs(col) < span ? red : teal;
                Piece("Weft segment",band,PrimitiveType.Sphere,thread,
                    new(col*.067f,0,(col+row)%2 == 0 ? -.014f : .014f),new(.08f,.126f,.05f));
            }
            band.gameObject.SetActive(false);
        }
        shuttle = Piece("梭子",loom,PrimitiveType.Sphere,oak,new(-.82f,.77f,-.12f),new(.36f,.065f,.10f));
        NewWeavePattern();
        loom.gameObject.SetActive(false);
    }

    void BuildTrainingTrap()
    {
        var frame = Paint("Trap trainer frame","675445");
        trapLight = Paint("Trap trainer light","65C2AE");
        trapLight.EnableKeyword("_EMISSION");
        var device = Group("虛擬陷阱", observation, new(0,.15f,.71f));
        Piece("Training base",device,PrimitiveType.Cylinder,frame,new(0,-.025f,0),new(1.05f,.075f,.99f));
        var ring = Line("Training perimeter",device,trapLight,.029f,48);
        ring.loop = true;
        ring.alignment = LineAlignment.TransformZ;
        ring.transform.localRotation = Quaternion.Euler(90,0,0);
        ring.transform.localPosition = Vector3.up * .09f;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * 2 * Mathf.PI / ring.positionCount;
            ring.SetPosition(i,new(Mathf.Cos(angle)*.49f,Mathf.Sin(angle)*.43f,0));
        }
        trapBarrier = Group("Virtual capture lights",device,Vector3.zero);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 2 * Mathf.PI / 12;
            Piece("Training light pillar",trapBarrier,PrimitiveType.Cylinder,trapLight,
                new(Mathf.Cos(angle)*.49f,.49f,Mathf.Sin(angle)*.43f),new(.025f,.43f,.025f));
        }
    }

    void ResetObservation()
    {
        observationTime = 0;
        responseTime = 0;
        trapOperated = false;
        trapTriggered = false;
        guardianFeedback = "";
        decisionPace = ObservationWindow - encounterIndex * .24f;
        for (int i = 0; i < animalStudy.Length; i++)
            animalStudy[i].gameObject.SetActive(i == 1 || encounterIndex == 0);
        float scale = encounterIndex == 5 ? .27f : encounterIndex == 1 ? .38f : encounterIndex == 3 ? .58f : .49f;
        animalStudy[1].localScale = Vector3.one * scale;
        SetTrapLight(TrapIdle, false);
        PlaceStudyAnimals();
    }

    void SetTrapLight(Color tint, bool showBarrier)
    {
        trapLight.color = tint;
        trapLight.SetColor("_EmissionColor", tint * .75f);
        trapBarrier.gameObject.SetActive(showBarrier);
    }

    void PlaceStudyAnimals()
    {
        float direction = encounterIndex % 2 == 0 ? 1 : -1;
        float progress = Mathf.Clamp01(observationTime / decisionPace);
        float x = direction * Mathf.Lerp(-2.43f,2.43f,progress);
        for (int i = 0; i < animalStudy.Length; i++)
        {
            var animal = animalStudy[i];
            float step = trapTriggered ? 0 : observationTime*19;
            animal.localPosition = new(x+(i-1)*.46f,.21f + Mathf.Abs(Mathf.Sin(step+i))*.04f,.62f + (i%2)*.14f);
            animal.localRotation = Quaternion.Euler(0,direction > 0 ? -12 : 168,Mathf.Sin(step*.63f+i)*4);
            for (int leg = 0; leg < 4; leg++)
                studyLegs[i,leg].localRotation = Quaternion.Euler(0,0,Mathf.Sin(step+i+leg*Mathf.PI)*34);
        }
    }

    void Observe(float dt)
    {
        if (guardianFinished) return;
        if (trapTriggered)
        {
            responseTime -= dt;
            if (responseTime <= 0) NextDecision();
            return;
        }

        observationTime += dt;
        if (trapOperated && encounters[encounterIndex].CanCapture && observationTime >= decisionPace * .5f)
        {
            observationTime = Mathf.Min(observationTime,decisionPace*.57f);
            trapTriggered = true;
            responseTime = 1.15f;
            guardianFeedback = "捕捉成功，已辨識成年獸。";
            SetTrapLight(TrapArmed, true);
            sounds.PlayOneShot(hitSound);
        }
        PlaceStudyAnimals();
        if (trapTriggered || observationTime < decisionPace) return;
        foreach (var animal in animalStudy) animal.gameObject.SetActive(false);
        if (!trapOperated)
            FailDecision("動物進了遮蔽物，這次沒有完成辨識。");
        else
            NextDecision();
    }

    void OperateTrap(bool capture)
    {
        if (trapOperated || guardianFinished || observationTime < .45f || observationTime >= decisionPace) return;

        var animal = encounters[encounterIndex];
        if (capture != animal.CanCapture)
        {
            FailDecision(capture ? "辨識失敗｜這隻動物應放行。" : "辨識失敗｜這是開放情境的成年獸。");
            return;
        }
        if (capture && observationTime > decisionPace * .57f)
        {
            FailDecision("辨識逾時｜動物已經跑過陷阱。");
            return;
        }
        trapOperated = true;
        identifiedAnimals++;
        guardianFeedback = capture ? "陷阱已啟動，等成年獸進入光圈。" : "陷阱保持開放，讓動物通過。";
        SetTrapLight(capture ? TrapArmed : TrapIdle, false);
        if (!capture) sounds.PlayOneShot(hitSound);
    }

    void FailDecision(string message)
    {
        guardianFinished = true;
        guardianFeedback = message;
        SetTrapLight(new Color(.93f,.24f,.17f),false);
        sounds.PlayOneShot(releaseSound);
        EndLesson("獵與不獵失敗");
    }

    void NextDecision()
    {
        if (++encounterIndex < encounters.Length)
        {
            ResetObservation();
            return;
        }
        guardianFinished = true;
        Pass(Lesson.Decision);
        sounds.PlayOneShot(rewardSound);
        EndLesson("獵與不獵通過｜全部辨識正確");
    }

    void NewWeavePattern()
    {
        int pattern = Random.Range(1,13);
        if (pattern >= 5) pattern++;
        if (pattern >= 10) pattern++;
        for (int i = 0; i < weavePattern.Length; i++)
            weavePattern[i] = (pattern & (1 << i)) != 0;
        patternPreview = 3.8f;
        shuttleBeat = 0;
    }

    void TickLoom(float dt)
    {
        if (LessonEnding) return;
        if (patternPreview > 0)
        {
            patternPreview -= dt;
            return;
        }
        shuttleBeat = Mathf.Repeat(shuttleBeat + dt,ShuttlePeriod);
        float nextRowY = .76f + Mathf.Min(wovenCount,7)*.113f;
        float swing = Mathf.Sin(shuttleBeat / ShuttlePeriod * Mathf.PI);
        shuttle.localPosition = new(Mathf.Lerp(wovenCount % 2 == 0 ? -.82f : .82f,0,swing),nextRowY,-.14f);
    }

    void Weave(bool over)
    {
        if (LessonEnding || patternPreview > 0) return;
        if (!ShuttleReady || over != weavePattern[wovenCount % weavePattern.Length])
        {
            weaveErrors++;
            if (weaveErrors == 3)
            {
                EndLesson("山林織布結束｜失誤達三次");
                return;
            }
            loomFeedback = ShuttleReady ? "方向錯了。拆回這組開頭，重新記花紋。" : "梭子還沒到準點。這組重新開始。";
            int start = wovenCount - wovenCount % weavePattern.Length;
            while (wovenCount > start) wovenRows[--wovenCount].gameObject.SetActive(false);
            patternPreview = 3f;
            shuttleBeat = 0;
            sounds.PlayOneShot(releaseSound);
            return;
        }
        wovenRows[wovenCount++].gameObject.SetActive(true);
        shuttleBeat = 0;
        if (wovenCount == wovenRows.Length)
        {
            loomFeedback = "兩組花紋都織好了。";
            Pass(Lesson.Weaving);
            EndLesson("山林織布通過");
            sounds.PlayOneShot(rewardSound);
            return;
        }
        if (wovenCount % weavePattern.Length == 0)
        {
            NewWeavePattern();
            loomFeedback = "第一組完成。記住下一組的四個方向。";
        }
        else loomFeedback = "繼續下一排。梭子進入金色區時出手。";
        sounds.PlayOneShot(hitSound);
    }
}