using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

public sealed partial class HunterSchool
{
    [SerializeField] Shader surfaceShader;
    [Range(0, 31)] public int throttleAxis = 2;
    [Range(0, 31)] public int steeringAxis;
    [Range(0, 31)] public int brakeButton;
    public bool invertThrottle;
    public bool invertSteering;

    enum Lesson { Archery, Decision, Weaving, Rescue }
    Lesson lesson;
    bool courseStarted;
    float aimX, aimY, draw, peak, wind, age, resultTime, previousCharge;
    bool feather, brakeWasHeld, suppressRelease, joystickCalibrated;
    float throttleNeutral;
    Joystick calibratedDevice;
    Vector3 velocity;
    AudioSource sounds;
    AudioClip releaseSound, hitSound, rewardSound;
    Transform flyingArrow;
    [SerializeField] Transform nockedArrow, reward, observation;
    string feedback;
    Vector3 Reticle => new(aimX + Mathf.Sin(age * 2.2f) * .075f * draw,
        aimY + Mathf.Sin(age * 2.8f + 1) * .058f * draw, 14);
    const float ArrowGravity = 10f;

    void Awake()
    {
        if (stage == null)
            GenerateSchool();
        else
        {
            eye = view.transform.position;
            NewWeavePattern();
        }
        sounds = gameObject.AddComponent<AudioSource>();
        sounds.playOnAwake = false;
        releaseSound = Tone("Bowstring", 104, .16f, .21f, true);
        hitSound = Tone("Wood impact", 166, .19f, .30f, true);
        rewardSound = Tone("Bullseye", 523, .55f, .23f, false);
        aimY = 1.54f;
    }

    void GenerateSchool()
    {
        BuildForest();
        BuildSchoolActivities();
        AnimateBow();
    }

    Transform Group(string label, Transform parent, Vector3 position)
    {
        var group = new GameObject(label).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        return group;
    }

    Transform Piece(string label, Transform root, PrimitiveType type, Material material, Vector3 at, Vector3 size,
        float x = 0, float y = 0, float z = 0)
        => Model(label, root, type, material, at, size, Quaternion.Euler(x,y,z));

    void BuildRange()
    {
        var wood = Paint("Carved camphor", "815338");
        var dark = Paint("End grain", "422D24");
        var pale = Paint("Cut wood", "AB7952");
        var ivory = Paint("Ivory paint", "E8CF96");
        var red = Paint("Vermilion paint", "B63628");
        var gold = Paint("Sunlit rattan", "DBAD56");
        var reed = Paint("Green bamboo", "8B9852");
        bow = Group("First person bamboo bow", view.transform, new(.43f,-.26f,.95f));
        limbs = Line("Bamboo limb", bow, gold, .043f, 27);
        cord = Line("Bowstring", bow, ivory, .005f, 3);
        Piece("Wrapped grip", bow, PrimitiveType.Cylinder, dark, Vector3.zero, new(.069f,.115f,.069f));
        for (int i = -4; i <= 4; i++)
            Piece("Rattan grip", bow, PrimitiveType.Cylinder, pale, new(0,i * .024f,0), new(.073f,.004f,.073f), 0,0,6);
        nockedArrow = Arrow(bow, new(-.035f,.032f,-.12f));
        nockedArrow.gameObject.SetActive(false);

        observation = Group("安全觀察站", stage, new(0,.08f,5.2f));
        Piece("Observation platform", observation, PrimitiveType.Cube, wood, new(0,.07f,0), new(1.8f,.15f,1.1f));
        for (int i = -3; i <= 3; i++)
            Piece("Bamboo slat", observation, PrimitiveType.Cylinder, reed, new(i * .24f,.18f,0), new(.16f,.54f,.16f),90);
        observation.gameObject.SetActive(false);

        reward = Group("獵人羽毛頭飾", view.transform, new(.48f,-.19f,1.04f));
        for (int i = -3; i <= 3; i++)
        {
            float angle = -i * 15;
            var rotation = Quaternion.Euler(0,0,angle);
            Piece("Feather", reward, PrimitiveType.Sphere, i % 2 == 0 ? ivory : red,
                rotation * Vector3.up * .19f, new(.052f,.31f,.026f), 0,0,angle);
        }
        Piece("Woven band", reward, PrimitiveType.Sphere, dark, Vector3.zero, new(.35f,.092f,.052f));
        reward.gameObject.SetActive(false);
    }

    AudioClip Tone(string clipName, float frequency, float seconds, float volume, bool noise)
    {
        const int sampleRate = 22050;
        var samples = new float[Mathf.RoundToInt(sampleRate * seconds)];
        var random = new System.Random(199);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Min(1, t * 650) * Mathf.Exp(-t * 6 / seconds);
            float oscillator = Mathf.Sin(2 * Mathf.PI * frequency * t);
            if (noise)
                oscillator = .63f * oscillator + .37f * ((float)random.NextDouble() * 2 - 1);
            else if (t > .10f)
                oscillator += Mathf.Sin(2 * Mathf.PI * frequency * 1.5f * (t - .1f)) * .65f *
                    Mathf.Min(1, (t - .1f) * 80) * Mathf.Exp(-t * 2);
            samples[i] = oscillator * envelope * volume;
        }
        var clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    LineRenderer Line(string label, Transform parent, Material paint, float width, int count)
    {
        var line = Group(label, parent, Vector3.zero).gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = paint;
        line.useWorldSpace = false;
        line.positionCount = count;
        line.widthMultiplier = width;
        line.numCapVertices = 4;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }

    Transform Arrow(Transform parent, Vector3 at)
    {
        var arrow = Group("Bamboo arrow", parent, at);
        Piece("Shaft", arrow, PrimitiveType.Cylinder, Paint("Arrow cane", "D3AB68"), new(0,0,.18f), new(.013f,.28f,.013f),90);
        Piece("Tip", arrow, PrimitiveType.Sphere, Paint("Charcoal", "262B23"), new(0,0,.48f),new(.032f,.025f,.065f));
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120;
            Piece("Fletching", arrow, PrimitiveType.Sphere, Paint("Vermilion paint", "B63628"),
                Quaternion.Euler(0,0,angle) * new Vector3(0,.018f,-.055f), new(.009f,.043f,.118f), 0,0,angle);
        }
        return arrow;
    }

    void ReadControls(out float steer, out float lift, out float charge, out bool brake)
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        var joystick = Joystick.current;
        steer = (keyboard?.dKey.isPressed == true || keyboard?.rightArrowKey.isPressed == true ? 1 : 0)
            - (keyboard?.aKey.isPressed == true || keyboard?.leftArrowKey.isPressed == true ? 1 : 0);
        lift = (keyboard?.wKey.isPressed == true || keyboard?.upArrowKey.isPressed == true ? 1 : 0)
            - (keyboard?.sKey.isPressed == true || keyboard?.downArrowKey.isPressed == true ? 1 : 0);
        charge = keyboard?.spaceKey.isPressed == true || Mouse.current?.leftButton.isPressed == true ? 1 : 0;
        brake = keyboard?.leftShiftKey.isPressed == true || Mouse.current?.rightButton.isPressed == true;
        if (gamepad != null)
        {
            steer += gamepad.leftStick.x.ReadValue();
            lift += gamepad.leftStick.y.ReadValue();
            charge = Mathf.Max(charge, gamepad.rightTrigger.ReadValue());
            brake |= gamepad.leftTrigger.isPressed;
        }
        if (joystick == null) return;
        var input = joystick.allControls;
        var axis = joystick.TryGetChildControl<AxisControl>("axis" + throttleAxis);
        var lever = joystick.TryGetChildControl<AxisControl>("axis" + steeringAxis);
        float axisValue = axis?.ReadValue() ?? joystick.stick.y.ReadValue();
        if (!joystickCalibrated || calibratedDevice != joystick || keyboard?.cKey.wasPressedThisFrame == true)
        {
            throttleNeutral = axisValue;
            joystickCalibrated = true;
            calibratedDevice = joystick;
        }
        float throttleRange = Mathf.Max(.1f, invertThrottle ? throttleNeutral + 1 : 1 - throttleNeutral);
        float throttle = (axisValue - throttleNeutral) * (invertThrottle ? -1 : 1) / throttleRange;
        charge = Mathf.Max(charge, Mathf.InverseLerp(.06f, 1, throttle));
        steer += (lever?.ReadValue() ?? joystick.stick.x.ReadValue()) * (invertSteering ? -1 : 1);
        var switchControl = joystick.TryGetChildControl<ButtonControl>("button" + brakeButton);
        brake |= switchControl?.isPressed ?? joystick.trigger.isPressed;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (!courseStarted)
        {
            if (keyboard?.enterKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                StartCourse();
            return;
        }

        float dt = Time.deltaTime;
        age += dt;

        resultTime = Mathf.Max(0,resultTime - dt);
        wind = Mathf.Sin(age * .49f) * 2.1f + Mathf.Sin(age * 1.3f) * .44f;
        ReadControls(out float steer, out float lift, out float charge, out bool brake);
        if (keyboard?.rKey.wasPressedThisFrame == true)
        {
            SceneManager.LoadScene(gameObject.scene.buildIndex);
            return;
        }
        AdvanceCourse();
        if (courseFinished) return;
        if (lesson == Lesson.Rescue)
        {
            UpdateRescue(dt, keyboard);
            view.fieldOfView = 59;
            view.transform.position = rescuePosition + Vector3.up * 1.67f;
            view.transform.rotation = Quaternion.Euler(8,rescueYaw,0);
            return;
        }
        if (lesson == Lesson.Archery)
        {
            if (keyboard?.zKey.wasPressedThisFrame == true) zoom = !zoom;
            UpdateFallenBoars();
            UpdateBoars(dt);
            aimX = Mathf.Clamp(aimX + Mathf.Clamp(steer,-1,1) * (zoom ? 2.25f : 4.15f) * dt,-7.5f,7.5f);
            aimY = Mathf.Clamp(aimY + Mathf.Clamp(lift,-1,1) * (zoom ? 1.35f : 2.25f) * dt,.45f,3.3f);
            if (charge < .055f) suppressRelease = false;
            if (!LessonEnding && !suppressRelease && flyingArrow == null)
            {
                bool released = previousCharge >= .12f && charge < .055f;
                if (released || (brake && !brakeWasHeld))
                {
                    if (peak >= .17f) Fire();
                    if (charge >= .055f) suppressRelease = true;
                    peak = 0;
                }

            }
            draw = Mathf.MoveTowards(draw, flyingArrow != null || suppressRelease ? 0 : charge, dt * 1.34f);
            if (!LessonEnding && charge >= .055f && !suppressRelease && flyingArrow == null) peak = Mathf.Max(peak, draw);
            AnimateBow();
        }
        else if (lesson == Lesson.Decision)
        {
            if (DecisionFinished)
            {
                if (keyboard?.enterKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                    SelectLesson(Lesson.Rescue);
            }
            else
            {
                if (keyboard?.digit1Key.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                    AnswerDecision(true);
                else if (keyboard?.digit2Key.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true)
                    AnswerDecision(false);
                else
                    TickDecision(dt);
            }
        }
        else
        {
            TickLoom(dt);
            if (keyboard?.upArrowKey.wasPressedThisFrame == true || keyboard?.digit1Key.wasPressedThisFrame == true)
                Weave(true);
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || keyboard?.digit2Key.wasPressedThisFrame == true)
                Weave(false);
        }
        previousCharge = charge;
        brakeWasHeld = brake;
        Fly(dt);
        view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, zoom ? 28 : 49, 100 * dt);
        Vector3 cameraPosition = lesson == Lesson.Decision ? observation.position + new Vector3(0,1.48f,-3.4f)
            : lesson == Lesson.Weaving ? loom.position + new Vector3(0,1.62f,-2.5f)
            : eye;
        view.transform.position = Vector3.Lerp(view.transform.position,cameraPosition,1-Mathf.Exp(-12*dt));
        Vector3 look = lesson == Lesson.Decision ? observation.position + new Vector3(0,.85f,.60f) - view.transform.position
            : lesson == Lesson.Weaving ? loom.position + Vector3.up * 1.1f - view.transform.position
            : new Vector3(aimX * (zoom ? 1f : .52f), .17f + (aimY - 1.54f) * .34f, 19);
        view.transform.rotation = Quaternion.LookRotation(look);
        if (feather) reward.localRotation = Quaternion.Euler(0, Mathf.Sin(age * .8f) * 18, -8);
    }

    void AnimateBow()
    {
        bow.localRotation = Quaternion.Euler(0, -4, -19 - draw * 6);
        Vector3 LimbPoint(float t) => new(.08f * t * t, t * .64f, -.23f * t * t + draw * .045f * Mathf.Abs(t));
        for (int i = 0; i < limbs.positionCount; i++)
            limbs.SetPosition(i,LimbPoint(i / (limbs.positionCount - 1f) * 2 - 1));
        cord.SetPosition(0,LimbPoint(-1));
        cord.SetPosition(1,new(-.033f,.033f,-.11f - draw * .45f));
        cord.SetPosition(2,LimbPoint(1));
        nockedArrow.localPosition = new(-.034f,.035f,-.11f - draw * .45f);
        nockedArrow.gameObject.SetActive(draw > .07f && flyingArrow == null);
    }

    void Fire()
    {
        sounds.PlayOneShot(releaseSound);
        var origin = eye + new Vector3(0,-.08f,.34f);
        float speed = Mathf.Lerp(9, 34, peak);
        var direction = Reticle - origin;
        float aimDistance = direction.z;
        if (boarRunning)
        {
            var pig = boars[boarIndex];
            float boarDistance = pig.position.z - origin.z;
            float aimAtBoar = origin.x + direction.x * boarDistance / direction.z;
            if (Mathf.Abs(aimAtBoar - pig.position.x) < 2.1f && boarDistance < aimDistance)
                aimDistance = boarDistance;
        }
        direction.y += .5f * ArrowGravity * direction.z * aimDistance / (34 * 34);
        velocity = direction.normalized * speed;
        flyingArrow = Instantiate(nockedArrow, stage, false);
        flyingArrow.name = "Bamboo arrow";
        flyingArrow.SetPositionAndRotation(origin, Quaternion.LookRotation(velocity));
        flyingArrow.gameObject.SetActive(true);
        Speak("箭矢飛行中");
    }

    void Fly(float dt)
    {
        if (flyingArrow == null) return;
        Vector3 from = flyingArrow.position;
        var acceleration = new Vector3(wind, -ArrowGravity, 0);
        Vector3 to = from + velocity * dt + acceleration * (.5f * dt * dt);
        velocity += acceleration * dt;
        if (CheckRunningBoar(from,to))
            return;
        if (to.y < Ground(to.x,to.z) || to.z > 26)
        {
            FinishArrow(to, "未命中。留意風向，蓄力不足時箭矢會提早下墜。");
            return;
        }
        flyingArrow.SetPositionAndRotation(to,Quaternion.LookRotation(velocity));
    }

    void FinishArrow(Vector3 contact, string message)
    {
        flyingArrow.position = contact - flyingArrow.forward * .44f;
        Destroy(flyingArrow.gameObject, 2.1f);
        flyingArrow = null;
        Speak(message);
    }

    void Speak(string message)
    {
        feedback = message;
        resultTime = 5;
    }

}
