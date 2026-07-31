#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Editor script to generate the "prototype" scene with a fully furnished 3D 1990s Indian Culture House.
/// Features 10 distinct interconnected zones in authentic 90s Indian aesthetic, complete Ceiling/Terrace Roof system,
/// optimized CharacterController collision volume (radius 0.25f, stepOffset 0.45f), non-blocking decor colliders,
/// and Universal ProBuilder Mesh conversion:
/// - Main Hall (Poomukham / Living Room with Jhoola, Easy Chair, BPL CRT TV, Nilavilakku)
/// - Kitchen (Granite counter, Gas stove, LPG cylinder, Steel Vessel Rack, Pickling Jars)
/// - Store Room (Godrej Steel Trunks, Gunny Bags, Kerosene Hurricane Lamp, Brass Uruli)
/// - Room 1: Master Bedroom (Carved Teak Bed, Godrej Steel Almirah, Dressing table with Bangles)
/// - Room 2: Guest Bedroom (Cane-weave Queen bed, Vintage Suitcase)
/// - Room 3: Kids Bedroom (Carrom Board with coins & striker, Brown-paper covered schoolbooks)
/// - Room 4: Study & Detective Office (BSNL Landline Phone, String-tied Sarkari files, Teak desk)
/// - Room 5: Library & Music Lounge (Murphy Transistor Radio, Audio Cassettes, Nataraja statue)
/// - Room 6: Dining Room (Stainless Steel Thali sets, Steel tumblers, Casserole hot-box)
/// - Room 7: Bathroom & Restroom (Iconic Red Plastic Bucket & Mug, Brass water boiler)
/// - Roof System: Ceiling slabs, Motta Maadi terrace, Parapet walls, Sintex water tank, Staircase headhouse.
/// </summary>
[InitializeOnLoad]
public static class GeneratePrototypeHouseScene
{
    private const string SCENE_PATH = "Assets/Scenes/prototype.unity";
    private const string DONE_KEY = "GeneratePrototypeHouseScene_Done_v4";

    static GeneratePrototypeHouseScene()
    {
        if (!SessionState.GetBool(DONE_KEY, false))
        {
            EditorApplication.delayCall += AutoBuild;
        }
    }

    private static void AutoBuild()
    {
        if (SessionState.GetBool(DONE_KEY, false)) return;
        SessionState.SetBool(DONE_KEY, true);
        BuildPrototypeHouseScene();
    }

    [MenuItem("Detective/Generate Prototype House Scene")]
    public static void BuildPrototypeHouseScene()
    {
        Debug.Log("[PrototypeHouse] Starting 1990s Indian House scene generation with optimized movement & visual clarity...");

        // Ensure Materials directory exists
        string matPath = Path.Combine(Application.dataPath, "Materials", "Prototype");
        if (!Directory.Exists(matPath))
            Directory.CreateDirectory(matPath);

        // Ensure Scenes directory exists
        string scenesPath = Path.Combine(Application.dataPath, "Scenes");
        if (!Directory.Exists(scenesPath))
            Directory.CreateDirectory(scenesPath);

        // Create new empty scene
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Create Materials
        var mats = CreateHouseMaterials();

        // Root GameObject
        var houseRoot = new GameObject("RealHouse_Prototype");

        // 1. Structure (Floors, Walls, Doorways)
        BuildHouseStructure(houseRoot.transform, mats);

        // 2. Full Ceiling & Terrace Roof System (Motta Maadi, Parapet, Sintex Tank)
        BuildHouseRoof(houseRoot.transform, mats);

        // 3. Lighting & Atmosphere
        BuildHouseLighting(houseRoot.transform, mats);

        // 4. 1990s Indian Furniture & Objects for each room
        BuildMainHall(houseRoot.transform, mats);
        BuildKitchen(houseRoot.transform, mats);
        BuildStoreRoom(houseRoot.transform, mats);
        BuildMasterBedroom(houseRoot.transform, mats);
        BuildGuestBedroom(houseRoot.transform, mats);
        BuildKidsBedroom(houseRoot.transform, mats);
        BuildStudyOffice(houseRoot.transform, mats);
        BuildLibraryLounge(houseRoot.transform, mats);
        BuildDiningRoom(houseRoot.transform, mats);
        BuildBathroom(houseRoot.transform, mats);

        // 5. Setup Camera & First-Person Player Controller
        SetupPlayerAndCamera(houseRoot.transform);

        // Save scene
        EditorSceneManager.SaveScene(scene, SCENE_PATH);
        AssetDatabase.Refresh();

        Debug.Log($"[PrototypeHouse] ✓ Successfully created ProBuilder 1990s Indian House scene: {SCENE_PATH}");
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("ProBuilder House Generator", "✓ Scene 'prototype' created successfully!\n\nOptimized player movement (0.25f collision radius) and High Visual Clarity (full texture resolution, SMAA anti-aliasing) applied.", "OK");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PROBUILDER CONVERSION HELPER
    // ─────────────────────────────────────────────────────────────────────────

    private static void ConvertToProBuilder(GameObject go)
    {
        if (go == null) return;
        var filter = go.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            try
            {
                var importer = new MeshImporter(go);
                importer.Import();
                var pbMesh = go.GetComponent<ProBuilderMesh>();
                if (pbMesh != null)
                {
                    pbMesh.ToMesh();
                    pbMesh.Refresh();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ProBuilder] Could not convert mesh for {go.name}: {ex.Message}");
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 1990s INDIAN CULTURE MATERIALS SYSTEM
    // ─────────────────────────────────────────────────────────────────────────

    private class HouseMaterials
    {
        public Material RedOxide, MosaicTile, Terracotta, StoreFloor, KitchenTile, Marble;
        public Material WallInterior, WallExterior, WallTrimTeak;
        public Material WoodTeak, WoodRosewood, WoodLight, CaneWeave;
        public Material FabricCrimson, FabricPeacock, FabricSaffron, FabricBeige, FabricNavy;
        public Material LeatherBrown, LeatherDark;
        public Material BrassAntique, Copper, SteelShiny, CastIron, Chrome;
        public Material Glass, CeramicWhite, PicklingJarBrown;
        public Material BookRed, BookBlue, BookGreen, BookGold, PaperBrown;
        public Material GlowLight, TVScreen, PlantGreen;
        public Material DhurrieRed, DhurrieNavy, DhurrieBeige;
        public Material Mirror, PlasticBucketRed, GodrejGreen;
    }

    private static HouseMaterials CreateHouseMaterials()
    {
        var m = new HouseMaterials();
        // Floors
        m.RedOxide          = Mat("PH_RedOxide", new Color32(145, 38, 28, 255), 0.05f, 0.55f);
        m.MosaicTile        = Mat("PH_MosaicTile", new Color32(230, 222, 205, 255), 0.05f, 0.45f);
        m.Terracotta        = Mat("PH_Terracotta", new Color32(185, 85, 52, 255), 0.0f, 0.3f);
        m.StoreFloor        = Mat("PH_StoreFloor", new Color32(110, 105, 98, 255), 0.05f, 0.2f);
        m.KitchenTile       = Mat("PH_KitchenTile", new Color32(60, 65, 70, 255), 0.1f, 0.5f);
        m.Marble            = Mat("PH_Marble", new Color32(240, 240, 243, 255), 0.2f, 0.85f);

        // Walls
        m.WallInterior      = Mat("PH_WallInterior", new Color32(248, 244, 232, 255), 0.0f, 0.1f);
        m.WallExterior      = Mat("PH_WallExterior", new Color32(90, 85, 80, 255), 0.0f, 0.1f);
        m.WallTrimTeak      = Mat("PH_WallTrimTeak", new Color32(85, 45, 20, 255), 0.05f, 0.4f);

        // Wood & Weave
        m.WoodTeak          = Mat("PH_WoodTeak", new Color32(115, 62, 28, 255), 0.05f, 0.45f);
        m.WoodRosewood      = Mat("PH_WoodRosewood", new Color32(65, 28, 16, 255), 0.05f, 0.4f);
        m.WoodLight         = Mat("PH_WoodLight", new Color32(195, 155, 105, 255), 0.05f, 0.3f);
        m.CaneWeave         = Mat("PH_CaneWeave", new Color32(210, 170, 110, 255), 0.0f, 0.25f);

        // Indian Handloom Fabrics
        m.FabricCrimson     = Mat("PH_FabricCrimson", new Color32(140, 22, 32, 255), 0.0f, 0.2f);
        m.FabricPeacock     = Mat("PH_FabricPeacock", new Color32(18, 75, 105, 255), 0.0f, 0.2f);
        m.FabricSaffron     = Mat("PH_FabricSaffron", new Color32(215, 130, 25, 255), 0.0f, 0.2f);
        m.FabricBeige       = Mat("PH_FabricBeige", new Color32(215, 200, 180, 255), 0.0f, 0.2f);
        m.FabricNavy        = Mat("PH_FabricNavy", new Color32(28, 44, 76, 255), 0.0f, 0.2f);

        // Leather & Metal
        m.LeatherBrown      = Mat("PH_LeatherBrown", new Color32(115, 58, 28, 255), 0.15f, 0.4f);
        m.LeatherDark       = Mat("PH_LeatherDark", new Color32(38, 26, 18, 255), 0.2f, 0.5f);
        m.BrassAntique      = Mat("PH_BrassAntique", new Color32(205, 155, 45, 255), 0.85f, 0.65f);
        m.Copper            = Mat("PH_Copper", new Color32(195, 105, 60, 255), 0.85f, 0.65f);
        m.SteelShiny        = Mat("PH_SteelShiny", new Color32(215, 218, 222, 255), 0.9f, 0.85f);
        m.CastIron          = Mat("PH_CastIron", new Color32(40, 42, 45, 255), 0.6f, 0.3f);
        m.Chrome            = Mat("PH_Chrome", new Color32(220, 222, 225, 255), 0.95f, 0.9f);
        m.GodrejGreen       = Mat("PH_GodrejGreen", new Color32(55, 75, 60, 255), 0.5f, 0.5f);

        // Glass & Ceramic
        m.Glass             = Mat("PH_Glass", new Color(0.75f, 0.88f, 0.95f, 0.35f), 0.1f, 0.95f);
        m.CeramicWhite      = Mat("PH_CeramicWhite", new Color32(245, 245, 240, 255), 0.1f, 0.9f);
        m.PicklingJarBrown  = Mat("PH_PicklingJarBrown", new Color32(120, 65, 30, 255), 0.1f, 0.85f);

        // Books & Paper
        m.BookRed           = Mat("PH_BookRed", new Color32(150, 30, 30, 255), 0.0f, 0.3f);
        m.BookBlue          = Mat("PH_BookBlue", new Color32(35, 75, 150, 255), 0.0f, 0.3f);
        m.BookGreen         = Mat("PH_BookGreen", new Color32(35, 120, 60, 255), 0.0f, 0.3f);
        m.BookGold          = Mat("PH_BookGold", new Color32(190, 150, 40, 255), 0.2f, 0.4f);
        m.PaperBrown        = Mat("PH_PaperBrown", new Color32(175, 140, 95, 255), 0.0f, 0.2f);

        // Atmosphere & Media
        m.GlowLight         = Mat("PH_GlowLight", new Color32(255, 235, 180, 255), 0.0f, 0.5f);
        SetEmission(m.GlowLight, new Color(1.0f, 0.88f, 0.65f) * 2.5f);
        m.TVScreen          = Mat("PH_TVScreen", new Color32(15, 22, 30, 255), 0.4f, 0.75f);
        m.PlantGreen        = Mat("PH_PlantGreen", new Color32(40, 120, 50, 255), 0.0f, 0.25f);

        // Dhurrie Rugs
        m.DhurrieRed        = Mat("PH_DhurrieRed", new Color32(130, 30, 40, 255), 0.0f, 0.15f);
        m.DhurrieNavy       = Mat("PH_DhurrieNavy", new Color32(25, 45, 80, 255), 0.0f, 0.15f);
        m.DhurrieBeige      = Mat("PH_DhurrieBeige", new Color32(190, 175, 150, 255), 0.0f, 0.15f);

        m.Mirror            = Mat("PH_Mirror", new Color32(230, 235, 240, 255), 0.98f, 0.98f);
        m.PlasticBucketRed  = Mat("PH_PlasticBucketRed", new Color32(210, 35, 35, 255), 0.1f, 0.6f);

        return m;
    }

    private static Material Mat(string name, Color color, float metallic, float smoothness)
    {
        string path = $"Assets/Materials/Prototype/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { name = name, color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void SetEmission(Material m, Color ec)
    {
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", ec);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HOUSE ARCHITECTURE & WALL LAYOUT
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildHouseStructure(Transform parent, HouseMaterials mats)
    {
        var structGroup = CreateGroup("Architecture", parent);

        float wallH = 3.5f;
        float wallT = 0.25f;

        // 1. FLOORS (Red Oxide & Mosaic Floors)
        CreateFloor(structGroup, "Floor_MainHall",     new Vector3(0, 0, 0),      new Vector3(12, 0.1f, 10), mats.RedOxide);
        CreateFloor(structGroup, "Floor_Kitchen",      new Vector3(12, 0, 10),    new Vector3(12, 0.1f, 10), mats.KitchenTile);
        CreateFloor(structGroup, "Floor_StoreRoom",    new Vector3(-12, 0, 10),   new Vector3(12, 0.1f, 10), mats.StoreFloor);
        CreateFloor(structGroup, "Floor_MasterBed",    new Vector3(-12, 0, -10),  new Vector3(12, 0.1f, 10), mats.MosaicTile);
        CreateFloor(structGroup, "Floor_GuestBed",     new Vector3(12, 0, -10),   new Vector3(12, 0.1f, 10), mats.MosaicTile);
        CreateFloor(structGroup, "Floor_KidsBed",      new Vector3(12, 0, 0),     new Vector3(12, 0.1f, 10), mats.MosaicTile);
        CreateFloor(structGroup, "Floor_StudyOffice",  new Vector3(-12, 0, 0),    new Vector3(12, 0.1f, 10), mats.RedOxide);
        CreateFloor(structGroup, "Floor_LibraryLounge",new Vector3(0, 0, 10),     new Vector3(12, 0.1f, 10), mats.RedOxide);
        CreateFloor(structGroup, "Floor_DiningRoom",   new Vector3(0, 0, -10),    new Vector3(12, 0.1f, 10), mats.MosaicTile);
        CreateFloor(structGroup, "Floor_Bathroom",     new Vector3(0, 0, 19),     new Vector3(12, 0.1f, 8),  mats.MosaicTile);

        // 2. CEILING BEAMS (Heavy Teak Support Beams)
        for (float z = -4f; z <= 4f; z += 2f)
            CreateDecorCube(structGroup, "HallBeam", new Vector3(0, wallH - 0.1f, z), new Vector3(11.8f, 0.18f, 0.25f), mats.WoodTeak);

        // 3. WALLS WITH DOORWAY CUTOUTS & TEAK TRIM
        var wallsGroup = CreateGroup("Walls", structGroup);

        CreateWallSegment(wallsGroup, "Wall_Outer_NorthLeft",  new Vector3(-12, wallH/2f, 15), new Vector3(12, wallH, wallT), mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_NorthRight", new Vector3(12, wallH/2f, 15),  new Vector3(12, wallH, wallT), mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_BathNorth",  new Vector3(0, wallH/2f, 23),   new Vector3(12, wallH, wallT), mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_BathWest",   new Vector3(-6, wallH/2f, 19),  new Vector3(wallT, wallH, 8),  mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_BathEast",   new Vector3(6, wallH/2f, 19),   new Vector3(wallT, wallH, 8),  mats.WallExterior);

        CreateWallSegment(wallsGroup, "Wall_Outer_South",      new Vector3(0, wallH/2f, -15),  new Vector3(36, wallH, wallT), mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_West",       new Vector3(-18, wallH/2f, 0),  new Vector3(wallT, wallH, 30), mats.WallExterior);
        CreateWallSegment(wallsGroup, "Wall_Outer_East",       new Vector3(18, wallH/2f, 0),   new Vector3(wallT, wallH, 30), mats.WallExterior);

        CreateWallWithDoorway(wallsGroup, "Wall_Z5_West",  new Vector3(-12, 0, 5), 12f, wallH, wallT, true, -3f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_Z5_Center",new Vector3(0, 0, 5),   12f, wallH, wallT, true, 0f,   mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_Z5_East",  new Vector3(12, 0, 5),  12f, wallH, wallT, true, 3f,   mats.WallInterior, mats.WoodTeak);

        CreateWallWithDoorway(wallsGroup, "Wall_Z-5_West",  new Vector3(-12, 0, -5), 12f, wallH, wallT, true, -3f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_Z-5_Center",new Vector3(0, 0, -5),   12f, wallH, wallT, true, 0f,   mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_Z-5_East",  new Vector3(12, 0, -5),  12f, wallH, wallT, true, 3f,   mats.WallInterior, mats.WoodTeak);

        CreateWallWithDoorway(wallsGroup, "Wall_Z15_Bath",  new Vector3(0, 0, 15), 12f, wallH, wallT, true, 0f, mats.WallInterior, mats.WoodTeak);

        CreateWallWithDoorway(wallsGroup, "Wall_X-6_North", new Vector3(-6, 0, 10), 10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_X-6_Center",new Vector3(-6, 0, 0),  10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_X-6_South", new Vector3(-6, 0, -10),10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);

        CreateWallWithDoorway(wallsGroup, "Wall_X6_North",  new Vector3(6, 0, 10), 10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_X6_Center", new Vector3(6, 0, 0),  10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);
        CreateWallWithDoorway(wallsGroup, "Wall_X6_South",  new Vector3(6, 0, -10), 10f, wallH, wallT, false, 0f, mats.WallInterior, mats.WoodTeak);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HOUSE CEILING & TERRACE ROOF SYSTEM (MOTTA MAADI)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildHouseRoof(Transform parent, HouseMaterials mats)
    {
        var roofGroup = CreateGroup("RoofAndTerrace", parent);
        float wallH = 3.5f;

        CreateFloor(roofGroup, "Ceiling_MainHall",     new Vector3(0, wallH, 0),      new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_Kitchen",      new Vector3(12, wallH, 10),    new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_StoreRoom",    new Vector3(-12, wallH, 10),   new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_MasterBed",    new Vector3(-12, wallH, -10),  new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_GuestBed",     new Vector3(12, wallH, -10),   new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_KidsBed",      new Vector3(12, wallH, 0),     new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_StudyOffice",  new Vector3(-12, wallH, 0),    new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_LibraryLounge",new Vector3(0, wallH, 10),     new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_DiningRoom",   new Vector3(0, wallH, -10),    new Vector3(12, 0.15f, 10), mats.WallInterior);
        CreateFloor(roofGroup, "Ceiling_Bathroom",     new Vector3(0, wallH, 19),     new Vector3(12, 0.15f, 8),  mats.WallInterior);

        float terraceY = wallH + 0.08f;
        CreateFloor(roofGroup, "TerraceFloor_Main", new Vector3(0, terraceY, 0), new Vector3(36.2f, 0.08f, 30.2f), mats.Terracotta);
        CreateFloor(roofGroup, "TerraceFloor_Bath", new Vector3(0, terraceY, 19), new Vector3(12.2f, 0.08f, 8.2f), mats.Terracotta);

        float paraH = 1.0f;
        float paraY = terraceY + paraH / 2f;
        float wallT = 0.25f;

        CreateWallSegment(roofGroup, "Parapet_North_Left",  new Vector3(-12, paraY, 15.1f), new Vector3(12, paraH, wallT), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_North_Right", new Vector3(12, paraY, 15.1f),  new Vector3(12, paraH, wallT), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_Bath_North",  new Vector3(0, paraY, 23.1f),   new Vector3(12, paraH, wallT), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_Bath_West",   new Vector3(-6.1f, paraY, 19f),  new Vector3(wallT, paraH, 8f), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_Bath_East",   new Vector3(6.1f, paraY, 19f),   new Vector3(wallT, paraH, 8f), mats.WallInterior);

        CreateWallSegment(roofGroup, "Parapet_South",      new Vector3(0, paraY, -15.1f),  new Vector3(36.2f, paraH, wallT), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_West",       new Vector3(-18.1f, paraY, 0f),  new Vector3(wallT, paraH, 30.2f), mats.WallInterior);
        CreateWallSegment(roofGroup, "Parapet_East",       new Vector3(18.1f, paraY, 0f),   new Vector3(wallT, paraH, 30.2f), mats.WallInterior);

        var tankGroup = CreateGroup("SintexWaterTank", roofGroup);
        tankGroup.transform.position = new Vector3(12f, terraceY, 12f);
        CreateCube(tankGroup, "Platform", new Vector3(0, 0.4f, 0), new Vector3(2.2f, 0.8f, 2.2f), mats.KitchenTile);
        CreateDecorCylinder(tankGroup, "TankBody", new Vector3(0, 1.6f, 0), new Vector3(1.6f, 0.8f, 1.6f), mats.CastIron);
        CreateDecorCylinder(tankGroup, "TankLid",  new Vector3(0, 2.45f, 0), new Vector3(1.2f, 0.08f, 1.2f), mats.CastIron);
        CreateDecorCylinder(tankGroup, "PVCPipe1", new Vector3(0.7f, 1.0f, 0), new Vector3(0.08f, 0.6f, 0.08f), mats.CeramicWhite);

        var headhouse = CreateGroup("StaircaseHeadhouse", roofGroup);
        headhouse.transform.position = new Vector3(-12f, terraceY, 5f);
        CreateCube(headhouse, "CabinRoom", new Vector3(0, 1.2f, 0), new Vector3(3.5f, 2.4f, 3.5f), mats.WallInterior);
        CreateCube(headhouse, "Door",      new Vector3(0, 1.0f, -1.76f), new Vector3(1.2f, 2.0f, 0.08f), mats.WoodTeak);

        var clothesLine = CreateGroup("ClothesDryingLines", roofGroup);
        clothesLine.transform.position = new Vector3(0, terraceY, -5f);
        CreateDecorCylinder(clothesLine, "PoleLeft",  new Vector3(-5f, 1.0f, 0), new Vector3(0.06f, 1.0f, 0.06f), mats.SteelShiny);
        CreateDecorCylinder(clothesLine, "PoleRight", new Vector3(5f, 1.0f, 0),  new Vector3(0.06f, 1.0f, 0.06f), mats.SteelShiny);
        CreateDecorCylinder(clothesLine, "Line1",     new Vector3(0, 1.8f, -0.4f), new Vector3(0.02f, 0.02f, 10f), mats.SteelShiny, new Vector3(0, 90, 0));
        CreateDecorCylinder(clothesLine, "Line2",     new Vector3(0, 1.8f, 0.4f),  new Vector3(0.02f, 0.02f, 10f), mats.SteelShiny, new Vector3(0, 90, 0));
    }

    private static void CreateFloor(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
        f.name = name;
        f.transform.SetParent(parent, false);
        f.transform.position = pos - new Vector3(0, 0.05f, 0);
        f.transform.localScale = size;
        f.GetComponent<MeshRenderer>().sharedMaterial = mat;
        ConvertToProBuilder(f);
    }

    private static void CreateWallWithDoorway(Transform parent, string name, Vector3 centerPos, float length, float height, float thickness, bool isHorizontal, float doorOffset, Material wallMat, Material frameMat)
    {
        var group = CreateGroup(name, parent);
        float doorW = 2.2f;
        float doorH = 2.5f;

        float sideLen1 = (length - doorW) / 2f + doorOffset;
        float sideLen2 = (length - doorW) / 2f - doorOffset;

        if (isHorizontal)
        {
            if (sideLen1 > 0.1f)
            {
                float posX = centerPos.x - length/2f + sideLen1/2f;
                CreateCube(group, "WallSeg_1", new Vector3(posX, height/2f, centerPos.z), new Vector3(sideLen1, height, thickness), wallMat);
            }
            if (sideLen2 > 0.1f)
            {
                float posX = centerPos.x + length/2f - sideLen2/2f;
                CreateCube(group, "WallSeg_2", new Vector3(posX, height/2f, centerPos.z), new Vector3(sideLen2, height, thickness), wallMat);
            }
            float topH = height - doorH;
            if (topH > 0.1f)
            {
                float doorCenterX = centerPos.x + doorOffset;
                CreateCube(group, "WallLintel", new Vector3(doorCenterX, doorH + topH/2f, centerPos.z), new Vector3(doorW, topH, thickness), wallMat);
            }
            float frameX = centerPos.x + doorOffset;
            CreateDecorCube(group, "FrameLeft",  new Vector3(frameX - doorW/2f - 0.05f, doorH/2f, centerPos.z), new Vector3(0.08f, doorH, thickness * 1.2f), frameMat);
            CreateDecorCube(group, "FrameRight", new Vector3(frameX + doorW/2f + 0.05f, doorH/2f, centerPos.z), new Vector3(0.08f, doorH, thickness * 1.2f), frameMat);
            CreateDecorCube(group, "FrameTop",   new Vector3(frameX, doorH + 0.04f, centerPos.z), new Vector3(doorW + 0.18f, 0.08f, thickness * 1.2f), frameMat);
        }
        else
        {
            if (sideLen1 > 0.1f)
            {
                float posZ = centerPos.z - length/2f + sideLen1/2f;
                CreateCube(group, "WallSeg_1", new Vector3(centerPos.x, height/2f, posZ), new Vector3(thickness, height, sideLen1), wallMat);
            }
            if (sideLen2 > 0.1f)
            {
                float posZ = centerPos.z + length/2f - sideLen2/2f;
                CreateCube(group, "WallSeg_2", new Vector3(centerPos.x, height/2f, posZ), new Vector3(thickness, height, sideLen2), wallMat);
            }
            float topH = height - doorH;
            if (topH > 0.1f)
            {
                float doorCenterZ = centerPos.z + doorOffset;
                CreateCube(group, "WallLintel", new Vector3(centerPos.x, doorH + topH/2f, doorCenterZ), new Vector3(thickness, topH, doorW), wallMat);
            }
            float frameZ = centerPos.z + doorOffset;
            CreateDecorCube(group, "FrameLeft",  new Vector3(centerPos.x, doorH/2f, frameZ - doorW/2f - 0.05f), new Vector3(thickness * 1.2f, doorH, 0.08f), frameMat);
            CreateDecorCube(group, "FrameRight", new Vector3(centerPos.x, doorH/2f, frameZ + doorW/2f + 0.05f), new Vector3(thickness * 1.2f, doorH, 0.08f), frameMat);
            CreateDecorCube(group, "FrameTop",   new Vector3(centerPos.x, doorH + 0.04f, frameZ), new Vector3(thickness * 1.2f, 0.08f, doorW + 0.18f), frameMat);
        }
    }

    private static void CreateWallSegment(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        CreateCube(parent, name, pos, size, mat);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // LIGHTING & ATMOSPHERE
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildHouseLighting(Transform parent, HouseMaterials mats)
    {
        var lightGroup = CreateGroup("Lighting", parent);

        var sunObj = new GameObject("DirectionalSunLight");
        sunObj.transform.SetParent(lightGroup.transform, false);
        sunObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var sun = sunObj.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.92f, 0.80f);
        sun.intensity = 0.65f;
        sun.shadows = LightShadows.Soft;

        AddRoomLight(lightGroup, "Light_MainHall",     new Vector3(0, 3.2f, 0),      new Color(1.0f, 0.88f, 0.70f), 3.5f, 15f);
        AddRoomLight(lightGroup, "Light_Kitchen",      new Vector3(12, 3.2f, 10),    new Color(0.95f, 0.95f, 0.90f), 3.5f, 15f);
        AddRoomLight(lightGroup, "Light_StoreRoom",    new Vector3(-12, 3.2f, 10),   new Color(1.0f, 0.80f, 0.55f), 2.8f, 14f);
        AddRoomLight(lightGroup, "Light_MasterBed",    new Vector3(-12, 3.2f, -10),  new Color(1.0f, 0.88f, 0.72f), 2.8f, 14f);
        AddRoomLight(lightGroup, "Light_GuestBed",     new Vector3(12, 3.2f, -10),   new Color(1.0f, 0.88f, 0.72f), 2.8f, 14f);
        AddRoomLight(lightGroup, "Light_KidsBed",      new Vector3(12, 3.2f, 0),     new Color(1.0f, 0.92f, 0.78f), 2.8f, 14f);
        AddRoomLight(lightGroup, "Light_StudyOffice",  new Vector3(-12, 3.2f, 0),    new Color(1.0f, 0.88f, 0.72f), 3.0f, 14f);
        AddRoomLight(lightGroup, "Light_LibraryLounge",new Vector3(0, 3.2f, 10),     new Color(1.0f, 0.85f, 0.68f), 3.2f, 14f);
        AddRoomLight(lightGroup, "Light_DiningRoom",   new Vector3(0, 3.2f, -10),    new Color(1.0f, 0.88f, 0.72f), 3.5f, 14f);
        AddRoomLight(lightGroup, "Light_Bathroom",     new Vector3(0, 3.2f, 19),     new Color(0.95f, 0.98f, 0.95f), 3.0f, 12f);
    }

    private static void AddRoomLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        var lightObj = new GameObject(name);
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.position = pos;
        var lt = lightObj.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = color;
        lt.intensity = intensity;
        lt.range = range;
        lt.shadows = LightShadows.None;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 1: MAIN HALL (90s INDIAN LIVING ROOM / POOMUKHAM)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildMainHall(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_MainHall", parent);
        Vector3 origin = new Vector3(0, 0, 0);

        CreateDecorCube(room, "DhurrieRug", origin + new Vector3(0, 0.01f, 0), new Vector3(6.5f, 0.02f, 5.5f), mats.DhurrieNavy);

        var jhoola = CreateGroup("WoodenJhoola", room);
        jhoola.transform.position = origin + new Vector3(-2.2f, 0, 1.2f);
        CreateCube(jhoola, "JhoolaSeat",    new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.12f, 0.85f), mats.WoodTeak);
        CreateDecorCube(jhoola, "JhoolaCushion", new Vector3(0, 0.53f, 0), new Vector3(1.9f, 0.06f, 0.8f), mats.FabricCrimson);
        CreateDecorCylinder(jhoola, "Chain_FL", new Vector3(-0.9f, 1.8f, -0.35f), new Vector3(0.04f, 1.35f, 0.04f), mats.BrassAntique);
        CreateDecorCylinder(jhoola, "Chain_FR", new Vector3(0.9f, 1.8f, -0.35f),  new Vector3(0.04f, 1.35f, 0.04f), mats.BrassAntique);
        CreateDecorCylinder(jhoola, "Chain_BL", new Vector3(-0.9f, 1.8f, 0.35f),  new Vector3(0.04f, 1.35f, 0.04f), mats.BrassAntique);
        CreateDecorCylinder(jhoola, "Chain_BR", new Vector3(0.9f, 1.8f, 0.35f),   new Vector3(0.04f, 1.35f, 0.04f), mats.BrassAntique);

        var easyChair = CreateGroup("PlantersEasyChair", room);
        easyChair.transform.position = origin + new Vector3(3.2f, 0, -2.5f);
        easyChair.transform.rotation = Quaternion.Euler(0, -45f, 0);
        CreateCube(easyChair, "Frame", new Vector3(0, 0.25f, 0), new Vector3(0.85f, 0.1f, 1.4f), mats.WoodTeak, new Vector3(-15, 0, 0));
        CreateDecorCube(easyChair, "CaneSeat", new Vector3(0, 0.28f, 0), new Vector3(0.75f, 0.05f, 1.3f), mats.CaneWeave, new Vector3(-15, 0, 0));
        CreateDecorCube(easyChair, "ExtendedArmL", new Vector3(-0.48f, 0.5f, 0.3f), new Vector3(0.12f, 0.08f, 1.2f), mats.WoodTeak);
        CreateDecorCube(easyChair, "ExtendedArmR", new Vector3(0.48f, 0.5f, 0.3f),  new Vector3(0.12f, 0.08f, 1.2f), mats.WoodTeak);

        var sofa = CreateGroup("TeakwoodSofa", room);
        sofa.transform.position = origin + new Vector3(-1.8f, 0, -2.2f);
        CreateCube(sofa, "TeakFrame", new Vector3(0, 0.22f, 0),      new Vector3(3.0f, 0.25f, 1.0f), mats.WoodTeak);
        CreateDecorCube(sofa, "Cushion",   new Vector3(0, 0.42f, -0.05f), new Vector3(2.8f, 0.22f, 0.9f), mats.FabricSaffron);
        CreateDecorCube(sofa, "BackRest",  new Vector3(0, 0.80f, -0.42f), new Vector3(3.0f, 0.55f, 0.2f), mats.CaneWeave);
        CreateDecorCube(sofa, "ArmL",      new Vector3(-1.4f, 0.58f, 0),  new Vector3(0.22f, 0.45f, 1.0f), mats.WoodTeak);
        CreateDecorCube(sofa, "ArmR",      new Vector3(1.4f, 0.58f, 0),   new Vector3(0.22f, 0.45f, 1.0f), mats.WoodTeak);

        var tvUnit = CreateGroup("TV_Console_90s", room);
        tvUnit.transform.position = origin + new Vector3(0, 0, 4.3f);
        CreateCube(tvUnit, "Cabinet",     new Vector3(0, 0.4f, 0),   new Vector3(2.8f, 0.8f, 0.75f), mats.WoodTeak);
        CreateDecorCube(tvUnit, "CRT_Body",    new Vector3(0, 1.25f, 0),  new Vector3(1.8f, 1.0f, 1.1f), mats.CastIron);
        CreateDecorCube(tvUnit, "CRT_Screen",  new Vector3(0, 1.25f, -0.52f), new Vector3(1.4f, 0.85f, 0.08f), mats.TVScreen);
        CreateDecorCylinder(tvUnit, "CRT_Knob1", new Vector3(0.72f, 1.4f, -0.54f), new Vector3(0.08f, 0.04f, 0.08f), mats.BrassAntique, new Vector3(90, 0, 0));
        CreateDecorCylinder(tvUnit, "CRT_Knob2", new Vector3(0.72f, 1.1f, -0.54f), new Vector3(0.08f, 0.04f, 0.08f), mats.BrassAntique, new Vector3(90, 0, 0));
        CreateDecorCube(tvUnit, "LaceDoily",   new Vector3(0, 1.76f, -0.1f), new Vector3(1.4f, 0.02f, 0.8f), mats.FabricBeige);
        CreateDecorCube(tvUnit, "VCRPlayer",   new Vector3(-0.5f, 0.84f, 0.05f), new Vector3(0.8f, 0.14f, 0.45f), mats.CastIron);

        var table = CreateGroup("TeakCoffeeTable", room);
        table.transform.position = origin + new Vector3(-0.5f, 0, 0.5f);
        CreateCube(table, "Top",  new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.06f, 0.9f), mats.WoodTeak);
        CreateDecorCylinder(table, "L1", new Vector3(-0.7f, 0.22f, -0.35f), new Vector3(0.08f, 0.22f, 0.08f), mats.WoodTeak);
        CreateDecorCylinder(table, "L2", new Vector3(0.7f, 0.22f, -0.35f),  new Vector3(0.08f, 0.22f, 0.08f), mats.WoodTeak);
        CreateDecorCylinder(table, "L3", new Vector3(-0.7f, 0.22f, 0.35f),  new Vector3(0.08f, 0.22f, 0.08f), mats.WoodTeak);
        CreateDecorCylinder(table, "L4", new Vector3(0.7f, 0.22f, 0.35f),   new Vector3(0.08f, 0.22f, 0.08f), mats.WoodTeak);
        CreateDecorCylinder(table, "BrassTumbler1", new Vector3(-0.3f, 0.52f, 0.1f), new Vector3(0.08f, 0.08f, 0.08f), mats.BrassAntique);
        CreateDecorCylinder(table, "BrassTumbler2", new Vector3(-0.1f, 0.52f, 0.1f), new Vector3(0.08f, 0.08f, 0.08f), mats.BrassAntique);
        CreateDecorCylinder(table, "ThermosFlask",  new Vector3(0.3f, 0.58f, -0.1f),  new Vector3(0.12f, 0.16f, 0.12f), mats.Copper);

        var nilavilakku = CreateGroup("NilavilakkuLamp", room);
        nilavilakku.transform.position = origin + new Vector3(4.8f, 0, 3.8f);
        CreateDecorCylinder(nilavilakku, "Plate", new Vector3(0, 0.03f, 0), new Vector3(0.6f, 0.03f, 0.6f), mats.BrassAntique);
        CreateDecorCylinder(nilavilakku, "Stem",  new Vector3(0, 0.75f, 0), new Vector3(0.08f, 0.75f, 0.08f), mats.BrassAntique);
        CreateDecorCylinder(nilavilakku, "Dish1", new Vector3(0, 0.6f, 0),  new Vector3(0.45f, 0.04f, 0.45f), mats.BrassAntique);
        CreateDecorCylinder(nilavilakku, "Dish2", new Vector3(0, 1.1f, 0),  new Vector3(0.32f, 0.04f, 0.32f), mats.BrassAntique);
        CreateDecorSphere(nilavilakku, "Crown",   new Vector3(0, 1.55f, 0), new Vector3(0.12f, 0.18f, 0.12f), mats.BrassAntique);

        var urli = CreateGroup("UrliFlowers", room);
        urli.transform.position = origin + new Vector3(-4.5f, 0, 3.8f);
        CreateDecorCylinder(urli, "Bowl", new Vector3(0, 0.18f, 0), new Vector3(0.7f, 0.12f, 0.7f), mats.BrassAntique);
        for (int f = 0; f < 5; f++)
        {
            float ang = f * 72f * Mathf.Deg2Rad;
            Vector3 fPos = new Vector3(Mathf.Cos(ang) * 0.2f, 0.26f, Mathf.Sin(ang) * 0.2f);
            CreateDecorSphere(urli, $"Flower_{f}", fPos, new Vector3(0.12f, 0.08f, 0.12f), (f % 2 == 0) ? mats.FabricSaffron : mats.FabricCrimson);
        }

        var fan = CreateGroup("CeilingFan_90s", room);
        fan.transform.position = origin + new Vector3(0, 3.1f, 0);
        CreateDecorCylinder(fan, "Rod",   new Vector3(0, 0.2f, 0),  new Vector3(0.04f, 0.2f, 0.04f), mats.WoodRosewood);
        CreateDecorCylinder(fan, "Motor", new Vector3(0, 0.0f, 0),  new Vector3(0.45f, 0.08f, 0.45f), mats.WoodRosewood);
        for (int b = 0; b < 3; b++)
        {
            float ang = b * 120f;
            var blade = CreateDecorCube(fan, $"Blade_{b}", Vector3.zero, new Vector3(0.16f, 0.02f, 1.2f), mats.WoodRosewood);
            blade.transform.localPosition = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 0.6f);
            blade.transform.localRotation = Quaternion.Euler(0, ang, 0);
        }

        var clock = CreateGroup("AjantaWallClock", room);
        clock.transform.position = origin + new Vector3(-5.8f, 2.2f, 0);
        CreateDecorCube(clock, "Frame", new Vector3(0, 0, 0), new Vector3(0.05f, 0.65f, 0.65f), mats.WoodTeak);
        CreateDecorCube(clock, "Face",  new Vector3(0.03f, 0, 0), new Vector3(0.02f, 0.55f, 0.55f), mats.CeramicWhite);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 2: KITCHEN (1990s INDIAN KITCHEN)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildKitchen(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_Kitchen", parent);
        Vector3 origin = new Vector3(12, 0, 10);

        var counter = CreateGroup("KitchenCounter", room);
        counter.transform.position = origin + new Vector3(4.8f, 0, -1.0f);
        CreateCube(counter, "BaseEast", new Vector3(0, 0.45f, 0), new Vector3(1.1f, 0.9f, 8.0f), mats.WoodTeak);
        CreateCube(counter, "TopEast",  new Vector3(0, 0.93f, 0), new Vector3(1.2f, 0.06f, 8.1f), mats.KitchenTile);
        CreateCube(counter, "BaseNorth", new Vector3(-2.8f, 0.45f, 3.45f), new Vector3(4.5f, 0.9f, 1.1f), mats.WoodTeak);
        CreateCube(counter, "TopNorth",  new Vector3(-2.8f, 0.93f, 3.45f), new Vector3(4.6f, 0.06f, 1.2f), mats.KitchenTile);

        var stove = CreateGroup("GasStove_Prestige", room);
        stove.transform.position = origin + new Vector3(4.8f, 0.95f, -2.5f);
        CreateDecorCube(stove, "SteelBody", new Vector3(0, 0.04f, 0), new Vector3(0.65f, 0.08f, 1.1f), mats.SteelShiny);
        CreateDecorCylinder(stove, "BurnerL", new Vector3(0, 0.09f, -0.28f), new Vector3(0.2f, 0.02f, 0.2f), mats.BrassAntique);
        CreateDecorCylinder(stove, "BurnerR", new Vector3(0, 0.09f, 0.28f),  new Vector3(0.2f, 0.02f, 0.2f), mats.BrassAntique);

        var cylinder = CreateGroup("LPGCylinder", room);
        cylinder.transform.position = origin + new Vector3(4.3f, 0, -4.0f);
        CreateDecorCylinder(cylinder, "Body",  new Vector3(0, 0.42f, 0), new Vector3(0.42f, 0.42f, 0.42f), mats.PlasticBucketRed);
        CreateDecorCylinder(cylinder, "Collar",new Vector3(0, 0.88f, 0), new Vector3(0.3f, 0.06f, 0.3f),  mats.PlasticBucketRed);
        CreateDecorCylinder(cylinder, "Valve", new Vector3(0, 0.92f, 0), new Vector3(0.08f, 0.05f, 0.08f), mats.BrassAntique);

        var vesselRack = CreateGroup("SteelVesselRack", room);
        vesselRack.transform.position = origin + new Vector3(5.8f, 1.8f, 0f);
        CreateDecorCube(vesselRack, "Frame", new Vector3(0, 0, 0), new Vector3(0.25f, 1.5f, 2.2f), mats.SteelShiny);
        for (int r = 0; r < 3; r++)
        {
            float yP = -0.5f + r * 0.5f;
            CreateDecorCube(vesselRack, $"Shelf_{r}", new Vector3(-0.05f, yP, 0), new Vector3(0.35f, 0.03f, 2.1f), mats.SteelShiny);
            for (int d = 0; d < 4; d++)
            {
                CreateDecorCylinder(vesselRack, $"Dabba_{r}_{d}", new Vector3(-0.05f, yP + 0.15f, -0.7f + d * 0.45f), new Vector3(0.18f, 0.12f, 0.18f), mats.SteelShiny);
            }
        }

        var bharani = CreateGroup("PicklingJars", room);
        bharani.transform.position = origin + new Vector3(2.5f, 0.96f, 3.45f);
        for (int b = 0; b < 3; b++)
        {
            var jar = CreateGroup($"BharaniJar_{b}", bharani);
            jar.transform.position = bharani.transform.position + new Vector3(-0.6f + b * 0.5f, 0, 0);
            CreateDecorCylinder(jar, "BaseWhite", new Vector3(0, 0.12f, 0), new Vector3(0.22f, 0.12f, 0.22f), mats.CeramicWhite);
            CreateDecorCylinder(jar, "TopBrown",  new Vector3(0, 0.28f, 0), new Vector3(0.2f, 0.08f, 0.2f),   mats.PicklingJarBrown);
        }

        var matka = CreateGroup("CopperWaterMatka", room);
        matka.transform.position = origin + new Vector3(4.8f, 0.95f, 1.5f);
        CreateDecorCylinder(matka, "Stand", new Vector3(0, 0.06f, 0), new Vector3(0.35f, 0.06f, 0.35f), mats.SteelShiny);
        CreateDecorSphere(matka,   "Pot",   new Vector3(0, 0.32f, 0), new Vector3(0.48f, 0.45f, 0.48f), mats.Copper);
        CreateDecorCylinder(matka, "Tap",   new Vector3(-0.25f, 0.2f, 0), new Vector3(0.04f, 0.04f, 0.08f), mats.BrassAntique);

        var mixie = CreateGroup("SumeetMixerGrinder", room);
        mixie.transform.position = origin + new Vector3(0.5f, 0.96f, 3.45f);
        CreateDecorCylinder(mixie, "BaseUnit", new Vector3(0, 0.15f, 0), new Vector3(0.25f, 0.15f, 0.25f), mats.CeramicWhite);
        CreateDecorCylinder(mixie, "SteelJar",  new Vector3(0, 0.38f, 0), new Vector3(0.18f, 0.12f, 0.18f), mats.SteelShiny);

        var chirava = CreateGroup("CoconutScraper", room);
        chirava.transform.position = origin + new Vector3(4.5f, 0, 3.8f);
        CreateDecorCube(chirava, "Bench", new Vector3(0, 0.1f, 0), new Vector3(0.2f, 0.06f, 0.8f), mats.WoodTeak);
        CreateDecorCylinder(chirava, "Blade", new Vector3(0, 0.16f, 0.38f), new Vector3(0.08f, 0.01f, 0.08f), mats.SteelShiny, new Vector3(45, 0, 0));
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 3: STORE ROOM (PATTAYAM / GODOWN)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildStoreRoom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_StoreRoom", parent);
        Vector3 origin = new Vector3(-12, 0, 10);

        var trunks = CreateGroup("MetalTrunks_Godrej", room);
        trunks.transform.position = origin + new Vector3(-4.5f, 0, -2.0f);
        CreateCube(trunks, "TrunkLarge",  new Vector3(0, 0.35f, 0), new Vector3(1.1f, 0.7f, 1.8f), mats.GodrejGreen);
        CreateCube(trunks, "TrunkMedium", new Vector3(0, 0.95f, 0.1f), new Vector3(0.95f, 0.55f, 1.5f), mats.CastIron);
        CreateDecorCube(trunks, "BrassLatch",  new Vector3(0.56f, 0.35f, 0), new Vector3(0.04f, 0.1f, 0.15f), mats.BrassAntique);

        var sacks = CreateGroup("GunnyGrainSacks", room);
        sacks.transform.position = origin + new Vector3(0, 0, 4.0f);
        CreateCube(sacks, "Sack1", new Vector3(-1.0f, 0.3f, 0), new Vector3(1.1f, 0.6f, 0.8f), mats.PaperBrown, new Vector3(0, 15, 0));
        CreateCube(sacks, "Sack2", new Vector3(0.1f, 0.32f, 0),  new Vector3(1.1f, 0.6f, 0.8f), mats.PaperBrown, new Vector3(0, -10, 0));
        CreateCube(sacks, "Sack3", new Vector3(-0.4f, 0.85f, 0), new Vector3(1.0f, 0.55f, 0.75f), mats.PaperBrown, new Vector3(0, 5, 0));

        var uruli = CreateGroup("LargeBrassUruli", room);
        uruli.transform.position = origin + new Vector3(3.5f, 0, 3.5f);
        CreateDecorCylinder(uruli, "Body", new Vector3(0, 0.35f, 0), new Vector3(1.0f, 0.35f, 1.0f), mats.BrassAntique);
        CreateDecorCylinder(uruli, "Rim",  new Vector3(0, 0.68f, 0), new Vector3(1.08f, 0.05f, 1.08f), mats.BrassAntique);

        var lantern = CreateGroup("HurricaneLantern", room);
        lantern.transform.position = origin + new Vector3(-4.5f, 1.3f, -2.0f);
        CreateDecorCylinder(lantern, "Base",  new Vector3(0, 0.06f, 0), new Vector3(0.18f, 0.06f, 0.18f), mats.CastIron);
        CreateDecorCylinder(lantern, "Glass", new Vector3(0, 0.22f, 0), new Vector3(0.12f, 0.12f, 0.12f), mats.Glass);
        CreateDecorCylinder(lantern, "Top",   new Vector3(0, 0.38f, 0), new Vector3(0.16f, 0.06f, 0.16f), mats.CastIron);

        var bike = CreateGroup("AtlasBicycle", room);
        bike.transform.position = origin + new Vector3(4.8f, 0, -2.5f);
        bike.transform.rotation = Quaternion.Euler(0, 90f, 0);
        CreateDecorCylinder(bike, "WheelFront", new Vector3(0.9f, 0.5f, 0), new Vector3(0.9f, 0.02f, 0.9f), mats.CastIron, new Vector3(90, 0, 0));
        CreateDecorCylinder(bike, "WheelBack",  new Vector3(-0.9f, 0.5f, 0), new Vector3(0.9f, 0.02f, 0.9f), mats.CastIron, new Vector3(90, 0, 0));
        CreateDecorCylinder(bike, "FrameTop",   new Vector3(0, 0.85f, 0), new Vector3(0.04f, 0.04f, 1.6f), mats.CastIron);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 4: MASTER BEDROOM (ROOM 1)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildMasterBedroom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_MasterBedroom", parent);
        Vector3 origin = new Vector3(-12, 0, -10);

        CreateDecorCube(room, "DhurrieRug", origin + new Vector3(0, 0.01f, -1.0f), new Vector3(6.0f, 0.02f, 5.0f), mats.DhurrieRed);

        var bed = CreateGroup("TeakCarvedBed", room);
        bed.transform.position = origin + new Vector3(-1.5f, 0, -1.5f);
        CreateCube(bed, "TeakFrame", new Vector3(0, 0.2f, 0),       new Vector3(2.4f, 0.3f, 2.6f), mats.WoodTeak);
        CreateCube(bed, "Headboard", new Vector3(0, 0.95f, -1.25f), new Vector3(2.5f, 1.2f, 0.15f), mats.WoodTeak);
        CreateCube(bed, "Mattress",  new Vector3(0, 0.45f, 0.05f),  new Vector3(2.2f, 0.35f, 2.4f), mats.CeramicWhite);
        CreateDecorCube(bed, "KanthaQuilt",new Vector3(0, 0.48f, 0.3f),  new Vector3(2.22f, 0.36f, 1.8f), mats.FabricCrimson);
        CreateDecorCube(bed, "PillowL",   new Vector3(-0.6f, 0.68f, -0.85f), new Vector3(0.75f, 0.15f, 0.45f), mats.FabricSaffron);
        CreateDecorCube(bed, "PillowR",   new Vector3(0.6f, 0.68f, -0.85f),  new Vector3(0.75f, 0.15f, 0.45f), mats.FabricSaffron);

        var almirah = CreateGroup("GodrejSteelAlmirah", room);
        almirah.transform.position = origin + new Vector3(-4.8f, 0, 1.5f);
        CreateCube(almirah, "GreenBody", new Vector3(0, 1.25f, 0), new Vector3(1.1f, 2.5f, 3.2f), mats.GodrejGreen);
        CreateDecorCube(almirah, "Mirror",    new Vector3(0.56f, 1.35f, 0), new Vector3(0.02f, 1.8f, 0.8f), mats.Mirror);
        CreateDecorCylinder(almirah, "HandleKey", new Vector3(0.57f, 1.2f, 0.5f), new Vector3(0.05f, 0.08f, 0.05f), mats.BrassAntique, new Vector3(0, 0, 90));

        var vanity = CreateGroup("DressingTable_90s", room);
        vanity.transform.position = origin + new Vector3(2.5f, 0, 3.5f);
        CreateCube(vanity, "Table",  new Vector3(0, 0.42f, 0), new Vector3(1.6f, 0.1f, 0.65f), mats.WoodTeak);
        CreateDecorCylinder(vanity, "L1", new Vector3(-0.7f, 0.2f, -0.25f), new Vector3(0.05f, 0.2f, 0.05f), mats.WoodTeak);
        CreateDecorCylinder(vanity, "L2", new Vector3(0.7f, 0.2f, -0.25f),  new Vector3(0.05f, 0.2f, 0.05f), mats.WoodTeak);
        CreateDecorCube(vanity, "Mirror", new Vector3(0, 1.15f, 0.28f), new Vector3(1.2f, 1.1f, 0.05f), mats.Mirror);
        CreateDecorCylinder(vanity, "BangleStand", new Vector3(-0.5f, 0.65f, 0), new Vector3(0.04f, 0.18f, 0.04f), mats.BrassAntique);
        CreateDecorCylinder(vanity, "Bangles",     new Vector3(-0.5f, 0.62f, 0), new Vector3(0.16f, 0.12f, 0.16f), mats.FabricPeacock);
        CreateDecorCube(vanity, "BindiBox",        new Vector3(0.4f, 0.48f, 0),  new Vector3(0.18f, 0.03f, 0.18f), mats.FabricCrimson);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 5: GUEST BEDROOM (ROOM 2)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildGuestBedroom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_GuestBedroom", parent);
        Vector3 origin = new Vector3(12, 0, -10);

        CreateDecorCube(room, "DhurrieRug", origin + new Vector3(0, 0.01f, 0), new Vector3(5.5f, 0.02f, 4.5f), mats.DhurrieBeige);

        var bed = CreateGroup("CaneQueenBed", room);
        bed.transform.position = origin + new Vector3(1.5f, 0, -1.5f);
        CreateCube(bed, "TeakFrame", new Vector3(0, 0.2f, 0),      new Vector3(1.9f, 0.3f, 2.3f), mats.WoodTeak);
        CreateCube(bed, "CaneHead",  new Vector3(0, 0.8f, -1.1f),  new Vector3(2.0f, 0.9f, 0.12f), mats.CaneWeave);
        CreateCube(bed, "Mattress",  new Vector3(0, 0.45f, 0.05f), new Vector3(1.75f, 0.32f, 2.1f), mats.CeramicWhite);
        CreateDecorCube(bed, "Blanket",   new Vector3(0, 0.48f, 0.2f),  new Vector3(1.77f, 0.33f, 1.6f), mats.FabricPeacock);

        var suitcase = CreateGroup("VintageSuitcase", room);
        suitcase.transform.position = origin + new Vector3(-3.0f, 0, 3.2f);
        CreateCube(suitcase, "Bench", new Vector3(0, 0.22f, 0), new Vector3(1.4f, 0.08f, 0.65f), mats.WoodTeak);
        CreateDecorCube(suitcase, "LeatherSuitcase", new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.35f, 0.5f), mats.LeatherBrown);
        CreateDecorCube(suitcase, "BrassLatch",      new Vector3(0.42f, 0.45f, 0), new Vector3(0.02f, 0.08f, 0.12f), mats.BrassAntique);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 6: KIDS BEDROOM (ROOM 3)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildKidsBedroom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_KidsBedroom", parent);
        Vector3 origin = new Vector3(12, 0, 0);

        var bed1 = CreateGroup("TwinBed1", room);
        bed1.transform.position = origin + new Vector3(1.8f, 0, -2.8f);
        CreateCube(bed1, "Frame",    new Vector3(0, 0.18f, 0),     new Vector3(1.3f, 0.28f, 2.1f), mats.WoodTeak);
        CreateCube(bed1, "Mattress", new Vector3(0, 0.4f, 0),      new Vector3(1.2f, 0.28f, 2.0f), mats.CeramicWhite);
        CreateDecorCube(bed1, "Quilt",    new Vector3(0, 0.43f, 0.15f), new Vector3(1.22f, 0.29f, 1.6f), mats.FabricSaffron);

        var bed2 = CreateGroup("TwinBed2", room);
        bed2.transform.position = origin + new Vector3(4.2f, 0, -2.8f);
        CreateCube(bed2, "Frame",    new Vector3(0, 0.18f, 0),     new Vector3(1.3f, 0.28f, 2.1f), mats.WoodTeak);
        CreateCube(bed2, "Mattress", new Vector3(0, 0.4f, 0),      new Vector3(1.2f, 0.28f, 2.0f), mats.CeramicWhite);
        CreateDecorCube(bed2, "Quilt",    new Vector3(0, 0.43f, 0.15f), new Vector3(1.22f, 0.29f, 1.6f), mats.FabricPeacock);

        var carrom = CreateGroup("CarromBoard", room);
        carrom.transform.position = origin + new Vector3(-2.5f, 0, -2.2f);
        CreateCube(carrom, "Stand",  new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.5f, 0.8f), mats.WoodTeak);
        CreateCube(carrom, "Frame",  new Vector3(0, 0.52f, 0), new Vector3(1.2f, 0.08f, 1.2f), mats.WoodTeak);
        CreateDecorCube(carrom, "PlywoodPlayground", new Vector3(0, 0.56f, 0), new Vector3(1.05f, 0.02f, 1.05f), mats.WoodLight);
        CreateDecorCylinder(carrom, "Striker", new Vector3(0.2f, 0.58f, -0.2f), new Vector3(0.08f, 0.015f, 0.08f), mats.CeramicWhite);
        CreateDecorCylinder(carrom, "QueenRed", new Vector3(0, 0.58f, 0),        new Vector3(0.06f, 0.015f, 0.06f), mats.FabricCrimson);
        CreateDecorCylinder(carrom, "CoinBlack",new Vector3(-0.1f, 0.58f, 0.1f), new Vector3(0.06f, 0.015f, 0.06f), mats.CastIron);

        var studyDesk = CreateGroup("KidsStudyDesk", room);
        studyDesk.transform.position = origin + new Vector3(3.2f, 0, 3.2f);
        CreateCube(studyDesk, "Top", new Vector3(0, 0.72f, 0), new Vector3(1.6f, 0.06f, 0.8f), mats.WoodTeak);
        for (int b = 0; b < 4; b++)
        {
            var book = CreateGroup($"Notebook_{b}", studyDesk);
            book.transform.position = studyDesk.transform.position + new Vector3(-0.4f, 0.76f + b * 0.04f, 0);
            CreateDecorCube(book, "BrownCover", new Vector3(0, 0, 0), new Vector3(0.35f, 0.03f, 0.48f), mats.PaperBrown);
            CreateDecorCube(book, "NameSlip",   new Vector3(0, 0.02f, 0.1f), new Vector3(0.15f, 0.005f, 0.1f), mats.CeramicWhite);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 7: STUDY & DETECTIVE OFFICE (ROOM 4)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildStudyOffice(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_StudyOffice", parent);
        Vector3 origin = new Vector3(-12, 0, 0);

        var desk = CreateGroup("ExecutiveTeakDesk", room);
        desk.transform.position = origin + new Vector3(-1.0f, 0, -1.0f);
        CreateCube(desk, "MainTop",   new Vector3(0, 0.76f, 0), new Vector3(2.2f, 0.08f, 1.1f), mats.WoodTeak);
        CreateCube(desk, "PedestalL", new Vector3(-0.85f, 0.36f, 0), new Vector3(0.45f, 0.72f, 0.95f), mats.WoodTeak);
        CreateCube(desk, "PedestalR", new Vector3(0.85f, 0.36f, 0),  new Vector3(0.45f, 0.72f, 0.95f), mats.WoodTeak);
        CreateDecorCube(desk, "FeltDeskPad", new Vector3(0, 0.81f, 0.05f), new Vector3(0.8f, 0.01f, 0.5f), mats.FabricPeacock);

        var phone = CreateGroup("BSNL_Telephone", room);
        phone.transform.position = origin + new Vector3(-1.6f, 0.82f, -0.8f);
        CreateDecorCube(phone, "BaseBeige", new Vector3(0, 0.04f, 0), new Vector3(0.28f, 0.08f, 0.25f), mats.FabricBeige);
        CreateDecorCube(phone, "Handset",   new Vector3(0, 0.1f, 0),  new Vector3(0.32f, 0.05f, 0.1f), mats.FabricBeige, new Vector3(0, 15, 0));

        for (int f = 0; f < 3; f++)
        {
            var fileObj = CreateGroup($"SarkariFile_{f}", room);
            fileObj.transform.position = origin + new Vector3(-0.6f, 0.82f + f * 0.03f, -0.8f);
            CreateDecorCube(fileObj, "Folder", new Vector3(0, 0, 0), new Vector3(0.35f, 0.025f, 0.48f), mats.PaperBrown);
            CreateDecorCube(fileObj, "TagString", new Vector3(0, 0.015f, 0), new Vector3(0.38f, 0.01f, 0.02f), mats.FabricCrimson);
        }

        CreateDecorCylinder(desk, "DeskLamp", new Vector3(-0.75f, 1.0f, -0.25f), new Vector3(0.18f, 0.2f, 0.18f), mats.BrassAntique);
        CreateDecorCylinder(desk, "MagGlass", new Vector3(0.1f, 0.82f, -0.2f),   new Vector3(0.12f, 0.02f, 0.12f), mats.BrassAntique);

        var chair = CreateGroup("TeakOfficeChair", room);
        chair.transform.position = origin + new Vector3(-1.0f, 0, -2.1f);
        CreateCube(chair, "Seat",     new Vector3(0, 0.45f, 0), new Vector3(0.65f, 0.15f, 0.65f), mats.LeatherBrown);
        CreateCube(chair, "Backrest", new Vector3(0, 0.95f, -0.28f), new Vector3(0.65f, 0.85f, 0.12f), mats.LeatherBrown);

        for (int b = 0; b < 3; b++)
        {
            float zPos = -3.0f + b * 2.8f;
            var bookcase = CreateGroup($"Bookcase_{b}", room);
            bookcase.transform.position = origin + new Vector3(-4.8f, 0, zPos);
            CreateCube(bookcase, "TeakFrame", new Vector3(0, 1.35f, 0), new Vector3(1.0f, 2.7f, 2.5f), mats.WoodTeak);
            for (int s = 0; s < 4; s++)
            {
                float sY = 0.4f + s * 0.6f;
                CreateCube(bookcase, $"Shelf_{s}", new Vector3(0, sY, 0), new Vector3(0.9f, 0.04f, 2.4f), mats.WoodTeak);
                for (int bk = 0; bk < 8; bk++)
                {
                    Material bkMat = (bk % 4 == 0) ? mats.BookRed : (bk % 4 == 1) ? mats.BookBlue : (bk % 4 == 2) ? mats.BookGreen : mats.BookGold;
                    CreateDecorCube(bookcase, $"Bk_{s}_{bk}", new Vector3(0.1f, sY + 0.18f, -0.9f + bk * 0.24f), new Vector3(0.65f, 0.32f, 0.06f), bkMat);
                }
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 8: LIBRARY & MUSIC LOUNGE (ROOM 5)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildLibraryLounge(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_LibraryLounge", parent);
        Vector3 origin = new Vector3(0, 0, 10);

        CreateDecorCube(room, "DhurrieRug", origin + new Vector3(0, 0.01f, 0), new Vector3(6.5f, 0.02f, 5.5f), mats.DhurrieRed);

        var audioDeck = CreateGroup("TransistorRadio_Philips", room);
        audioDeck.transform.position = origin + new Vector3(-1.5f, 0.48f, -0.2f);
        CreateDecorCube(audioDeck, "RadioBody",  new Vector3(0, 0.12f, 0), new Vector3(0.55f, 0.24f, 0.25f), mats.WoodRosewood);
        CreateDecorCylinder(audioDeck, "TuningDial", new Vector3(-0.15f, 0.15f, -0.13f), new Vector3(0.08f, 0.02f, 0.08f), mats.BrassAntique, new Vector3(90, 0, 0));
        CreateDecorCylinder(audioDeck, "Antenna",    new Vector3(0.22f, 0.35f, 0), new Vector3(0.02f, 0.25f, 0.02f), mats.Chrome);
        for (int c = 0; c < 3; c++)
        {
            CreateDecorCube(audioDeck, $"CassetteTape_{c}", new Vector3(0.4f, 0.02f + c * 0.025f, 0), new Vector3(0.18f, 0.02f, 0.28f), (c % 2 == 0) ? mats.BookRed : mats.BookBlue);
        }

        var nataraja = CreateGroup("BrassNatarajaStatue", room);
        nataraja.transform.position = origin + new Vector3(0, 1.85f, 4.25f);
        CreateDecorCylinder(nataraja, "Base", new Vector3(0, 0.04f, 0), new Vector3(0.35f, 0.04f, 0.25f), mats.BrassAntique);
        CreateDecorCylinder(nataraja, "Ring", new Vector3(0, 0.35f, 0), new Vector3(0.45f, 0.04f, 0.45f), mats.BrassAntique, new Vector3(90, 0, 0));
        CreateDecorSphere(nataraja,   "Idol", new Vector3(0, 0.35f, 0), new Vector3(0.22f, 0.35f, 0.15f), mats.BrassAntique);

        var fireplace = CreateGroup("FireplaceMantle", room);
        fireplace.transform.position = origin + new Vector3(0, 0, 4.3f);
        CreateCube(fireplace, "Surround", new Vector3(0, 0.9f, 0), new Vector3(2.4f, 1.8f, 0.5f), mats.Marble);
        CreateCube(fireplace, "Hearth",   new Vector3(0, 0.45f, 0.05f), new Vector3(1.4f, 0.9f, 0.4f), mats.CastIron);
        CreateCube(fireplace, "MantelTop",new Vector3(0, 1.83f, -0.05f), new Vector3(2.7f, 0.08f, 0.65f), mats.WoodTeak);

        var bcWest = CreateGroup("LibraryBooks_West", room);
        bcWest.transform.position = origin + new Vector3(-4.8f, 0, 0);
        CreateCube(bcWest, "Frame", new Vector3(0, 1.4f, 0), new Vector3(1.1f, 2.8f, 4.5f), mats.WoodTeak);

        var bcEast = CreateGroup("LibraryBooks_East", room);
        bcEast.transform.position = origin + new Vector3(4.8f, 0, 0);
        CreateCube(bcEast, "Frame", new Vector3(0, 1.4f, 0), new Vector3(1.1f, 2.8f, 4.5f), mats.WoodTeak);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 9: DINING ROOM (ROOM 6)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildDiningRoom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_DiningRoom", parent);
        Vector3 origin = new Vector3(0, 0, -10);

        CreateDecorCube(room, "DhurrieRug", origin + new Vector3(0, 0.01f, 0), new Vector3(6.5f, 0.02f, 5.0f), mats.DhurrieBeige);

        var table = CreateGroup("TeakDiningTable", room);
        table.transform.position = origin + new Vector3(0, 0, 0);
        CreateCube(table, "Top",  new Vector3(0, 0.76f, 0), new Vector3(2.4f, 0.08f, 4.2f), mats.WoodTeak);
        CreateDecorCylinder(table, "L1", new Vector3(-1.0f, 0.36f, -1.9f), new Vector3(0.12f, 0.36f, 0.12f), mats.WoodTeak);
        CreateDecorCylinder(table, "L2", new Vector3(1.0f, 0.36f, -1.9f),  new Vector3(0.12f, 0.36f, 0.12f), mats.WoodTeak);
        CreateDecorCylinder(table, "L3", new Vector3(-1.0f, 0.36f, 1.9f),  new Vector3(0.12f, 0.36f, 0.12f), mats.WoodTeak);
        CreateDecorCylinder(table, "L4", new Vector3(1.0f, 0.36f, 1.9f),   new Vector3(0.12f, 0.36f, 0.12f), mats.WoodTeak);

        for (int i = 0; i < 3; i++)
        {
            float zP = -1.2f + i * 1.2f;

            var thaliW = CreateGroup($"ThaliSet_W_{i}", table);
            thaliW.transform.position = table.transform.position + new Vector3(-0.7f, 0.81f, zP);
            CreateDecorCylinder(thaliW, "Plate", new Vector3(0, 0, 0), new Vector3(0.42f, 0.02f, 0.42f), mats.SteelShiny);
            CreateDecorCylinder(thaliW, "Glass", new Vector3(0.28f, 0.08f, 0.15f), new Vector3(0.08f, 0.08f, 0.08f), mats.SteelShiny);

            var thaliE = CreateGroup($"ThaliSet_E_{i}", table);
            thaliE.transform.position = table.transform.position + new Vector3(0.7f, 0.81f, zP);
            CreateDecorCylinder(thaliE, "Plate", new Vector3(0, 0, 0), new Vector3(0.42f, 0.02f, 0.42f), mats.SteelShiny);
            CreateDecorCylinder(thaliE, "Glass", new Vector3(-0.28f, 0.08f, 0.15f), new Vector3(0.08f, 0.08f, 0.08f), mats.SteelShiny);

            var chW = CreateGroup($"Chair_W_{i}", table);
            chW.transform.position = table.transform.position + new Vector3(-1.5f, 0, zP);
            CreateCube(chW, "Seat", new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.06f, 0.5f), mats.FabricCrimson);
            CreateDecorCube(chW, "CaneBack", new Vector3(-0.22f, 0.85f, 0), new Vector3(0.06f, 0.75f, 0.5f), mats.CaneWeave);

            var chE = CreateGroup($"Chair_E_{i}", table);
            chE.transform.position = table.transform.position + new Vector3(1.5f, 0, zP);
            CreateCube(chE, "Seat", new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.06f, 0.5f), mats.FabricCrimson);
            CreateDecorCube(chE, "CaneBack", new Vector3(0.22f, 0.85f, 0), new Vector3(0.06f, 0.75f, 0.5f), mats.CaneWeave);
        }

        CreateDecorCylinder(table, "CasseroleHotBox", new Vector3(0, 0.86f, -0.3f), new Vector3(0.38f, 0.08f, 0.38f), mats.CeramicWhite);
        CreateDecorCylinder(table, "BrassWaterJug",    new Vector3(0, 0.90f, 0.4f),  new Vector3(0.22f, 0.14f, 0.22f), mats.BrassAntique);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROOM 10: BATHROOM (ROOM 7)
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildBathroom(Transform parent, HouseMaterials mats)
    {
        var room = CreateGroup("Zone_Bathroom", parent);
        Vector3 origin = new Vector3(0, 0, 19);

        var bucket = CreateGroup("RedPlasticBucket", room);
        bucket.transform.position = origin + new Vector3(-3.0f, 0, -1.5f);
        CreateDecorCylinder(bucket, "BucketBody", new Vector3(0, 0.25f, 0), new Vector3(0.52f, 0.25f, 0.52f), mats.PlasticBucketRed);
        CreateDecorCylinder(bucket, "PlasticMug", new Vector3(0.45f, 0.1f, 0.1f), new Vector3(0.16f, 0.09f, 0.16f), mats.PlasticBucketRed);

        var geyser = CreateGroup("BrassWaterBoiler", room);
        geyser.transform.position = origin + new Vector3(-3.8f, 2.2f, -1.5f);
        CreateDecorCylinder(geyser, "BoilerTank", new Vector3(0, 0, 0), new Vector3(0.45f, 0.45f, 0.45f), mats.Copper);
        CreateDecorCylinder(geyser, "BrassPipe",  new Vector3(0, -0.5f, 0), new Vector3(0.06f, 0.25f, 0.06f), mats.BrassAntique);

        var tub = CreateGroup("Bathtub", room);
        tub.transform.position = origin + new Vector3(-3.8f, 0, 1.2f);
        CreateCube(tub, "TubOuter", new Vector3(0, 0.35f, 0), new Vector3(1.6f, 0.7f, 2.4f), mats.CeramicWhite);
        CreateDecorCylinder(tub, "BrassFaucet", new Vector3(0, 0.8f, 1.0f), new Vector3(0.06f, 0.15f, 0.06f), mats.BrassAntique);

        var vanity = CreateGroup("BathroomSink", room);
        vanity.transform.position = origin + new Vector3(0, 0, 3.2f);
        CreateDecorCylinder(vanity, "Pedestal", new Vector3(0, 0.42f, 0), new Vector3(0.22f, 0.42f, 0.22f), mats.CeramicWhite);
        CreateDecorCylinder(vanity, "Basin",    new Vector3(0, 0.88f, 0), new Vector3(0.65f, 0.08f, 0.65f), mats.CeramicWhite);
        CreateDecorCylinder(vanity, "BrassTap", new Vector3(0, 0.98f, 0.22f), new Vector3(0.04f, 0.08f, 0.04f), mats.BrassAntique);
        CreateDecorCube(vanity, "Mirror",       new Vector3(0, 1.7f, 0.35f), new Vector3(1.4f, 1.0f, 0.04f), mats.Mirror);

        var toilet = CreateGroup("ToiletUnit", room);
        toilet.transform.position = origin + new Vector3(3.8f, 0, -2.0f);
        CreateCube(toilet, "Bowl", new Vector3(0, 0.22f, 0), new Vector3(0.55f, 0.44f, 0.75f), mats.CeramicWhite);
        CreateCube(toilet, "Tank", new Vector3(0, 0.55f, -0.3f), new Vector3(0.58f, 0.65f, 0.3f), mats.CeramicWhite);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PLAYER & CAMERA SETUP (OPTIMIZED MOVEMENT & VISUAL CLARITY)
    // ─────────────────────────────────────────────────────────────────────────

    private static void SetupPlayerAndCamera(Transform parent)
    {
        var existingMainCam = GameObject.Find("Main Camera");
        if (existingMainCam != null)
            Object.DestroyImmediate(existingMainCam);

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (cam != null)
                Object.DestroyImmediate(cam.gameObject);
        }

        var player = new GameObject("Player_FirstPerson");
        player.transform.SetParent(parent, false);
        player.transform.position = new Vector3(0, 1.0f, -2.0f);

        // Optimized CharacterController Volume for Smooth Navigation
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.25f; // Compact 0.25f radius prevents snagging on doors/walls
        cc.stepOffset = 0.45f; // Step smoothly over thresholds
        cc.slopeLimit = 60f;
        cc.center = new Vector3(0, 0.9f, 0);

        var fpc = player.AddComponent<FirstPersonController>();
        fpc.walkingSpeed = 6.0f;
        fpc.lookSpeed = 1.8f;

        var headCamObj = new GameObject("PlayerCamera");
        headCamObj.transform.SetParent(player.transform, false);
        headCamObj.transform.localPosition = new Vector3(0, 0.8f, 0);
        headCamObj.transform.localRotation = Quaternion.identity;
        headCamObj.tag = "MainCamera";

        var headCam = headCamObj.AddComponent<Camera>();
        headCam.clearFlags = CameraClearFlags.Skybox;
        headCam.fieldOfView = 70f;
        headCam.nearClipPlane = 0.05f;
        headCam.depth = 0;
        headCam.allowHDR = true;
        headCam.allowMSAA = true;
        headCamObj.AddComponent<AudioListener>();

        // High Visual Clarity URP Camera Configuration
        var camData = headCamObj.AddComponent<UniversalAdditionalCameraData>();
        camData.renderShadows = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;

        headCamObj.SetActive(true);

        Debug.Log("[PrototypeHouse] PlayerCamera configured with SMAA & 0.25f CharacterController radius at: " + headCamObj.transform.position);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HELPER PRIMITIVE BUILDERS WITH PROBUILDER CONVERSION
    // ─────────────────────────────────────────────────────────────────────────

    private static GameObject CreateGroup(string name, Transform parent)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }
    private static GameObject CreateGroup(string name, GameObject parent)
        => CreateGroup(name, parent != null ? parent.transform : null);

    // SOLID STRUCTURAL PRIMITIVES (Colliders active + ProBuilder enabled)
    private static GameObject CreateCube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = rot;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        ConvertToProBuilder(go);
        return go;
    }
    private static GameObject CreateCube(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateCube(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    private static GameObject CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = rot;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        ConvertToProBuilder(go);
        return go;
    }
    private static GameObject CreateCylinder(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateCylinder(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    private static GameObject CreateSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = rot;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        ConvertToProBuilder(go);
        return go;
    }
    private static GameObject CreateSphere(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateSphere(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    // DECORATIVE DETAIL PRIMITIVES (Colliders stripped to prevent player blocking + ProBuilder enabled)
    private static GameObject CreateDecorCube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = CreateCube(parent, name, pos, scale, mat, rot);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return go;
    }
    private static GameObject CreateDecorCube(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateDecorCube(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    private static GameObject CreateDecorCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = CreateCylinder(parent, name, pos, scale, mat, rot);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return go;
    }
    private static GameObject CreateDecorCylinder(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateDecorCylinder(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    private static GameObject CreateDecorSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
    {
        var go = CreateSphere(parent, name, pos, scale, mat, rot);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return go;
    }
    private static GameObject CreateDecorSphere(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 rot = default)
        => CreateDecorSphere(parent != null ? parent.transform : null, name, pos, scale, mat, rot);

    private static void CreateFloor(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat)
        => CreateFloor(parent != null ? parent.transform : null, name, pos, size, mat);

    private static void CreateWallSegment(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat)
        => CreateWallSegment(parent != null ? parent.transform : null, name, pos, size, mat);

    private static void CreateWallWithDoorway(GameObject parent, string name, Vector3 centerPos, float length, float height, float thickness, bool isHorizontal, float doorOffset, Material wallMat, Material frameMat)
        => CreateWallWithDoorway(parent != null ? parent.transform : null, name, centerPos, length, height, thickness, isHorizontal, doorOffset, wallMat, frameMat);

    private static void AddRoomLight(GameObject parent, string name, Vector3 pos, Color color, float intensity, float range)
        => AddRoomLight(parent != null ? parent.transform : null, name, pos, color, intensity, range);
}
#endif
