using UnityEngine;

public sealed partial class HunterSchool
{
    static readonly Color Paper = new(.96f,.91f,.76f);
    static readonly Color Gold = new(.94f,.72f,.39f);
    static readonly Color Muted = new(.72f,.78f,.67f);
    static readonly Color Ink = new(.052f,.09f,.074f,.94f);
    Font uiFont;
    GUIStyle title, body, small, button;

    void Styles()
    {
        uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Noto Sans CJK TC", "Arial" }, 27);
        GUIStyle Style(int size, FontStyle weight)
        {
            return new GUIStyle(GUI.skin.label) { font = uiFont, fontSize = size, fontStyle = weight, clipping = TextClipping.Clip };
        }
        title = Style(35, FontStyle.Bold);
        body = Style(19, FontStyle.Normal);
        small = Style(14, FontStyle.Normal);
        button = new GUIStyle(GUI.skin.button) { font = uiFont, fontSize = 16, fontStyle = FontStyle.Bold };
        button.normal.textColor = Paper;
    }

    void Block(float x,float y,float w,float h, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void Text(string value, float x, float y, float w, float h, GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        GUI.Label(new Rect(x,y,w,h),value,style);
    }

    void Panel(float x,float y,float w,float h)
    {
        Block(x,y,w,h,Ink);
        Block(x,y,w,1.5f,new Color(.75f,.62f,.36f,.72f));
    }

    void OnGUI()
    {
        if (view == null) return;
        if (title == null) Styles();
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        float w = Screen.width / scale, h = Screen.height / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        if (!courseStarted)
        {
            DrawCourseIntro(w,h);
            return;
        }

        if (courseFinished)
        {
            float x = (w-510)/2, y = (h-208)/2;
            Panel(x,y,510,208);
            Text(passedCount >= 2 ? "獵人學校挑戰勝利" : "獵人學校挑戰結束",x+24,y+18,460,58,title,Paper);
            Text($"通過 {passedCount} / 3 關　·　兩關以上獲勝",x+24,y+82,460,36,body,Gold);
            Text($"射箭命中 {boarHits} 頭　辨識 {identifiedAnimals} / {DecisionRoundCount}　救援 {(rescuePhase == RescuePhase.Complete ? "成功" : "未完成")}",x+24,y+115,460,32,small,Muted);
            if (GUI.Button(new Rect(x+24,y+160,166,34),"R　重新挑戰",button))
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
            return;
        }

        if (lesson == Lesson.Archery)
        {
            var p = view.WorldToScreenPoint(Reticle);
            float x = p.x / scale, y = h - p.y / scale;
            float r = 11 + (1 - draw) * 7;
            if (p.z > 0)
            {
                Block(x-r-3,y-1,9,2,Paper);
                Block(x+r-6,y-1,9,2,Paper);
                Block(x-1,y-r-3,2,9,Paper);
                Block(x-1,y+r-6,2,9,Paper);
                Block(x-1.5f,y-1.5f,3,3,Gold);
            }
            Panel(38,h-161,294,75);
            Text("弓弦蓄力",52,h-154,125,24,small,Paper);
            Text($"{Mathf.RoundToInt(draw*100)}%",267,h-154,62,24,small,Gold);
            Block(55,h-121,258,7,new Color(.28f,.31f,.24f));
            Block(55,h-121,258*draw,7,Gold);
            for (int i = 1; i < 5; i++) Block(55+i*51.6f,h-121,2,7,Ink);
            Panel(w-230,h-161,192,75);
            string direction = Mathf.Abs(wind) < .25f ? "風平" : wind > 0 ? "→ 向右" : "← 向左";
            Text("即時風向",w-215,h-155,100,23,small,Muted);
            Text($"{direction}   {Mathf.Abs(wind):0.0}",w-216,h-130,172,36,body,Paper);

            if (GUI.Button(new Rect(w-230,h-72,192,36),zoom ? "Z   回到 1×" : "Z   放大至 1.8×",button)) zoom = !zoom;
            DrawBoarWarning(w,h);
            if (resultTime > 0)
                Text(feedback,356,h-143,w-601,39,body,Paper);
        }
        else if (lesson == Lesson.Decision) DrawDecision(w,h);
        else if (lesson == Lesson.Rescue) DrawRescue(w,h);
        else DrawWeaving(w,h);
        if (LessonEnding)
        {
            float x = (w-490)/2, y = h*.29f;
            Panel(x,y,490,97);
            Text(lessonResult,x+18,y+12,455,36,body,Gold);
            Text(lesson == Lesson.Rescue || lesson == Lesson.Weaving ? "即將顯示挑戰結果" : "即將進入下一關",x+18,y+52,455,31,small,Paper);
        }
    }

    void StartCourse()
    {
        courseStarted = true;
        // Release any held shooting control before starting to draw the first arrow.
        suppressRelease = true;
    }

    void DrawCourseIntro(float w,float h)
    {
        const float width = 650, height = 446;
        float x = (w-width)*.5f, y = (h-height)*.5f;
        Block(0,0,w,h,new Color(.019f,.037f,.026f,.53f));
        Panel(x,y,width,height);
        Text("山林獵人學校",x+28,y+18,width-56,55,title,Gold);
        Text("通過三關中的任兩關，即完成挑戰。",x+28,y+76,width-56,32,body,Paper);
        DrawIntroLesson("第一關　竹弓射箭","瞄準移動的野豬，命中三頭中的兩頭。",x,y+126,width);
        string archeryControls = UnityEngine.InputSystem.Joystick.current != null
            ? "龍頭瞄準、油門蓄力、煞車放箭，按 C 校正油門。"
            : "方向鍵瞄準、按住空白鍵拉弓、放開空白鍵射箭。";
        Text(archeryControls,x+28,y+185,width-56,24,small,Muted);
        DrawIntroLesson("第二關　動物觀察與判讀","觀察動物進入光圈的時機，八批判斷正確五批即可過關。",x,y+213,width);
        DrawIntroLesson("第三關　山林救援","跟著足跡和哨聲找到阿辰，護送他回營地。",x,y+290,width);
        Text("WASD 移動、← → 轉身、Q 靜聽。",x+28,y+349,width-56,24,small,Muted);
        Text("也可以按 Enter 開始",x+28,y+386,270,34,small,Muted);
        if (GUI.Button(new Rect(x+width-248,y+380,220,44),"開始第一關",button))
            StartCourse();
    }

    void DrawIntroLesson(string name,string instruction,float x,float y,float width)
    {
        Block(x+28,y,width-56,1,new Color(.75f,.62f,.36f,.28f));
        Text(name,x+28,y+7,width-56,31,body,Gold);
        Text(instruction,x+28,y+37,width-56,28,small,Paper);
    }

    void DrawBoarWarning(float w,float h)
    {
        if (boarIndex >= boars.Length || LessonEnding) return;
        bool approaching = !boarRunning && nextBoar <= BoarWarning;
        if (boarRunning)
        {
            var projected = view.WorldToViewportPoint(boars[boarIndex].position + Vector3.up);
            approaching = (boarIndex == 1 ? projected.x > 1.04f : projected.x < -.04f)
                && (boarIndex == 1 ? boarX > 0 : boarX < 0);
        }
        if (!approaching) return;
        bool right = boarIndex == 1;
        float x = right ? w - 226 : 38;
        float y = h * .37f;
        Color alert = new(.87f,.16f,.13f,.81f + Mathf.Sin(age*10)*.16f);
        Block(x,y,188,62,new Color(.18f,.047f,.039f,.93f));
        Block(x,y,4,62,alert);
        Text("!",x+13,y+4,34,53,title,alert);
        Text(right ? "右側有野豬" : "左側有野豬",x+47,y+15,137,33,body,Paper);
    }

    void DrawWeaving(float w,float h)
    {
        float x = (w-680)/2, y = h-190;
        Panel(x,y,680,164);
        Text("山林織布",x+18,y+8,250,34,body,Paper);
        Text($"完成 {wovenCount} / 8 排　失誤 {weaveErrors} / 3",x+450,y+11,214,30,small,Gold);
        string instruction = patternPreview > 0 ? $"記住這組花紋｜{Mathf.CeilToInt(patternPreview)} 秒" : loomFeedback;
        Text(instruction,x+18,y+45,642,30,small,Muted);
        for (int i = 0; i < weavePattern.Length; i++)
        {
            float px = x+21+i*38;
            int step = wovenCount % weavePattern.Length;
            bool done = i < step;
            var tile = done ? new Color(.37f,.50f,.27f) : i == step && patternPreview <= 0 ? new Color(.52f,.38f,.18f) : new Color(.21f,.26f,.19f);
            Block(px,y+80,31,30,tile);
            string glyph = patternPreview > 0 || done ? (weavePattern[i] ? "↑" : "↓") : "·";
            Text(glyph,px+5,y+81,28,27,small,Paper);
        }
        if (patternPreview > 0 || LessonEnding) return;
        const float width = 235;
        float bar = x+208;
        Block(bar,y+89,width,10,new Color(.21f,.26f,.19f));
        Block(bar+width*.40f/ShuttlePeriod,y+89,width*.34f/ShuttlePeriod,10,Gold);
        Block(bar+width*shuttleBeat/ShuttlePeriod,y+84,3,20,Paper);
        Text(ShuttleReady ? "現在穿線" : "等白線進入金色區",bar,y+104,222,29,small,ShuttleReady ? Gold : Muted);
        if (GUI.Button(new Rect(x+468,y+78,88,38),"↑ 上穿",button)) Weave(true);
        if (GUI.Button(new Rect(x+568,y+78,88,38),"↓ 下穿",button)) Weave(false);
    }
}
