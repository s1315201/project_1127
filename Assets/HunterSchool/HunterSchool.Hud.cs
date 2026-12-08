using UnityEngine;

public sealed partial class HunterSchool
{
    static readonly Color Paper = new(.96f,.91f,.76f);
    static readonly Color Gold = new(.94f,.72f,.39f);
    static readonly Color Muted = new(.72f,.78f,.67f);
    static readonly Color Ink = new(.052f,.09f,.074f,.94f);
    Font uiFont;
    GUIStyle title, body, small, button;
    Texture2D shadow;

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
        shadow = new Texture2D(1, 128, TextureFormat.RGBA32, false);
        shadow.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 128; i++)
            shadow.SetPixel(0, i, new Color(.027f,.055f,.041f, Mathf.Pow(i / 127f, 2) * .86f));
        shadow.Apply();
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
        GUI.DrawTexture(new Rect(0,0,w,225),shadow);
        GUI.DrawTextureWithTexCoords(new Rect(0,h-191,w,191),shadow,new Rect(0,1,1,-1));
        Text("花  東   /   山  林  體  驗",38,24,390,28,small,Gold);
        Text("山林獵人學校",35,48,460,60,title,Paper);
        Block(41,110,48,2,Gold);
        string chapter = lesson == Lesson.Archery ? "竹弓射箭" : lesson == Lesson.Decision ? "獵與不獵" : "山林救援";
        Text($"第 {Mathf.Min((int)lesson+1,3)} 關 / 3　·　{chapter}",38,120,450,40,body,Paper);

        if (courseFinished)
        {
            float x = (w-510)/2, y = (h-208)/2;
            Panel(x,y,510,208);
            Text(passedCount >= 2 ? "獵人學校挑戰勝利" : "獵人學校挑戰結束",x+24,y+18,460,58,title,Paper);
            Text($"通過 {passedCount} / 3 關　·　兩關以上獲勝",x+24,y+82,460,36,body,Gold);
            Text($"射箭命中 {boarHits} 頭　辨識 {identifiedAnimals} / {encounters.Length}　救援 {(rescuePhase == RescuePhase.Complete ? "成功" : "未完成")}",x+24,y+115,460,32,small,Muted);
            if (GUI.Button(new Rect(x+24,y+160,166,34),"R　重新挑戰",button))
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
            return;
        }

        Panel(w-266,31,228,108);
        Text(passedCount >= 2 ? "已獲勝" : "任兩關過關即可獲勝",w-250,39,197,26,small,Gold);
        Text($"通關 {passedCount} / 3",w-250,64,197,38,body,Paper);
        Text($"射箭 {score} 分   ·   命中 {Mathf.Min(boarHits,2)} / 2",w-250,104,205,26,small,Muted);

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
            Text(feather && resultTime == 0 ? "已獲得獵人羽毛頭飾" : feedback,356,h-143,w-601,39,body,Paper);
            Text("方向鍵 瞄準   /   空白鍵 拉弓與放箭   /   Shift 煞車放箭   /   R 重來",38,h-62,w-305,29,small,Muted);
            if (UnityEngine.InputSystem.Joystick.current != null)
                Text("龍頭 瞄準　油門 蓄力　煞車 放箭　C 校正油門",38,h-37,w-305,25,small,Gold);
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

    void DrawDecision(float w,float h)
    {
        float x = (w-676)/2, y = h-187;
        Panel(x,y,676,163);
        int index = Mathf.Min(encounterIndex, encounters.Length - 1);
        Text($"動物 {index+1} / {encounters.Length}",x+18,y+9,185,33,body,Paper);
        Text($"正確辨識 {identifiedAnimals} / {encounters.Length}",x+482,y+11,175,26,small,Gold);
        Text(encounters[index].Clue,x+18,y+46,634,34,body,Muted);
        if (guardianFinished || trapOperated)
        {
            Text(guardianFeedback,x+18,y+98,634,35,body,Gold);
            return;
        }

        float remaining = Mathf.Clamp01(1-observationTime/decisionPace);
        Block(x+20,y+91,636,4,new Color(.27f,.29f,.21f));
        Block(x+20,y+91,636*remaining,4,remaining < .35f ? new Color(.90f,.29f,.20f) : Gold);
        Text("空白鍵　啟動陷阱",x+18,y+106,292,36,body,Paper);
        Text("E　保持開放，讓動物通過",x+316,y+106,339,36,body,Paper);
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
