using UnityEngine;

public sealed partial class HunterSchool
{
    [SerializeField] Transform trapBarrier;
    [SerializeField] Transform[] animalStudy;
    [SerializeField] Transform loom, shuttle;
    [SerializeField] Transform[] wovenRows = new Transform[8];
    int wovenCount;
    string loomFeedback = "從左邊開始。看下一格的圖樣，選擇向上或向下穿。";
    readonly bool[] weavePattern = new bool[4];
    int weaveErrors;
    float patternPreview = 3.8f, shuttleBeat;
    const float ShuttlePeriod = 1.24f;
    bool ShuttleReady => shuttleBeat >= .40f && shuttleBeat <= .74f;

    void BuildDecisionAndLoom()
    {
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