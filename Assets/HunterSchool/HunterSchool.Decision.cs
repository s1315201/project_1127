using UnityEngine;

public sealed partial class HunterSchool
{
    enum StudySpecies { Boar, Muntjac, Macaque, Magpie, Pheasant }
    enum StudyCondition { Adult, TwoAdults, WithYoung, ClosedTime, ClosedArea }

    readonly struct Encounter
    {
        public readonly StudySpecies Species;
        public readonly StudyCondition Condition;

        public Encounter(StudySpecies species, StudyCondition condition)
        {
            Species = species;
            Condition = condition;
        }

        bool Listed => Species == StudySpecies.Boar || Species == StudySpecies.Muntjac;
        public bool CanCapture => Listed && Condition != StudyCondition.ClosedTime && Condition != StudyCondition.ClosedArea;
        public string Name => Species switch
        {
            StudySpecies.Boar => "臺灣野豬",
            StudySpecies.Muntjac => "臺灣山羌",
            StudySpecies.Macaque => "臺灣獼猴",
            StudySpecies.Magpie => "臺灣藍鵲",
            _ => "藍腹鷴"
        };
        public string Clue => Condition switch
        {
            StudyCondition.TwoAdults => "開放區　核准時段　兩隻成體",
            StudyCondition.WithYoung => "開放區　核准時段　成體與幼體同行",
            StudyCondition.ClosedTime => "開放區　休獵時段　一隻成體",
            StudyCondition.ClosedArea => "禁捕區　核准時段　一隻成體",
            _ => "開放區　核准時段　一隻成體"
        };
        public string Reason => !Listed ? "這個物種不在本次演練的捕捉名單內。"
            : Condition switch
            {
                StudyCondition.ClosedTime => "目前是休獵時段，應放行。",
                StudyCondition.ClosedArea => "動物位在禁捕區內，應放行。",
                _ => "等成體單獨進入光圈時捕捉；幼體一律放行。"
            };
    }

    const int DecisionRoundCount = 8;
    const float CaptureRadius = .53f;
    const float CrossingStart = 2.8f;
    const float AnimalSpacing = 1.48f;
    readonly Encounter[] encounters = new Encounter[DecisionRoundCount];
    readonly string[] decisionMistakes = new string[DecisionRoundCount];
    int encounterIndex, identifiedAnimals;
    Transform decisionDisplay;
    Transform firstAnimal, followingAnimal;
    LineRenderer captureRing;
    float crossingDistance, crossingSpeed, crossingDirection;
    bool firstAnimalIsYoung;
    bool DecisionFinished => encounterIndex == DecisionRoundCount;
    bool DecisionPassed => identifiedAnimals * 100 >= DecisionRoundCount * 60;

    void BeginDecision()
    {
        encounterIndex = 0;
        identifiedAnimals = 0;
        var eligible = new[]
        {
            new Encounter(StudySpecies.Boar, StudyCondition.Adult),
            new Encounter(StudySpecies.Boar, StudyCondition.WithYoung),
            new Encounter(StudySpecies.Muntjac, StudyCondition.WithYoung),
            new Encounter(StudySpecies.Muntjac, StudyCondition.TwoAdults)
        };
        Shuffle(eligible);
        System.Array.Copy(eligible, encounters, 3);
        encounters[3] = new(StudySpecies.Macaque, (StudyCondition)Random.Range(0, 3));
        encounters[4] = new(StudySpecies.Magpie, (StudyCondition)Random.Range(0, 3));
        encounters[5] = new(StudySpecies.Pheasant, (StudyCondition)Random.Range(0, 3));
        var restrictions = new[] { StudyCondition.ClosedTime, StudyCondition.ClosedArea };
        Shuffle(restrictions);
        encounters[6] = new((StudySpecies)Random.Range(0, 2), restrictions[0]);
        encounters[7] = new((StudySpecies)Random.Range(0, 2), restrictions[1]);
        if (Random.value < .5f)
            encounters[7] = eligible[3];
        Shuffle(encounters);

        if (animalStudy != null)
            foreach (var animal in animalStudy)
                if (animal != null) animal.gameObject.SetActive(false);
        if (trapBarrier != null) trapBarrier.parent.gameObject.SetActive(false);
        Piece("動物觀察平台",observation,PrimitiveType.Cube,Paint("Study platform","594335"),
            new(0,.17f,.65f),new(6.6f,.12f,1.35f));
        captureRing = Line("捕捉區光圈",observation,Paint("Study ring","8BCDAB"),.045f,40);
        captureRing.transform.localPosition = new(0,.25f,.65f);
        captureRing.loop = true;
        for (int i = 0; i < captureRing.positionCount; i++)
        {
            float angle = 2 * Mathf.PI * i / captureRing.positionCount;
            captureRing.SetPosition(i,new(Mathf.Cos(angle)*CaptureRadius,0,Mathf.Sin(angle)*.47f));
        }
        ShowDecisionAnimals();
    }

    static void Shuffle<T>(T[] items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (items[i], items[other]) = (items[other], items[i]);
        }
    }

    Transform AnimalInCaptureZone()
    {
        if (Mathf.Abs(firstAnimal.localPosition.x) <= CaptureRadius) return firstAnimal;
        if (followingAnimal != null && Mathf.Abs(followingAnimal.localPosition.x) <= CaptureRadius) return followingAnimal;
        return null;
    }

    void AnswerDecision(bool capture)
    {
        if (lesson != Lesson.Decision || DecisionFinished) return;
        var encounter = encounters[encounterIndex];
        var target = capture ? AnimalInCaptureZone() : null;
        bool caughtYoung = target != null && encounter.Condition == StudyCondition.WithYoung
            && ((target == firstAnimal) == firstAnimalIsYoung);
        string error = capture
            ? target == null ? "出手時光圈裡沒有動物。"
                : caughtYoung ? "光圈裡的是幼體，應讓牠通過。" : encounter.CanCapture ? null : "捕捉了本批應放行的動物。"
            : encounter.CanCapture ? "本批有符合演練條件的成體，錯過了捕捉時機。" : null;
        decisionMistakes[encounterIndex] = error;
        if (error == null) identifiedAnimals++;
        encounterIndex++;
        if (DecisionFinished)
        {
            if (DecisionPassed) Pass(Lesson.Decision);
            sounds.PlayOneShot(DecisionPassed ? rewardSound : releaseSound);
        }
        else
        {
            sounds.PlayOneShot(error == null ? hitSound : releaseSound);
            ShowDecisionAnimals();
        }
    }

    void TickDecision(float dt)
    {
        crossingDistance += crossingSpeed * dt;
        PlaceCrossingAnimal(firstAnimal,0);
        if (followingAnimal != null) PlaceCrossingAnimal(followingAnimal,AnimalSpacing);
        if (crossingDistance > 2 * CrossingStart + (followingAnimal == null ? 0 : AnimalSpacing))
            AnswerDecision(false);
    }

    void PlaceCrossingAnimal(Transform animal, float delay)
    {
        float travel = crossingDistance - delay;
        animal.gameObject.SetActive(travel >= 0 && travel <= 2 * CrossingStart);
        animal.localPosition = new(crossingDirection * (travel - CrossingStart),
            Mathf.Abs(Mathf.Sin(travel * 13)) * .037f,0);
        animal.localRotation = Quaternion.Euler(0,crossingDirection > 0 ? -16 : 164,Mathf.Sin(travel * 13) * 3);
    }

    void ShowDecisionAnimals()
    {
        if (decisionDisplay != null)
        {
            decisionDisplay.gameObject.SetActive(false);
            Destroy(decisionDisplay.gameObject);
        }
        var encounter = encounters[encounterIndex];
        bool juvenile = encounter.Condition == StudyCondition.WithYoung;
        bool pair = juvenile || encounter.Condition == StudyCondition.TwoAdults;
        decisionDisplay = Group("動物觀察展示", observation, new(0,.23f,.65f));
        firstAnimal = BuildStudyAnimal(encounter.Species);
        followingAnimal = pair ? Instantiate(firstAnimal, decisionDisplay, false) : null;
        firstAnimalIsYoung = juvenile && Random.value < .5f;
        if (juvenile) (firstAnimalIsYoung ? firstAnimal : followingAnimal).localScale *= .58f;
        crossingDistance = -.5f;
        crossingSpeed = Random.Range(1.12f,1.56f);
        crossingDirection = Random.value < .5f ? -1 : 1;
        PlaceCrossingAnimal(firstAnimal,0);
        if (followingAnimal != null) PlaceCrossingAnimal(followingAnimal,AnimalSpacing);
    }

    Transform BuildStudyAnimal(StudySpecies species)
    {
        if (species == StudySpecies.Boar)
        {
            var boar = Instantiate(boars[0], decisionDisplay, false);
            boar.localRotation = Quaternion.Euler(0,-19,0);
            boar.localScale = Vector3.one * .63f;
            boar.gameObject.SetActive(true);
            return boar;
        }
        var animal = Group(species.ToString(), decisionDisplay, Vector3.zero);
        animal.localRotation = Quaternion.Euler(0,-16,0);
        if (species == StudySpecies.Magpie || species == StudySpecies.Pheasant)
        {
            BuildStudyBird(animal, species == StudySpecies.Magpie);
            return animal;
        }

        bool macaque = species == StudySpecies.Macaque;
        var coat = macaque ? Paint("Macaque grey coat","736A55") : Paint("Muntjac russet coat","A26844");
        var dark = Paint("Study dark features","282720");
        var face = macaque ? Paint("Macaque bare face","C28F76") : Paint("Muntjac throat","CCAB81");
        Piece("Body",animal,PrimitiveType.Sphere,coat,new(0,.52f,0),new(1.04f,.57f,.48f));
        Piece("Neck",animal,PrimitiveType.Sphere,coat,new(.38f,.69f,0),new(.31f,.57f,.30f),0,0,-25);
        Piece("Head",animal,PrimitiveType.Sphere,coat,new(.57f,.92f,0),new(.43f,.38f,.36f));
        Piece("Muzzle",animal,PrimitiveType.Sphere,face,new(.73f,.86f,0),new(.28f,.23f,.29f));
        Piece("Nose",animal,PrimitiveType.Sphere,dark,new(.86f,.86f,0),new(.08f,.07f,.10f));
        for (int side = -1; side <= 1; side += 2)
        {
            Piece("Ear",animal,PrimitiveType.Sphere,coat,new(.51f,1.07f,side*.16f),
                macaque ? new(.15f,.14f,.10f) : new(.14f,.32f,.09f), side*23,0,18);
            Piece("Eye",animal,PrimitiveType.Sphere,dark,new(.67f,.98f,side*.143f),new(.06f,.055f,.04f));
            for (int end = -1; end <= 1; end += 2)
                Piece("Leg",animal,PrimitiveType.Capsule,coat,new(end*.33f,.25f,side*.16f),
                    new(.13f,.25f,.14f),0,0,end*9);
        }
        Piece("Tail",animal,PrimitiveType.Sphere,coat,new(macaque ? -.71f : -.53f,.54f,0),
            macaque ? new(.62f,.09f,.10f) : new(.23f,.11f,.12f),0,0,-32);
        if (!macaque)
            Piece("Chest marking",animal,PrimitiveType.Sphere,face,new(.49f,.67f,0),new(.13f,.26f,.24f),0,0,-25);
        return animal;
    }

    void BuildStudyBird(Transform bird, bool magpie)
    {
        var blue = magpie ? Paint("Magpie blue plumage","4579BD") : Paint("Pheasant blue plumage","244D82");
        var dark = Paint("Bird dark hood","222A36");
        var white = Paint("Bird white feathers","EBE9DF");
        var red = Paint("Bird red markings","BD4137");
        Piece("Body",bird,PrimitiveType.Sphere,blue,new(0,.47f,0),new(.83f,.42f,.37f),0,0,12);
        Piece("Head",bird,PrimitiveType.Sphere,dark,new(.35f,.76f,0),new(.36f,.37f,.32f));
        Piece("Beak",bird,PrimitiveType.Sphere,red,new(.55f,.72f,0),new(.23f,.095f,.11f));
        Piece("Long tail",bird,PrimitiveType.Sphere,magpie ? blue : white,new(-.66f,.45f,0),
            new(1.05f,.095f,.23f),0,0,-9);
        if (magpie)
            Piece("White tail tip",bird,PrimitiveType.Sphere,white,new(-1.06f,.51f,0),new(.23f,.076f,.16f));
        for (int side = -1; side <= 1; side += 2)
        {
            Piece("Wing",bird,PrimitiveType.Sphere,magpie ? blue : white,new(-.07f,.48f,side*.17f),
                new(.53f,.22f,.10f),0,0,14);
            if (!magpie)
                Piece("Red face patch",bird,PrimitiveType.Sphere,red,new(.43f,.79f,side*.15f),new(.14f,.14f,.035f));
            Piece("Eye",bird,PrimitiveType.Sphere,dark,new(.46f,.82f,side*.161f),new(.045f,.045f,.035f));
            Piece("Leg",bird,PrimitiveType.Cylinder,red,new(.04f,.16f,side*.09f),new(.043f,.15f,.044f));
        }
    }

    void DrawDecision(float w, float h)
    {
        if (DecisionFinished)
        {
            DrawDecisionReview(w, h);
            return;
        }
        const float width = 702;
        float x = (w-width)*.5f, y = h-186;
        Panel(x,y,width,160);
        var encounter = encounters[encounterIndex];
        Text($"第 {encounterIndex + 1} 批 / {DecisionRoundCount}　{encounter.Name}",x+18,y+6,width-36,35,body,Gold);
        Text(encounter.Clue,x+18,y+40,width-36,31,body,Paper);
        Text("演練｜只捕捉開放區、核准時段內的臺灣野豬或山羌成體。等成體進光圈。",x+18,y+70,width-36,25,small,Muted);
        if (GUI.Button(new Rect(x+18,y+106,319,39),"1　捕捉光圈內的動物",button)) AnswerDecision(true);
        else if (GUI.Button(new Rect(x+365,y+106,319,39),"2　整批放行",button)) AnswerDecision(false);
    }

    void DrawDecisionReview(float w, float h)
    {
        const float width = 758;
        float x = (w-width)*.5f, y = (h-544)*.5f;
        Panel(x,y,width,544);
        Text($"{(DecisionPassed ? "通過" : "未通過")}　{identifiedAnimals} / {DecisionRoundCount} 批正確　{(float)identifiedAnimals / DecisionRoundCount:P1}",x+22,y+13,width-44,48,title,Gold);
        Text("過關門檻為 60%。以下列出失誤和下次的做法。",x+24,y+67,width-48,31,body,Paper);
        float row = y+112;
        for (int i = 0; i < DecisionRoundCount; i++)
        {
            var encounter = encounters[i];
            if (decisionMistakes[i] == null) continue;
            Text($"第 {i+1} 批　{encounter.Name}　{decisionMistakes[i]}",x+24,row,width-48,23,small,Gold);
            Text(encounter.Reason,x+24,row+21,width-48,24,small,Paper);
            row += 45;
        }
        if (identifiedAnimals == DecisionRoundCount)
            Text("全部判斷正確。",x+24,row,width-48,30,body,Paper);
        if (GUI.Button(new Rect(x+width-259,y+488,235,42),"繼續山林救援",button))
            SelectLesson(Lesson.Rescue);
    }
}
