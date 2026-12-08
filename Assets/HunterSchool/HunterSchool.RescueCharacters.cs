using System.Collections.Generic;
using UnityEngine;

public sealed partial class HunterSchool
{
    sealed class RescueHiker
    {
        public Transform Root, Body;
        public Transform Head;
        public Transform Cutout;
        public readonly Transform[] Hips = new Transform[2];
        public readonly Transform[] Knees = new Transform[2];
        public readonly Transform[] Shoulders = new Transform[2];
        readonly Dictionary<Transform, Quaternion> restRotations = new();

        public void CaptureBoneRestPose()
        {
            if (Head != null) restRotations[Head] = Head.localRotation;
            for (int side = 0; side < 2; side++)
            {
                restRotations[Hips[side]] = Hips[side].localRotation;
                restRotations[Knees[side]] = Knees[side].localRotation;
                restRotations[Shoulders[side]] = Shoulders[side].localRotation;
            }
        }

        public void LookToward(Vector3 position, float dt)
        {
            if (Cutout != null)
            {
                Vector3 away = Root.position - position;
                away.y = 0;
                if (away.sqrMagnitude > .003f)
                    Body.rotation = Quaternion.LookRotation(away,Vector3.up);
                return;
            }
            if (Head == null || !restRotations.TryGetValue(Head,out Quaternion rest)) return;
            Vector3 toward = Root.InverseTransformDirection(position - Root.position);
            float yaw = 0;
            if (toward.sqrMagnitude < 15 && toward.z > .1f)
                yaw = Mathf.Clamp(Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg,-33,33);
            Vector3 up = Head.parent.InverseTransformDirection(Root.up);
            Head.localRotation = Quaternion.Slerp(Head.localRotation,Quaternion.AngleAxis(yaw,up)*rest,1-Mathf.Exp(-7*dt));
        }

        void RotateJoint(Transform joint, float pitch, float roll = 0)
        {
            if (restRotations.TryGetValue(joint, out Quaternion rest))
            {
                var right = joint.parent.InverseTransformDirection(Root.right);
                var forward = joint.parent.InverseTransformDirection(Root.forward);
                joint.localRotation = Quaternion.AngleAxis(roll,forward) * Quaternion.AngleAxis(pitch,right) * rest;
            }
            else joint.localRotation = Quaternion.Euler(pitch,0,roll);
        }

        public void Pose(float stride)
        {
            if (Cutout != null)
            {
                Body.localPosition = Vector3.up * (Mathf.Abs(stride) * .0012f);
                Cutout.localRotation = Quaternion.Euler(0,0,stride*.07f);
                return;
            }
            float groundOffset = restRotations.Count == 0 ? -.057f : 0;
            Body.localPosition = Vector3.up * (groundOffset + Mathf.Abs(stride) * .0012f);
            for (int side = 0; side < 2; side++)
            {
                float swing = side == 0 ? stride : -stride;
                RotateJoint(Hips[side],swing);
                RotateJoint(Knees[side],Mathf.Max(0,swing * 1.15f));
                RotateJoint(Shoulders[side],-swing*.56f,side == 0 ? -7 : 7);
            }
        }

        public void Sit()
        {
            if (Cutout != null) return;
            Body.localPosition = Vector3.down * .34f;
            for (int side = 0; side < 2; side++)
            {
                RotateJoint(Hips[side],-66,side == 0 ? -6 : 6);
                RotateJoint(Knees[side],66);
                RotateJoint(Shoulders[side],-20,side == 0 ? -9 : 9);
            }
        }
    }

    RescueHiker LoadRescueCutout(string characterName, Vector3 position, bool isYu)
    {
        string assetName = isYu ? "YuCutout" : "ChenCutout";
        var art = Resources.Load<Texture2D>("RescueHikers/" + assetName);
        var shader = Resources.Load<Shader>("RescueHikers/RescueHikerCutout");
        if (art == null || shader == null) return null;

        var hiker = new RescueHiker { Root = Group(characterName,rescueStage,position) };
        hiker.Body = Group("面向玩家的角色",hiker.Root,Vector3.zero);
        float height = isYu ? 1.72f : 1.83f;
        hiker.Cutout = Group("定稿立繪",hiker.Body,Vector3.up * (height*.5f-.006f));
        hiker.Cutout.localScale = new Vector3(height*art.width/art.height,height,1);
        var paint = new Material(shader) { mainTexture = art };
        hiker.Cutout.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(PrimitiveType.Quad);
        var renderer = hiker.Cutout.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return hiker;
    }

    RescueHiker LoadBlenderHiker(string characterName, Vector3 position, bool isYu)
    {
        string assetName = isYu ? "Yu" : "Chen";
        var prefab = Resources.Load<GameObject>("RescueHikers/" + assetName);
        if (prefab == null) return null;

        var hiker = new RescueHiker { Root = Group(characterName, rescueStage, position) };
        hiker.Root.localScale = Vector3.one * (isYu ? .93f : 1f);
        hiker.Body = Group("Body and walking joints", hiker.Root, Vector3.zero);
        var model = Instantiate(prefab,hiker.Body,false);
        var bones = new Dictionary<string,Transform>();
        foreach (var joint in model.GetComponentsInChildren<Transform>(true))
            bones.TryAdd(joint.name,joint);
        bones.TryGetValue("Head",out hiker.Head);

        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "_L" : "_R";
            if (!bones.TryGetValue("Hip" + side,out hiker.Hips[i])
                || !bones.TryGetValue("Knee" + side,out hiker.Knees[i])
                || !bones.TryGetValue("Shoulder" + side,out hiker.Shoulders[i]))
            {
                Debug.LogWarning("Rescue character bone missing: " + assetName + side);
                hiker.Root.gameObject.SetActive(false);
                Destroy(hiker.Root.gameObject);
                return null;
            }
        }

        var faceTexture = Resources.Load<Texture2D>("RescueHikers/" + assetName + "Face");
        var shirtTexture = Resources.Load<Texture2D>("RescueHikers/" + assetName + "Shirt");
        var facePaint = Paint(assetName + " textured face","FFFFFF");
        var shirtPaint = Paint(assetName + " printed fabric","FFFFFF");
        facePaint.mainTexture = faceTexture;
        shirtPaint.mainTexture = shirtTexture;
        facePaint.SetFloat("_Smoothness",.07f);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            Material[] paints = renderer.sharedMaterials;
            for (int i = 0; i < paints.Length; i++)
            {
                string label = paints[i] != null ? paints[i].name : "";
                int separator = label.LastIndexOf("__",System.StringComparison.Ordinal);
                if (label.StartsWith("FacePhoto_",System.StringComparison.Ordinal) && faceTexture != null)
                    paints[i] = facePaint;
                else if (label.StartsWith("ShirtArtwork_",System.StringComparison.Ordinal) && shirtTexture != null)
                    paints[i] = shirtPaint;
                else if (separator >= 0 && label.Length >= separator + 8)
                    paints[i] = Paint(label,label.Substring(separator+2,6));
            }
            renderer.sharedMaterials = paints;
        }
        hiker.CaptureBoneRestPose();
        hiker.Pose(0);
        return hiker;
    }

    Transform TailoredRescueMesh(string label, Transform parent, Material material, Vector3 origin, params Vector3[] profile)
    {
        const int sides = 16;
        var vertices = new Vector3[profile.Length * sides];
        var indices = new int[(profile.Length - 1) * sides * 6];
        for (int row = 0; row < profile.Length; row++)
        {
            Vector3 ring = profile[row];
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.PI * 2 / sides;
                int index = row * sides + side;
                vertices[index] = new Vector3(ring.x * Mathf.Cos(angle), ring.y, ring.z * Mathf.Sin(angle));
                if (row == profile.Length - 1) continue;
                int next = row * sides + (side + 1) % sides;
                int triangle = index * 6;
                indices[triangle] = index;
                indices[triangle + 1] = index + sides;
                indices[triangle + 2] = next;
                indices[triangle + 3] = next;
                indices[triangle + 4] = index + sides;
                indices[triangle + 5] = next + sides;
            }
        }
        var mesh = new Mesh { name = label, vertices = vertices, triangles = indices };
        mesh.RecalculateNormals();
        var piece = Group(label, parent, origin);
        piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return piece;
    }

    Transform RescueStripe(string label, Transform parent, Material material, Vector3 center,
        float radius, float depth, float width, float slant)
    {
        const int sides = 16;
        var vertices = new Vector3[sides * 2];
        var triangles = new int[sides * 6];
        for (int side = 0; side < sides; side++)
        {
            float angle = side * 2 * Mathf.PI / sides;
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            vertices[side] = new Vector3(x * radius, x * slant - width / 2, z * depth);
            vertices[side + sides] = vertices[side] + Vector3.up * width;
            int next = (side + 1) % sides;
            int i = side * 6;
            triangles[i] = side;
            triangles[i + 1] = side + sides;
            triangles[i + 2] = next;
            triangles[i + 3] = next;
            triangles[i + 4] = side + sides;
            triangles[i + 5] = next + sides;
        }
        var mesh = new Mesh { name = label, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        var piece = Group(label, parent, center);
        piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return piece;
    }

    RescueHiker BuildRescueHiker(string characterName, Vector3 position, bool isYu)
    {
        var cutout = LoadRescueCutout(characterName,position,isYu);
        if (cutout != null) return cutout;
        var imported = LoadBlenderHiker(characterName,position,isYu);
        if (imported != null) return imported;
        var hiker = new RescueHiker { Root = Group(characterName, rescueStage, position) };
        hiker.Root.localScale = Vector3.one * (isYu ? .93f : 1f);
        Transform body = hiker.Body = Group("Body and walking joints", hiker.Root, Vector3.zero);
        var skin = Paint(characterName + " skin", isYu ? "E6B68E" : "D59B73");
        var hair = Paint(characterName + " hair", isYu ? "402823" : "302622");
        var fringe = Paint(characterName + " hair tips", isYu ? "533730" : "49362B");
        var white = Paint("Canvas", "ECE3D0");
        var ink = Paint("Trim and glasses", "28272B");
        var pants = Paint(characterName + " trousers", isYu ? "375575" : "2E2E33");
        var seams = Paint(characterName + " seam", isYu ? "AC804E" : "505050");
        var top = Paint(characterName + " top", isYu ? "89A990" : "AE3A40");
        var cap = Paint(characterName + " cap", isYu ? "624435" : "3F5441");
        var bag = Paint(characterName + " bag", isYu ? "C7B495" : "765437");
        var strap = Paint(characterName + " straps", isYu ? "38363A" : "81613F");
        var gold = Paint("Hardware", "AA854D");
        var mountain = Paint("Mountain print", "376055");
        var eyes = Paint("Warm brown eyes", "523421");
        var lips = Paint("Gentle smile", "905D4E");

        Transform Oval(string label, Transform parent, Material material, Vector3 at, Vector3 size,
            float pitch = 0, float yaw = 0, float roll = 0) =>
            Piece(label,parent,PrimitiveType.Sphere,material,at,size,pitch,yaw,roll);
        Transform Box(string label, Transform parent, Material material, Vector3 at, Vector3 size,
            float pitch = 0, float yaw = 0, float roll = 0) =>
            Piece(label,parent,PrimitiveType.Cube,material,at,size,pitch,yaw,roll);

        // Hips, knees and shoulders pivot independently so the escort has a readable stride.
        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? -1 : 1;
            var hip = hiker.Hips[i] = Group("Hip",body,new(side*.110f,.91f,0));
            var knee = hiker.Knees[i] = Group("Knee",hip,new(0,-.385f,.01f));
            TailoredRescueMesh("Loose trouser thigh",hip,pants,Vector3.zero,
                new(.003f,-.46f,.003f),new(.098f,-.415f,.105f),new(.103f,-.355f,.111f),
                new(.116f,-.12f,.124f),new(.116f,.018f,.107f),new(.005f,.068f,.004f));
            float cuffWidth = isYu ? .115f : .098f;
            TailoredRescueMesh("Wide trouser leg",knee,pants,new(0,0,-.008f),
                new(.004f,-.39f,.004f),new(cuffWidth,-.369f,.104f),new(cuffWidth+.005f,-.315f,.113f),
                new(.101f,-.14f,.103f),new(.099f,.004f,.102f),new(.084f,.048f,.092f),new(.004f,.08f,.004f));
            if (isYu)
            {
                Box("Gold denim seam",knee,seams,new(side*.101f,-.168f,.028f),new(.009f,.294f,.013f),2);
                Box("Denim back pocket",hip,pants,new(side*.013f,-.042f,-.112f),new(.096f,.103f,.015f),0,0,side*7);
                Box("Denim back pocket stitch",hip,seams,new(side*.013f,-.084f,-.121f),new(.077f,.005f,.007f),0,0,side*7);
            }
            else
                Box("Cargo pocket flap",hip,seams,new(side*.103f,-.165f,.047f),new(.025f,.072f,.114f),0,0,3*side);
            Oval("White sneaker",knee,white,new(0,-.389f,.046f),new(.202f,.146f,.319f),-6);
            Oval("Sneaker sole",knee,white,new(0,-.437f,.052f),new(.207f,.055f,.329f));
            for (int lace = 0; lace < 3; lace++)
                Box("Lace",knee,white,new(0,-.333f-lace*.008f,.064f+lace*.028f),new(.096f,.009f,.009f),-11);

            var shoulder = hiker.Shoulders[i] = Group("Shoulder",body,new(side*(isYu ? .178f : .206f),1.389f,0));
            float hem = isYu ? -.163f : -.205f;
            TailoredRescueMesh("Upper sleeve",shoulder,top,Vector3.zero,
                new(.004f,hem-.007f,.008f),new(.076f,hem,.076f),new(.085f,hem+.088f,.084f),
                new(.088f,-.017f,.085f),new(.069f,.025f,.063f),new(.004f,.044f,.004f));
            Oval("Upper arm",shoulder,isYu ? skin : top,new(0,-.144f,-.002f),new(.121f,.219f,.132f));
            Oval("Forearm",shoulder,isYu ? skin : ink,new(0,-.262f,.026f),new(.108f,.222f,.119f),-13);
            Oval("Hand",shoulder,skin,new(0,-.382f,.051f),new(.088f,.125f,.075f),-10);
            Oval("Thumb",shoulder,skin,new(-side*.033f,-.364f,.069f),new(.028f,.061f,.032f),12);
            if (!isYu)
            {
                RescueStripe("Ivory diagonal sleeve panel",shoulder,white,new(0,-.113f,0),.089f,.089f,.052f,-side*.024f);
                Box("Dark shoulder panel",shoulder,ink,new(-side*.022f,-.025f,.065f),new(.091f,.104f,.050f),0,0,side*14);
                Oval("Knit cuff",shoulder,ink,new(0,-.319f,.045f),new(.099f,.045f,.106f),-12);
            }
            if (isYu && side == -1)
                Oval("Watch",shoulder,ink,new(0,-.325f,.072f),new(.083f,.038f,.069f));
        }
        Oval("Waist",body,pants,new(0,.937f,0),new(.392f,.253f,.229f));
        TailoredRescueMesh("Top",body,isYu ? top : ink,Vector3.zero,
            new(.005f,.922f,.006f),new(isYu ? .161f : .179f,.939f,.117f),
            new(isYu ? .155f : .169f,1.016f,.117f),new(.169f,1.208f,.13f),
            new(isYu ? .188f : .218f,1.347f,.114f),new(.132f,1.424f,.087f),new(.058f,1.456f,.061f));
        if (!isYu)
        {
            Oval("White tee",body,white,new(0,1.166f,.101f),new(.231f,.486f,.106f));
            for (int side = -1; side <= 1; side += 2)
            {
                Oval("Racing jacket front",body,ink,new(side*.142f,1.194f,.076f),new(.131f,.470f,.133f),0,0,-side*9);
                Box("Red diagonal jacket insert",body,top,new(side*.134f,1.153f,.143f),new(.131f,.042f,.020f),0,side*14,side*27);
                Box("Ivory diagonal jacket insert",body,white,new(side*.140f,1.177f,.146f),new(.132f,.030f,.019f),0,side*14,side*27);
                Box("Jacket zipper tape",body,top,new(side*.091f,1.137f,.150f),new(.009f,.270f,.012f),0,0,side*3);
                Oval("Raised stand collar",body,ink,new(side*.076f,1.420f,.018f),new(.115f,.141f,.152f),12,0,-side*19);
            }
            Box("Number patch",body,white,new(.133f,1.321f,.143f),new(.054f,.046f,.012f));
            Box("Number 1",body,ink,new(.121f,1.321f,.150f),new(.006f,.026f,.005f));
            Box("Number 7 top",body,ink,new(.141f,1.332f,.150f),new(.014f,.006f,.005f));
            Box("Number 7 stem",body,ink,new(.143f,1.320f,.150f),new(.005f,.028f,.005f),0,0,-18);
            for (int side = -1; side <= 1; side += 2)
                Oval("Sunglasses at collar",body,ink,new(side*.019f,1.351f,.151f),new(.033f,.043f,.018f),0,0,-13);
        }
        var print = Line("山形衣服圖案",body,mountain,.015f,6);
        print.SetPositions(new[] { new Vector3(-.083f,1.206f,.156f),new(-.035f,1.257f,.157f),
            new(-.012f,1.236f,.157f),new(.028f,1.276f,.157f),new(.070f,1.220f,.156f),new(.086f,1.229f,.154f) });

        for (int side = -1; side <= 1; side += 2)
        {
            Oval("Padded backpack straps",body,strap,new(side*.122f,1.265f,.147f),new(.053f,.346f,.041f),-11,0,-side*7);
            Box("Strap buckle",body,gold,new(side*.126f,1.286f,.170f),new(.047f,.034f,.012f));
        }
        TailoredRescueMesh("Backpack",body,bag,new(0,0,-.197f),
            new(.036f,.923f,.064f),new(.149f,.953f,.119f),new(.179f,1.012f,.145f),
            new(.170f,1.270f,.141f),new(.132f,1.360f,.115f),new(.017f,1.396f,.048f));
        Oval("Backpack lid",body,bag,new(0,1.313f,-.314f),new(.322f,.158f,.104f),14);
        if (isYu)
        {
            Oval("Canvas front compartment",body,bag,new(0,1.098f,-.330f),new(.314f,.245f,.109f));
            Box("Dark base of canvas pack",body,strap,new(0,.992f,-.275f),new(.242f,.056f,.135f));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            if (!isYu)
            {
                Oval("Twin leather cargo pocket",body,bag,new(side*.077f,1.071f,-.333f),new(.143f,.168f,.118f));
                Box("Cargo pocket flap",body,strap,new(side*.077f,1.121f,-.387f),new(.103f,.038f,.017f));
                Box("Cargo pocket buckle",body,gold,new(side*.077f,1.093f,-.393f),new(.028f,.028f,.015f));
            }
            Box("Backpack webbing",body,strap,new(side*.087f,1.246f,-.368f),new(.027f,.171f,.015f),-5);
            Box("Backpack fastener",body,gold,new(side*.087f,1.257f,-.380f),new(.036f,.036f,.015f));
        }

        if (isYu)
        {
            var cameraBody = Group("相機", body, new(.025f,1.075f,.169f));
            Box("Camera body",cameraBody,ink,Vector3.zero,new(.155f,.095f,.077f));
            Box("Flash housing",cameraBody,seams,new(.033f,.045f,.009f),new(.052f,.031f,.052f));
            Piece("Lens",cameraBody,PrimitiveType.Cylinder,ink,new(0,-.006f,.051f),new(.081f,.031f,.081f),90);
            Oval("Lens glass",cameraBody,mountain,new(0,-.006f,.084f),new(.051f,.051f,.018f));
            var strapRed = Paint("Camera strap piping","973935");
            for (int side = -1; side <= 1; side += 2)
            {
                var cameraStrap = Line("Red-edged camera strap",body,strapRed,.013f,4);
                cameraStrap.SetPositions(new[] {new Vector3(side*.063f,1.431f,.086f),new(side*.068f,1.286f,.144f),
                    new(.025f+side*.048f,1.144f,.183f),new(.025f+side*.046f,1.101f,.183f)});
            }
            var bear = Group("小熊吊飾",body,new(.195f,1.04f,-.20f));
            Oval("Bear body",bear,bag,new(0,-.056f,0),new(.062f,.083f,.05f));
            Oval("Bear head",bear,bag,Vector3.zero,new(.075f,.066f,.057f));
            for (int side = -1; side <= 1; side += 2)
                Oval("Bear ear",bear,bag,new(side*.029f,.024f,0),new(.029f,.029f,.026f));
        }
        else
        {
            Piece("Water bottle",body,PrimitiveType.Cylinder,mountain,new(-.217f,1.088f,-.223f),new(.093f,.093f,.093f),0,0,-7);
            Piece("Compass brass case",body,PrimitiveType.Cylinder,gold,new(-.132f,1.235f,.176f),new(.064f,.010f,.064f),90);
            Piece("Compass dial",body,PrimitiveType.Cylinder,white,new(-.132f,1.235f,.187f),new(.049f,.003f,.049f),90);
            Box("Compass needle",body,top,new(-.132f,1.235f,.194f),new(.006f,.035f,.005f),0,0,24);
        }

        Oval("Neck",body,skin,new(0,1.461f,0),new(.109f,.194f,.110f));
        var head = Group("Head",body,new(0,1.589f,.003f));
        TailoredRescueMesh("Continuous face and jaw",head,skin,new(0,0,.006f),
            new(.016f,-.125f,.030f),new(isYu ? .066f : .072f,-.107f,.070f),
            new(isYu ? .089f : .094f,-.083f,.091f),new(.110f,-.049f,.106f),
            new(.120f,-.008f,.115f),new(.118f,.034f,.111f),new(.117f,.070f,.102f),
            new(.111f,.105f,.088f),new(.092f,.132f,.077f),new(.008f,.155f,.012f));
        Oval("Hair silhouette",head,hair,new(0,.077f,-.037f),new(.277f,.270f,.249f));
        for (int side = -1; side <= 1; side += 2)
        {
            Oval("Ear",head,skin,new(side*.117f,.003f,-.003f),new(.047f,.077f,.051f),0,0,side*10);
            Oval("Eye outline",head,hair,new(side*.048f,.033f,.105f),new(.057f,.033f,.022f),0,side*16,side*3);
            Oval("Eye white",head,white,new(side*.048f,.031f,.112f),new(.050f,.023f,.016f),0,side*16);
            Oval("Iris",head,eyes,new(side*.048f,.031f,.120f),new(.025f,.025f,.013f));
            Oval("Pupil",head,ink,new(side*.048f,.031f,.128f),new(.013f,.019f,.008f));
            Oval("Eye light",head,white,new(side*.048f-.006f,.038f,.133f),new(.007f,.008f,.004f));
            Oval("Relaxed eyebrow",head,hair,new(side*.051f,.064f,.107f),new(.052f,.011f,.013f),0,side*19,-side*3);
            if (isYu)
            {
                var glasses = Line("Round glasses frame",head,ink,.006f,24);
                glasses.loop = true;
                for (int i = 0; i < 24; i++)
                {
                    float angle = i*Mathf.PI*2/24;
                    glasses.SetPosition(i,new(side*.054f + Mathf.Cos(angle)*.044f,.030f + Mathf.Sin(angle)*.040f,.138f));
                }
            }
        }
        Oval("Nose bridge",head,skin,new(0,.001f,.115f),new(.031f,.050f,.029f),-12);
        Oval("Nose tip",head,skin,new(0,-.016f,.128f),new(.031f,.023f,.026f));
        if (isYu) Box("Glasses bridge",head,ink,new(0,.036f,.140f),new(.027f,.006f,.009f));
        var smile = Line("Natural smile",head,lips,.0065f,5);
        smile.SetPositions(new[] {new Vector3(-.030f,-.044f,.111f),new(-.016f,-.049f,.115f),
            new(0,-.051f,.116f),new(.016f,-.049f,.115f),new(.030f,-.044f,.111f)});
        for (int i = 0; i < 5; i++)
        {
            var lockMesh = TailoredRescueMesh("Tapered fringe",head,i%2 == 0 ? hair : fringe,
                new(-.091f+i*.045f,.100f+(i%2)*.008f,.086f),
                new(.002f,-.062f,.004f),new(.014f,-.039f,.013f),
                new(.028f,-.009f,.034f),new(.036f,.026f,.035f),new(.008f,.056f,.017f));
            lockMesh.localRotation = Quaternion.Euler(-15,5,-32+i*13);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Oval("Side hair",head,hair,new(side*.111f,.045f,-.038f),new(.065f,.154f,.136f),0,0,side*14);
            if (isYu) continue;
            for (int layer = 0; layer < 3; layer++)
            {
                var tip = TailoredRescueMesh("Layered outward hair tuft",head,layer == 1 ? fringe : hair,
                    new(side*.117f,.009f + layer*.032f,-.054f - layer*.009f),
                    new(.005f,-.039f,.007f),new(.026f,-.012f,.040f),
                    new(.029f,.016f,.039f),new(.005f,.042f,.009f));
                tip.localRotation = Quaternion.Euler(-6-side*9,0,side*(34 + layer*8));
            }
        }
        if (isYu)
        {
            Oval("Ponytail tied high",head,hair,new(.048f,.119f,-.149f),new(.167f,.185f,.195f),17,0,27);
            Oval("Ponytail wave",head,fringe,new(.104f,.001f,-.173f),new(.130f,.239f,.151f),-12,0,24);
            Oval("Ponytail tip",head,hair,new(.146f,-.117f,-.153f),new(.101f,.198f,.116f),20,0,23);
        }
        Oval("Cap crown",head,cap,new(0,.147f,-.014f),new(.282f,.159f,.266f),-9);
        Oval("Cap front panel",head,isYu ? cap : white,new(0,.152f,.064f),new(.192f,.124f,.151f),-16);
        Oval("Cap visor",head,cap,new(0,.099f,.116f),new(.262f,.025f,.218f),-10);
        if (isYu)
        {
            Box("Cap T upright",head,white,new(0,.152f,.140f),new(.010f,.036f,.006f));
            Box("Cap T crossbar",head,white,new(0,.169f,.137f),new(.030f,.008f,.006f));
            Oval("Cap side pin",head,gold,new(.095f,.141f,.093f),new(.027f,.027f,.017f),0,32);
        }
        else
        {
            var capLogo = Line("Cap mountain patch",head,mountain,.008f,4);
            capLogo.SetPositions(new[] {new Vector3(-.038f,.140f,.139f),new Vector3(-.007f,.171f,.143f),
                new Vector3(.010f,.151f,.142f),new Vector3(.035f,.140f,.138f)});
        }
        hiker.Pose(0);
        return hiker;
    }
}
