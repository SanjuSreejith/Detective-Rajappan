#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class SetupMaidsRoom
{
    [MenuItem("Tools/Detective/Apply Maid's Room Style (Current Scene)")]
    public static void Setup()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Apply Maid's Room Style");

        Debug.Log("[Setup] Applying Warm Wooden Cabin Maid's Room style...");

        CleanupScene();
        GetOrCreateMaterials(out Material woodWallMat, out Material palePlanksFloorMat, out Material woodMat, out Material darkWoodMat);

        GenerateRoomStructure(woodWallMat, palePlanksFloorMat, woodMat, darkWoodMat);
        SetupLightingAndVolumes();
        SetupPlayer();
        SetupMaid();
        SetupBed(woodMat);
        SpawnFurniture(woodMat, darkWoodMat);
        SetupMirror();
        ApplySafetyColliders();

        Debug.Log("[Setup] Maid's Room generation complete!");
    }

    // ────────────────────────────── MATERIALS ──────────────────────────────
    private static void GetOrCreateMaterials(out Material woodWallMat, out Material palePlanksFloorMat, out Material woodMat, out Material darkWoodMat)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Dark warm brown for wooden plank walls (like pine/cedar panels)
        woodWallMat = new Material(urpLit);
        woodWallMat.color = new Color(0.28f, 0.18f, 0.10f);

        // Pale light wooden planks for the floor
        palePlanksFloorMat = new Material(urpLit);
        palePlanksFloorMat.color = new Color(0.72f, 0.66f, 0.55f);

        // Medium warm brown for furniture
        woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RM_Wood.mat");
        if (woodMat == null)
        {
            woodMat = new Material(urpLit);
            woodMat.color = new Color(0.55f, 0.35f, 0.15f);
        }

        // Darker wood for wardrobe / bed frame
        darkWoodMat = new Material(urpLit);
        darkWoodMat.color = new Color(0.35f, 0.20f, 0.08f);
    }

    // ────────────────────────────── CLEANUP ──────────────────────────────
    private static void CleanupScene()
    {
        string[] unwantedNames = new string[] { "Plane", "Cube", "lightbulb" };
        foreach (GameObject obj in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
        {
            if (obj.transform.parent != null) continue;
            foreach (string badName in unwantedNames)
            {
                if (obj.name.StartsWith(badName))
                {
                    Undo.DestroyObjectImmediate(obj);
                    break;
                }
            }
        }
    }

    // ────────────────────────────── ROOM STRUCTURE ──────────────────────────────
    private static void GenerateRoomStructure(Material wallMat, Material floorMat, Material woodMat, Material darkWoodMat)
    {
        GameObject roomRoot = GameObject.Find("RoomArchitecture");
        if (roomRoot != null) Undo.DestroyObjectImmediate(roomRoot);

        roomRoot = new GameObject("RoomArchitecture");
        Undo.RegisterCreatedObjectUndo(roomRoot, "Create RoomArchitecture");

        GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, Vector3? rotation = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(roomRoot.transform, false);
            box.transform.position = pos;
            box.transform.localScale = scale;
            if (rotation.HasValue) box.transform.eulerAngles = rotation.Value;
            if (mat != null) box.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return box;
        }

        // ── Floor ──
        CreateBox("Floor", new Vector3(0, 0, 0), new Vector3(10, 0.1f, 10), floorMat);

        // ── Ceiling: flat section (right side) + slanted section (left side, like an attic) ──
        CreateBox("Ceiling_Flat", new Vector3(2.5f, 4f, 0), new Vector3(5f, 0.15f, 10f), wallMat);
        // Slanted ceiling panel (left half of room slants down toward the left wall)
        GameObject slantedCeil = CreateBox("Ceiling_Slanted", new Vector3(-2f, 2.8f, 0), new Vector3(6f, 0.15f, 10f), wallMat);
        slantedCeil.transform.eulerAngles = new Vector3(0, 0, -30f);

        // ── Walls ──
        // Left wall (solid)
        CreateBox("Wall_Left", new Vector3(-5, 2, 0), new Vector3(0.4f, 4, 10), wallMat);
        // Right wall with door gap (X=5, door at Z=-3 to Z=-1)
        CreateBox("Wall_Right_Top",    new Vector3(5, 3.5f, 0),    new Vector3(0.4f, 1f, 10f),  wallMat);
        CreateBox("Wall_Right_Bottom", new Vector3(5, 0.5f, 0),    new Vector3(0.4f, 1f, 10f),  wallMat);
        CreateBox("Wall_Right_Left",   new Vector3(5, 2f, 2.5f),   new Vector3(0.4f, 2f, 5f),   wallMat);
        CreateBox("Wall_Right_Right",  new Vector3(5, 2f, -3.5f),  new Vector3(0.4f, 2f, 3f),   wallMat);

        // Front wall (camera side, Z=-5) — solid
        CreateBox("Wall_Front", new Vector3(0, 2, -5), new Vector3(10, 4, 0.4f), wallMat);

        // Back wall (Z=5) with centered window gap (X from -1 to 1, Y from 1.2 to 3.2)
        CreateBox("Wall_Back_Left",   new Vector3(-3.5f, 2f, 5),  new Vector3(3f, 4f, 0.4f),  wallMat);
        CreateBox("Wall_Back_Right",  new Vector3(3.5f, 2f, 5),   new Vector3(3f, 4f, 0.4f),  wallMat);
        CreateBox("Wall_Back_Bottom", new Vector3(0f, 0.6f, 5),   new Vector3(2f, 1.2f, 0.4f), wallMat);
        CreateBox("Wall_Back_Top",    new Vector3(0f, 3.6f, 5),   new Vector3(2f, 0.8f, 0.4f), wallMat);

        // ── Window Frame (cross-diamond pattern) ──
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material windowFrameMat = new Material(urpLit);
        windowFrameMat.color = new Color(0.45f, 0.28f, 0.12f); // dark wood frame
        // Horizontal bar
        CreateBox("Window_H_Bar", new Vector3(0, 2.2f, 4.82f), new Vector3(2f, 0.08f, 0.1f), windowFrameMat);
        // Vertical bar
        CreateBox("Window_V_Bar", new Vector3(0, 2.2f, 4.82f), new Vector3(0.08f, 2f, 0.1f), windowFrameMat);
        // Left diagonal bar
        GameObject diagL = CreateBox("Window_Diag_L", new Vector3(-0.5f, 2.2f, 4.82f), new Vector3(1.4f, 0.07f, 0.08f), windowFrameMat);
        diagL.transform.eulerAngles = new Vector3(0, 0, 45);
        // Right diagonal bar
        GameObject diagR = CreateBox("Window_Diag_R", new Vector3(0.5f, 2.2f, 4.82f), new Vector3(1.4f, 0.07f, 0.08f), windowFrameMat);
        diagR.transform.eulerAngles = new Vector3(0, 0, -45);

        // ── Door (right wall, slightly ajar) ──
        Material doorMat = new Material(urpLit);
        doorMat.color = new Color(0.52f, 0.38f, 0.22f);
        GameObject door = CreateBox("RoomDoor", new Vector3(4.7f, 1.5f, -2.2f), new Vector3(0.1f, 3f, 1.8f), doorMat);
        door.transform.eulerAngles = new Vector3(0, 10f, 0); // Slightly open

        // ── Exposed roof beams ──
        Material beamMat = new Material(urpLit);
        beamMat.color = new Color(0.32f, 0.20f, 0.08f);
        for (int i = -2; i <= 2; i++)
        {
            CreateBox("Beam_" + i, new Vector3(i * 2f, 3.85f, 0), new Vector3(0.2f, 0.25f, 10f), beamMat);
        }
        // Slanted beam on left
        GameObject slantBeam = CreateBox("Beam_Slant", new Vector3(-2.5f, 2.6f, 0), new Vector3(0.2f, 0.25f, 10f), beamMat);
        slantBeam.transform.eulerAngles = new Vector3(0, 0, -30f);
    }

    // ────────────────────────────── LIGHTING ──────────────────────────────
    private static void SetupLightingAndVolumes()
    {
        // Reflection Probe
        GameObject refProbeObj = GameObject.Find("Reflection Probe");
        if (refProbeObj == null)
        {
            refProbeObj = new GameObject("Reflection Probe");
            ReflectionProbe probe = refProbeObj.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.EveryFrame;
            Undo.RegisterCreatedObjectUndo(refProbeObj, "Create Reflection Probe");
        }
        refProbeObj.transform.position = new Vector3(0, 1.5f, 0);
        refProbeObj.GetComponent<ReflectionProbe>().size = new Vector3(10, 5, 10);

        // Global Volume
        GameObject globalVolumeObj = GameObject.Find("Global Volume");
        if (globalVolumeObj == null)
        {
            globalVolumeObj = new GameObject("Global Volume");
            Volume vol = globalVolumeObj.AddComponent<Volume>();
            vol.isGlobal = true;
            Undo.RegisterCreatedObjectUndo(globalVolumeObj, "Create Global Volume");
        }

        // ── Ambient: dark warm night atmosphere ──
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.04f, 0.03f, 0.06f); // Near black purple-brown

        // ── Directional Light: turn off / dim the sun (it's dusk indoors) ──
        GameObject dirLight = GameObject.Find("Directional Light");
        if (dirLight != null)
        {
            Light dl = dirLight.GetComponent<Light>();
            if (dl != null) { dl.intensity = 0f; }
        }

        // ── Remove any leftover ceiling/wall lights ──
        foreach (string n in new[] { "CeilingLight", "CeilingLightFixture", "WallSwitch", "MoonLight" })
        {
            GameObject go = GameObject.Find(n);
            if (go != null) Undo.DestroyObjectImmediate(go);
        }

        // ── Main Candle Light (bedside table, right of bed) ──
        GameObject candleLight = GameObject.Find("LampLight");
        if (candleLight == null)
        {
            candleLight = new GameObject("LampLight");
            candleLight.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(candleLight, "Create CandleLight");
        }
        Light cl = candleLight.GetComponent<Light>();
        if (cl != null)
        {
            cl.type = LightType.Point;
            cl.color = new Color(1f, 0.55f, 0.15f);  // Deep warm orange candle
            cl.intensity = 5.0f;
            cl.range = 9f;
            cl.shadows = LightShadows.Soft;
        }
        // Position beside the bed, on the small nightstand (center-right of room)
        candleLight.transform.position = new Vector3(0.5f, 1.3f, 1.5f);

        // ── Wall Sconce light (left wall, above vanity) ──
        GameObject sconceLight = GameObject.Find("SconceLight");
        if (sconceLight == null)
        {
            sconceLight = new GameObject("SconceLight");
            sconceLight.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(sconceLight, "Create SconceLight");
        }
        Light sl = sconceLight.GetComponent<Light>();
        if (sl != null)
        {
            sl.type = LightType.Point;
            sl.color = new Color(1f, 0.75f, 0.4f);   // warm soft sconce
            sl.intensity = 2.5f;
            sl.range = 5f;
            sl.shadows = LightShadows.None;
        }
        sconceLight.transform.position = new Vector3(-4.4f, 2.3f, 0.5f); // on left wall above desk

        // ── Cool blue-purple evening light from the window ──
        GameObject windowLight = GameObject.Find("WindowLight");
        if (windowLight == null)
        {
            windowLight = new GameObject("WindowLight");
            windowLight.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(windowLight, "Create WindowLight");
        }
        Light wl = windowLight.GetComponent<Light>();
        if (wl != null)
        {
            wl.type = LightType.Spot;
            wl.color = new Color(0.55f, 0.65f, 1.0f);  // pale purple-blue twilight
            wl.intensity = 6f;
            wl.range = 14f;
            wl.spotAngle = 60f;
            wl.shadows = LightShadows.None;
        }
        windowLight.transform.position = new Vector3(0f, 3.8f, 7f);
        windowLight.transform.rotation = Quaternion.Euler(55f, 180f, 0f);
    }

    // ────────────────────────────── PLAYER ──────────────────────────────
    private static void SetupPlayer()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            Undo.AddComponent<CharacterController>(player);
            Undo.AddComponent<FirstPersonController>(player);
            Undo.RegisterCreatedObjectUndo(player, "Create Player");
        }

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(0, 1f, -2f);
        player.transform.rotation = Quaternion.identity;
        if (cc != null) cc.enabled = true;

        CapsuleCollider defaultCollider = player.GetComponent<CapsuleCollider>();
        if (defaultCollider != null) Undo.DestroyObjectImmediate(defaultCollider);

        GameObject mainCameraObj = GameObject.Find("Main Camera");
        if (mainCameraObj != null)
        {
            Undo.SetTransformParent(mainCameraObj.transform, player.transform, "Parent Camera to Player");
            mainCameraObj.transform.localPosition = new Vector3(0, 0.6f, 0);
            mainCameraObj.transform.localRotation = Quaternion.identity;
            Camera mainCam = mainCameraObj.GetComponent<Camera>();
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam, "Set Culling Mask");
                mainCam.cullingMask = ~(1 << 4);
            }
        }

        MeshRenderer playerRenderer = player.GetComponent<MeshRenderer>();
        if (playerRenderer != null) Undo.DestroyObjectImmediate(playerRenderer);

        Transform bodyTransform = player.transform.Find("PlayerBody");
        if (bodyTransform != null) Undo.DestroyObjectImmediate(bodyTransform.gameObject);

        GameObject body = new GameObject("PlayerBody");
        body.transform.SetParent(player.transform, false);
        body.layer = 4;
        Undo.RegisterCreatedObjectUndo(body, "Create Player Body");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material playerMat = new Material(urpLit);
        playerMat.color = new Color(0.15f, 0.15f, 0.25f);

        void CreateBodyPart(string partName, Vector3 pos, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(body.transform, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            part.layer = 4;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<MeshRenderer>().sharedMaterial = playerMat;
        }

        CreateBodyPart("Head",   new Vector3(0, 0.6f, 0),    new Vector3(0.4f, 0.4f, 0.4f));
        CreateBodyPart("Torso",  new Vector3(0, -0.1f, 0),   new Vector3(0.5f, 0.8f, 0.3f));
        CreateBodyPart("Arm_L",  new Vector3(-0.35f, -0.1f, 0), new Vector3(0.15f, 0.8f, 0.15f));
        CreateBodyPart("Arm_R",  new Vector3(0.35f, -0.1f, 0),  new Vector3(0.15f, 0.8f, 0.15f));
        CreateBodyPart("Leg_L",  new Vector3(-0.15f, -0.85f, 0), new Vector3(0.18f, 0.7f, 0.18f));
        CreateBodyPart("Leg_R",  new Vector3(0.15f, -0.85f, 0),  new Vector3(0.18f, 0.7f, 0.18f));
    }

    // ────────────────────────────── MAID ──────────────────────────────
    private static void SetupMaid()
    {
        GameObject maid = GameObject.Find("Maid_NPC");
        if (maid != null) Undo.DestroyObjectImmediate(maid);

        maid = new GameObject("Maid_NPC");
        // Maid stands to the right side of the room near the stove / chair
        maid.transform.position = new Vector3(2.5f, 0, 2f);
        maid.transform.rotation = Quaternion.Euler(0, -135, 0);
        Undo.RegisterCreatedObjectUndo(maid, "Create Maid");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material darkDressMat = new Material(urpLit); darkDressMat.color = new Color(0.12f, 0.12f, 0.20f);
        Material whiteMat = new Material(urpLit); whiteMat.color = new Color(0.92f, 0.92f, 0.90f);
        Material skinMat = new Material(urpLit); skinMat.color = new Color(0.85f, 0.70f, 0.58f);

        GameObject AddPart(string n, PrimitiveType pt, Vector3 p, Vector3 s, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(pt);
            part.name = n; part.transform.SetParent(maid.transform, false);
            part.transform.localPosition = p; part.transform.localScale = s;
            if (mat != null) part.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return part;
        }

        AddPart("Skirt",    PrimitiveType.Cylinder, new Vector3(0, 0.5f, 0),    new Vector3(0.8f, 0.5f, 0.8f), darkDressMat);
        AddPart("Torso",    PrimitiveType.Cube,     new Vector3(0, 1.2f, 0),    new Vector3(0.5f, 0.5f, 0.3f), darkDressMat);
        AddPart("Head",     PrimitiveType.Sphere,   new Vector3(0, 1.7f, 0),    new Vector3(0.4f, 0.4f, 0.4f), skinMat);
        AddPart("Apron",    PrimitiveType.Cube,     new Vector3(0, 0.7f, 0.41f), new Vector3(0.7f, 0.6f, 0.05f), whiteMat);
        AddPart("Headband", PrimitiveType.Cube,     new Vector3(0, 1.8f, 0),    new Vector3(0.45f, 0.1f, 0.45f), whiteMat);
        AddPart("Arm_L",    PrimitiveType.Cylinder, new Vector3(-0.35f, 1.1f, 0), new Vector3(0.15f, 0.4f, 0.15f), darkDressMat);
        AddPart("Arm_R",    PrimitiveType.Cylinder, new Vector3(0.35f, 1.1f, 0),  new Vector3(0.15f, 0.4f, 0.15f), darkDressMat);
    }

    // ────────────────────────────── BED ──────────────────────────────
    private static void SetupBed(Material woodMat)
    {
        GameObject bed = GameObject.Find("Bed_Procedural");
        if (bed != null) Undo.DestroyObjectImmediate(bed);

        bed = new GameObject("Bed_Procedural");
        // Bed is in the center of the room, slightly left, headboard toward the back wall
        bed.transform.position = new Vector3(-1.5f, 0, 1.5f);
        Undo.RegisterCreatedObjectUndo(bed, "Create Bed");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material clothMat = new Material(urpLit); clothMat.color = new Color(0.55f, 0.65f, 0.62f); // teal-grey mattress

        GameObject AddPart(string pName, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = pName; part.transform.SetParent(bed.transform, false);
            part.transform.localPosition = localPos; part.transform.localScale = scale;
            if (mat != null) part.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return part;
        }

        AddPart("FrameBase",  new Vector3(0, 0.3f, 0),    new Vector3(2.2f, 0.2f, 4.2f), woodMat);
        AddPart("Headboard",  new Vector3(0, 0.8f, -2f),  new Vector3(2.2f, 1.6f, 0.2f), woodMat);
        AddPart("Footboard",  new Vector3(0, 0.6f, 2f),   new Vector3(2.2f, 1.2f, 0.2f), woodMat);
        AddPart("Post_FL",    new Vector3(-1.05f, 0.7f, -1.95f), new Vector3(0.15f, 1.4f, 0.15f), woodMat);
        AddPart("Post_FR",    new Vector3(1.05f, 0.7f, -1.95f),  new Vector3(0.15f, 1.4f, 0.15f), woodMat);
        AddPart("Post_BL",    new Vector3(-1.05f, 0.6f, 1.95f),  new Vector3(0.15f, 1.2f, 0.15f), woodMat);
        AddPart("Post_BR",    new Vector3(1.05f, 0.6f, 1.95f),   new Vector3(0.15f, 1.2f, 0.15f), woodMat);
        AddPart("Mattress",   new Vector3(0, 0.5f, 0),    new Vector3(2f, 0.3f, 3.9f),   clothMat);
        AddPart("Pillow",     new Vector3(0, 0.7f, -1.4f), new Vector3(1.2f, 0.15f, 0.8f), new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.88f, 0.88f, 0.85f) });
        // Trunk chest at foot of bed
        AddPart("TrunkBody",  new Vector3(0, 0.25f, 2.6f), new Vector3(1.8f, 0.5f, 0.9f), woodMat);
        AddPart("TrunkLid",   new Vector3(0, 0.52f, 2.6f), new Vector3(1.8f, 0.1f, 0.9f), woodMat);
        // Rug under bed
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Material rugMat = new Material(urpUnlit ?? Shader.Find("Standard")); rugMat.color = new Color(0.30f, 0.20f, 0.25f);
        AddPart("Rug", new Vector3(0, 0.06f, 0.5f), new Vector3(3.2f, 0.02f, 5f), rugMat);
    }

    // ────────────────────────────── FURNITURE ──────────────────────────────
    private static void SpawnFurniture(Material woodMat, Material darkWoodMat)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");

        // Try existing FBX models first
        SpawnObject("DrawerMesha",  new Vector3(-4.5f, 0, 0.5f), new Vector3(0, 90, 0));
        SpawnObject("WeavedChair",  new Vector3(2.5f, 0, 3f),    new Vector3(0, -45, 0));
        SpawnObject("Petrolmax",    new Vector3(4.5f, 0, 3.5f),  new Vector3(0, 0, 0));
        SpawnObject("TransistorRadio", new Vector3(-4.4f, 1.55f, 0.5f), new Vector3(0, 90, 0));
        SpawnObject("Trunk",        new Vector3(-1.5f, 0.05f, 3.4f), new Vector3(0, 90, 0));

        // ── Large Wardrobe (left wall, far corner) ──
        GameObject wardrobe = GetOrCreate("Wardrobe_Proc");
        wardrobe.transform.position = new Vector3(-4.5f, 0, -3f);
        if (wardrobe.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(wardrobe, "Create Wardrobe");
            AddChild(wardrobe, "WardBody",   new Vector3(0, 1.5f, 0),    new Vector3(2f, 3.2f, 1f),    darkWoodMat);
            AddChild(wardrobe, "WardDoor_L", new Vector3(-0.5f, 1.5f, 0.5f), new Vector3(0.95f, 3f, 0.08f), woodMat);
            AddChild(wardrobe, "WardDoor_R", new Vector3(0.5f, 1.5f, 0.5f),  new Vector3(0.95f, 3f, 0.08f), woodMat);
            Material goldMat = new Material(urpLit); goldMat.color = new Color(0.8f, 0.65f, 0.1f);
            AddChild(wardrobe, "Handle_L",   new Vector3(-0.15f, 1.5f, 0.55f), new Vector3(0.05f, 0.15f, 0.05f), goldMat);
            AddChild(wardrobe, "Handle_R",   new Vector3(0.15f, 1.5f, 0.55f),  new Vector3(0.05f, 0.15f, 0.05f), goldMat);
        }

        // ── Vanity/Desk (teal-blue, left wall near sconce) ──
        GameObject desk = GetOrCreate("VanityDesk_Proc");
        desk.transform.position = new Vector3(-4.5f, 0, 0.8f);
        if (desk.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(desk, "Create VanityDesk");
            Material deskMat = new Material(urpLit); deskMat.color = new Color(0.35f, 0.52f, 0.52f); // teal
            AddChild(desk, "DeskTop",    new Vector3(0, 0.85f, 0),   new Vector3(1.6f, 0.08f, 0.9f), deskMat);
            AddChild(desk, "DeskLeg_FL", new Vector3(-0.7f, 0.4f, 0.4f), new Vector3(0.1f, 0.8f, 0.1f), deskMat);
            AddChild(desk, "DeskLeg_FR", new Vector3(0.7f, 0.4f, 0.4f),  new Vector3(0.1f, 0.8f, 0.1f), deskMat);
            AddChild(desk, "DeskLeg_BL", new Vector3(-0.7f, 0.4f, -0.4f), new Vector3(0.1f, 0.8f, 0.1f), deskMat);
            AddChild(desk, "DeskLeg_BR", new Vector3(0.7f, 0.4f, -0.4f),  new Vector3(0.1f, 0.8f, 0.1f), deskMat);
            AddChild(desk, "DeskDrawer", new Vector3(0, 0.5f, 0),    new Vector3(1.4f, 0.55f, 0.8f), deskMat);
            // Small plant pot on desk
            Material potMat = new Material(urpLit); potMat.color = new Color(0.55f, 0.38f, 0.22f);
            Material plantMat = new Material(urpLit); plantMat.color = new Color(0.25f, 0.45f, 0.22f);
            AddChild(desk, "Pot",        new Vector3(0.3f, 0.95f, 0),  new Vector3(0.2f, 0.2f, 0.2f), potMat);
            AddChild(desk, "PlantLeaf",  new Vector3(0.3f, 1.1f, 0),   new Vector3(0.3f, 0.25f, 0.3f), plantMat);
        }

        // ── Small Wall Sconce (left wall) ──
        GameObject sconce = GetOrCreate("WallSconce_Proc");
        sconce.transform.position = new Vector3(-4.8f, 2.3f, 0.5f);
        if (sconce.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(sconce, "Create Sconce");
            Material sconceMat = new Material(urpLit); sconceMat.color = new Color(0.6f, 0.55f, 0.3f);
            AddChild(sconce, "SconceBase",  new Vector3(0, 0, 0),     new Vector3(0.12f, 0.12f, 0.15f), sconceMat);
            AddChild(sconce, "SconceArm",   new Vector3(0.1f, 0, 0),  new Vector3(0.3f, 0.06f, 0.06f), sconceMat);
            Material glowMat = new Material(urpLit); glowMat.color = new Color(1f, 0.9f, 0.5f);
            AddChild(sconce, "SconceGlobe", new Vector3(0.25f, 0, 0), new Vector3(0.2f, 0.25f, 0.2f), glowMat);
        }

        // ── Bedside Table (next to bed, right side) with candle ──
        GameObject nightstand = GetOrCreate("Nightstand_Proc");
        nightstand.transform.position = new Vector3(0.5f, 0, 1.5f);
        if (nightstand.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(nightstand, "Create Nightstand");
            Material nsmat = new Material(urpLit); nsmat.color = new Color(0.42f, 0.20f, 0.08f); // dark red-brown
            AddChild(nightstand, "NSTop",    new Vector3(0, 0.6f, 0),  new Vector3(0.8f, 0.08f, 0.8f), nsmat);
            AddChild(nightstand, "NSBody",   new Vector3(0, 0.3f, 0),  new Vector3(0.75f, 0.55f, 0.75f), nsmat);
            // Candle
            Material candleMat = new Material(urpLit); candleMat.color = new Color(0.95f, 0.92f, 0.85f);
            Material flameMat = new Material(urpLit); flameMat.color = new Color(1f, 0.7f, 0.1f);
            AddChild(nightstand, "CandleBody",  new Vector3(0, 0.7f, 0),   new Vector3(0.08f, 0.18f, 0.08f), candleMat);
            AddChild(nightstand, "CandleFlame", new Vector3(0, 0.82f, 0),  new Vector3(0.05f, 0.08f, 0.05f), flameMat);
        }

        // ── Iron Stove (right side of room) ──
        GameObject stove = GetOrCreate("IronStove_Proc");
        stove.transform.position = new Vector3(3.5f, 0, 3f);
        if (stove.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(stove, "Create IronStove");
            Shader urpLitS = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material ironMat = new Material(urpLitS); ironMat.color = new Color(0.18f, 0.18f, 0.18f);
            AddChild(stove, "StoveBody",    new Vector3(0, 0.6f, 0),     new Vector3(0.8f, 1.2f, 0.8f), ironMat);
            AddChild(stove, "StovePipe",    new Vector3(0, 1.5f, 0),     new Vector3(0.2f, 0.8f, 0.2f), ironMat);
            AddChild(stove, "StoveLeg_FL",  new Vector3(-0.3f, 0.05f, 0.3f),  new Vector3(0.1f, 0.1f, 0.1f), ironMat);
            AddChild(stove, "StoveLeg_FR",  new Vector3(0.3f, 0.05f, 0.3f),   new Vector3(0.1f, 0.1f, 0.1f), ironMat);
            AddChild(stove, "StoveLeg_BL",  new Vector3(-0.3f, 0.05f, -0.3f), new Vector3(0.1f, 0.1f, 0.1f), ironMat);
            AddChild(stove, "StoveLeg_BR",  new Vector3(0.3f, 0.05f, -0.3f),  new Vector3(0.1f, 0.1f, 0.1f), ironMat);
        }

        // ── Wall Shelf with books (right wall) ──
        GameObject shelf = GetOrCreate("WallShelf_Proc");
        shelf.transform.position = new Vector3(4.7f, 2.2f, 1.5f);
        shelf.transform.rotation = Quaternion.Euler(0, -90, 0);
        if (shelf.transform.childCount == 0)
        {
            Undo.RegisterCreatedObjectUndo(shelf, "Create WallShelf");
            Material shelfMat = new Material(urpLit); shelfMat.color = new Color(0.42f, 0.26f, 0.10f);
            AddChild(shelf, "ShelfBoard",  new Vector3(0, 0, 0),      new Vector3(1.8f, 0.08f, 0.35f), shelfMat);
            AddChild(shelf, "ShelfBrace_L", new Vector3(-0.8f, -0.15f, -0.1f), new Vector3(0.06f, 0.25f, 0.25f), shelfMat);
            AddChild(shelf, "ShelfBrace_R", new Vector3(0.8f, -0.15f, -0.1f),  new Vector3(0.06f, 0.25f, 0.25f), shelfMat);
            Color[] bookColors = { new Color(0.6f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.3f), new Color(0.7f, 0.6f, 0.2f), new Color(0.3f, 0.3f, 0.6f) };
            for (int i = 0; i < 4; i++)
            {
                Material bm = new Material(urpLit); bm.color = bookColors[i];
                AddChild(shelf, "Book_" + i, new Vector3(-0.55f + i * 0.35f, 0.1f, 0), new Vector3(0.12f, 0.22f, 0.3f), bm);
            }
        }
    }

    // ────────────────────────────── HELPERS ──────────────────────────────
    private static GameObject GetOrCreate(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) { go = new GameObject(name); }
        return go;
    }

    private static GameObject AddChild(GameObject parent, string partName, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        if (mat != null) part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return part;
    }

    private static void SpawnObject(string modelName, Vector3 position, Vector3 eulerAngles)
    {
        GameObject existing = GameObject.Find(modelName);
        if (existing != null)
        {
            existing.transform.position = position;
            existing.transform.rotation = Quaternion.Euler(eulerAngles);
            return;
        }
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/" + modelName + ".fbx");
        if (prefab != null)
        {
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.name = modelName;
            obj.transform.position = position;
            obj.transform.rotation = Quaternion.Euler(eulerAngles);
            Undo.RegisterCreatedObjectUndo(obj, "Spawn " + modelName);
        }
    }

    // ────────────────────────────── MIRROR ──────────────────────────────
    private static void SetupMirror()
    {
        GameObject mirror = GameObject.Find("RoomMirror");
        if (mirror == null)
        {
            mirror = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mirror.name = "RoomMirror";
            Undo.RegisterCreatedObjectUndo(mirror, "Create Mirror");
        }
        // Small mirror above vanity desk on left wall
        mirror.transform.position = new Vector3(-4.8f, 1.9f, 0.4f);
        mirror.transform.rotation = Quaternion.Euler(0, 90, 0);
        mirror.transform.localScale = new Vector3(0.8f, 1.1f, 1f);

        Material mirrorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MirrorMat.mat");
        if (mirrorMat != null) mirror.GetComponent<MeshRenderer>().sharedMaterial = mirrorMat;

        Transform camTrans = mirror.transform.Find("MirrorCamera");
        GameObject mirrorCamObj = camTrans != null ? camTrans.gameObject : null;
        if (mirrorCamObj == null)
        {
            mirrorCamObj = new GameObject("MirrorCamera");
            mirrorCamObj.transform.SetParent(mirror.transform, false);
            Camera mCam = mirrorCamObj.AddComponent<Camera>();
            RenderTexture mirrorRT = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Materials/MirrorRT.renderTexture");
            if (mirrorRT != null) mCam.targetTexture = mirrorRT;
            mCam.cullingMask = -1;
            MirrorCamera mcScript = mirrorCamObj.AddComponent<MirrorCamera>();
            mcScript.mirrorPlane = mirror.transform;
            Camera mainCam = Camera.main;
            if (mainCam != null) mcScript.mainCamera = mainCam;
        }
    }

    // ────────────────────────────── COLLIDERS ──────────────────────────────
    private static void ApplySafetyColliders()
    {
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (mr.gameObject.layer == 4) continue;
            if (mr.gameObject.GetComponent<Collider>() == null)
                Undo.AddComponent<MeshCollider>(mr.gameObject);
        }

        GameObject safetyFloor = GameObject.Find("UltimateSafetyFloor");
        if (safetyFloor == null)
        {
            safetyFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            safetyFloor.name = "UltimateSafetyFloor";
            Undo.RegisterCreatedObjectUndo(safetyFloor, "Create Ultimate Safety Floor");
        }
        safetyFloor.transform.position = new Vector3(0, -5f, 0);
        safetyFloor.transform.localScale = new Vector3(100f, 10f, 100f);
        MeshRenderer smr = safetyFloor.GetComponent<MeshRenderer>();
        if (smr != null) smr.enabled = false;
    }
}
#endif
