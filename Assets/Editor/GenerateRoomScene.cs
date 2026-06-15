#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// This script triggers automatically after Unity recompiles and the Editor gains focus.
// It creates the room scene with all 12 traditional Kerala objects as procedural 3D assets.
[InitializeOnLoad]
public static class RoomSceneAutoBuilder
{
    private const string DONE_KEY = "RoomSceneAutoBuilder_Done_v4";

    static RoomSceneAutoBuilder()
    {
        if (!SessionState.GetBool(DONE_KEY, false))
        {
            EditorApplication.delayCall += BuildRoomScene;
        }
    }

    [MenuItem("Detective/Generate Room Scene (Manual)")]
    public static void BuildRoomSceneManual() => BuildRoomScene();

    private static void BuildRoomScene()
    {
        // Guard: only run once per editor session
        if (SessionState.GetBool(DONE_KEY, false)) return;
        SessionState.SetBool(DONE_KEY, true);

        Debug.Log("[RoomBuilder] Starting room scene generation...");

        // Make sure Assets/Models directory exists
        string modelsPath = Path.Combine(Application.dataPath, "Models");
        if (!Directory.Exists(modelsPath))
            Directory.CreateDirectory(modelsPath);

        // Save currently open scene first
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[RoomBuilder] User cancelled saving. Aborting.");
            return;
        }

        // Create fresh scene
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // ── Materials ─────────────────────────────────────────────────────────
        var wood    = Mat(new Color32(97,  62,  38, 255), 0.05f, 0.3f,  "RM_Wood");
        var brass   = Mat(new Color32(218,184, 78, 255), 0.85f, 0.65f, "RM_Brass");
        var clay    = Mat(new Color32(184, 97,  62, 255), 0.00f, 0.1f,  "RM_Clay");
        var glass   = Mat(new Color(0.70f,0.85f,0.90f,0.35f), 0.1f, 0.9f, "RM_Glass");
        var chrome  = Mat(new Color32(218,218,220,255), 0.95f, 0.85f, "RM_Chrome");
        var dark    = Mat(new Color32( 46, 51,  56,255), 0.60f, 0.4f,  "RM_DarkMetal");
        var stone   = Mat(new Color32( 72, 72,  72,255), 0.00f, 0.1f,  "RM_Stone");
        var ceramic = Mat(new Color32(243,243,238,255), 0.00f, 0.85f, "RM_Ceramic");
        var cane    = Mat(new Color32(218,194,140,255), 0.00f, 0.2f,  "RM_Cane");
        var steel   = Mat(new Color32(191,194,196,255), 0.80f, 0.7f,  "RM_Steel");
        var redPlastic = Mat(new Color32(204, 26, 26,255), 0.00f, 0.5f, "RM_RedPlastic");
        var emissive = Mat(new Color32(255,243,153,255), 0.00f, 0.5f,  "RM_Glow");
        SetEmission(emissive, new Color(1f, 0.95f, 0.55f) * 2f);

        // ── Root container ────────────────────────────────────────────────────
        var root = new GameObject("TraditionalRoomLayout");

        // ── Room shell ────────────────────────────────────────────────────────
        var floorMat = Mat(new Color32(61, 54, 46, 255), 0f, 0.1f, "RM_Floor");
        var wallMat  = Mat(new Color32(217,212,200,255), 0f, 0.05f,"RM_Wall");

        Prim(root.transform, PrimitiveType.Cube, "Floor",     new Vector3(0,-0.05f,0),  new Vector3(12,0.1f,12), floorMat);
        Prim(root.transform, PrimitiveType.Cube, "WallBack",  new Vector3(0, 2.5f, 6),  new Vector3(12, 5, 0.2f), wallMat);
        Prim(root.transform, PrimitiveType.Cube, "WallLeft",  new Vector3(-6,2.5f, 0),  new Vector3(0.2f,5,12), wallMat);
        Prim(root.transform, PrimitiveType.Cube, "WallRight", new Vector3( 6,2.5f, 0),  new Vector3(0.2f,5,12), wallMat);
        Prim(root.transform, PrimitiveType.Cube, "Ceiling",   new Vector3( 0, 5f,  0),  new Vector3(12,0.1f,12), wallMat);

        // ── Lighting ──────────────────────────────────────────────────────────
        // Remove default directional light, add a warm point light for ambiance
        var defLight = GameObject.Find("Directional Light");
        if (defLight) Object.DestroyImmediate(defLight);

        var lightGo = new GameObject("RoomLight");
        lightGo.transform.SetParent(root.transform);
        lightGo.transform.position = new Vector3(0, 3.8f, 1f);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1f, 0.92f, 0.75f);
        lt.intensity = 2.5f;
        lt.range = 12f;

        // ── 1. Mannenna Vilakk (Kerosene Lamp) ───────────────────────────────
        var vilakk = Obj(root.transform, "MannennaVilakk", new Vector3(-2f, 0, 3.5f));
        Cyl(vilakk, "Base",      new Vector3(0,0.03f,0),  new Vector3(0.28f,0.06f,0.28f), brass);
        Cyl(vilakk, "OilFont",   new Vector3(0,0.13f,0),  new Vector3(0.14f,0.14f,0.14f), brass);
        Revolved(vilakk, "Chimney", new Vector3(0,0.20f,0), new[]{ V2(0,0),V2(0.08f,0),V2(0.12f,0.08f),V2(0.12f,0.22f),V2(0.05f,0.38f),V2(0.06f,0.46f) }, 16, glass);
        Cyl(vilakk, "RimTop",    new Vector3(0,0.67f,0),  new Vector3(0.13f,0.018f,0.13f), dark);
        Cyl(vilakk, "SidePost",  new Vector3(0,0.35f,0.13f), new Vector3(0.013f,0.30f,0.013f), dark);

        // ── 2. Petrolmax (Pressure Lantern) ───────────────────────────────────
        var pmax = Obj(root.transform, "Petrolmax", new Vector3(2f, 0.46f, 3.5f));   // will sit on trunk
        Cyl(pmax, "Tank",   new Vector3(0,0.07f,0),  new Vector3(0.38f,0.14f,0.38f), brass);
        foreach (var off in new[]{new Vector3(.12f,0,.12f),new Vector3(-.12f,0,.12f),new Vector3(.12f,0,-.12f),new Vector3(-.12f,0,-.12f)})
            Cyl(pmax, "Post", off + new Vector3(0,0.26f,0), new Vector3(0.013f,0.26f,0.013f), chrome);
        Cyl(pmax, "GlassBody", new Vector3(0,0.27f,0), new Vector3(0.22f,0.22f,0.22f), glass);
        Cyl(pmax, "Mantle",    new Vector3(0,0.27f,0), new Vector3(0.07f,0.18f,0.07f), emissive);
        Cyl(pmax, "TopRing",   new Vector3(0,0.40f,0), new Vector3(0.36f,0.04f,0.36f), dark);
        Sphere(pmax,"DomeCap", new Vector3(0,0.45f,0), new Vector3(0.15f,0.11f,0.15f), dark);
        Prim(pmax, PrimitiveType.Cube,"Pump", new Vector3(0.22f,0.06f,0), new Vector3(0.04f,0.12f,0.04f), chrome);

        // ── 3. Transistor Radio (Sony / Keltron style) ───────────────────────
        var radio = Obj(root.transform, "TransistorRadio", new Vector3(-0.5f, 0.8f, 3.5f));
        Prim(radio, PrimitiveType.Cube,"Body",    new Vector3(0,0.18f,0),        new Vector3(0.58f,0.36f,0.20f), wood);
        Prim(radio, PrimitiveType.Cube,"Grill",   new Vector3(-0.11f,0.18f,.101f), new Vector3(0.28f,0.30f,0.015f), dark);
        Prim(radio, PrimitiveType.Cube,"Dial",    new Vector3( 0.16f,0.18f,.101f), new Vector3(0.19f,0.30f,0.015f), ceramic);
        Cyl(radio, "Knob1",  new Vector3(0.12f,0.27f,0.115f), new Vector3(0.038f,0.018f,0.038f), chrome, new Vector3(90,0,0));
        Cyl(radio, "Knob2",  new Vector3(0.20f,0.27f,0.115f), new Vector3(0.038f,0.018f,0.038f), chrome, new Vector3(90,0,0));
        Cyl(radio, "Antenna",new Vector3(-0.26f,0.48f,-0.06f),new Vector3(0.012f,0.34f,0.012f), chrome, new Vector3(-18,0,0));

        // ── 4. Drawer Mesha (Writing Desk) ────────────────────────────────────
        var desk = Obj(root.transform, "DrawerMesha", new Vector3(0f, 0f, 3.8f));
        Prim(desk, PrimitiveType.Cube,"Top",   new Vector3(0,0.76f,0),          new Vector3(1.55f,0.07f,0.78f), wood);
        foreach (var lp in new[]{new Vector3(-.70f,.36f,-.30f),new Vector3(.70f,.36f,-.30f),new Vector3(-.70f,.36f,.30f),new Vector3(.70f,.36f,.30f)})
            Cyl(desk,"Leg",lp,new Vector3(0.075f,0.72f,0.075f),wood);
        Prim(desk, PrimitiveType.Cube,"Drawers",new Vector3(0.40f,0.43f,0f),    new Vector3(0.48f,0.46f,0.70f), wood);
        Prim(desk, PrimitiveType.Cube,"DwFront1",new Vector3(0.40f,0.57f,.352f),new Vector3(0.44f,0.15f,0.018f), dark);
        Prim(desk, PrimitiveType.Cube,"DwFront2",new Vector3(0.40f,0.31f,.352f),new Vector3(0.44f,0.15f,0.018f), dark);
        Sphere(desk,"Knob1",new Vector3(0.40f,0.57f,.370f),new Vector3(0.035f,0.035f,0.035f),brass);
        Sphere(desk,"Knob2",new Vector3(0.40f,0.31f,.370f),new Vector3(0.035f,0.035f,0.035f),brass);

        // ── 5. Weaved Chair (Wood frame + Cane seat + Steel legs) ─────────────
        var chair = Obj(root.transform, "WeavedChair", new Vector3(0f, 0f, 1.8f));
        // seat frame
        Prim(chair,PrimitiveType.Cube,"SeatL",new Vector3(-.21f,.45f,0),new Vector3(.055f,.055f,.46f),wood);
        Prim(chair,PrimitiveType.Cube,"SeatR",new Vector3( .21f,.45f,0),new Vector3(.055f,.055f,.46f),wood);
        Prim(chair,PrimitiveType.Cube,"SeatF",new Vector3(0,.45f,-.21f),new Vector3(.46f,.055f,.055f),wood);
        Prim(chair,PrimitiveType.Cube,"SeatB",new Vector3(0,.45f, .21f),new Vector3(.46f,.055f,.055f),wood);
        Prim(chair,PrimitiveType.Cube,"SeatWeave",new Vector3(0,.47f,0),new Vector3(.40f,.015f,.40f),cane);
        // steel legs (angled)
        foreach (var (p,r) in new[]{(new Vector3(-.20f,.22f,-.20f),new Vector3(4f,0,4f)),(new Vector3(.20f,.22f,-.20f),new Vector3(4f,0,-4f)),(new Vector3(-.20f,.22f,.20f),new Vector3(-7f,0,4f)),(new Vector3(.20f,.22f,.20f),new Vector3(-7f,0,-4f))})
            Cyl(chair,"Leg",p,new Vector3(0.028f,0.44f,0.028f),steel,r);
        // backrest
        Cyl(chair,"BPostL",new Vector3(-.20f,.70f,.20f),new Vector3(0.032f,0.44f,0.032f),steel);
        Cyl(chair,"BPostR",new Vector3( .20f,.70f,.20f),new Vector3(0.032f,0.44f,0.032f),steel);
        Prim(chair,PrimitiveType.Cube,"BackPanel",new Vector3(0,.73f,.21f),new Vector3(.40f,.28f,.028f),wood);
        Prim(chair,PrimitiveType.Cube,"BackWeave",new Vector3(0,.73f,.212f),new Vector3(.34f,.22f,.03f),cane);

        // ── 6. Trunk (Metal storage box) ──────────────────────────────────────
        var trunk = Obj(root.transform, "Trunk", new Vector3(2f, 0f, 3f));
        Prim(trunk,PrimitiveType.Cube,"Body",   new Vector3(0,.22f,0),       new Vector3(0.88f,.44f,.50f),dark);
        Prim(trunk,PrimitiveType.Cube,"LidRim", new Vector3(0,.46f,0),       new Vector3(0.90f,.04f,.52f),dark);
        Prim(trunk,PrimitiveType.Cube,"Latch",  new Vector3(0,.27f,.252f),   new Vector3(0.06f,.15f,.014f),chrome);
        Sphere(trunk,"Lock",new Vector3(0,.19f,.256f),new Vector3(0.038f,0.038f,0.038f),chrome);
        Prim(trunk,PrimitiveType.Cube,"HndlL",  new Vector3(-.450f,.22f,0), new Vector3(0.018f,.06f,.15f),chrome);
        Prim(trunk,PrimitiveType.Cube,"HndlR",  new Vector3( .450f,.22f,0), new Vector3(0.018f,.06f,.15f),chrome);
        // Decorative rivet strips
        Prim(trunk,PrimitiveType.Cube,"StripH", new Vector3(0,.22f,.252f),   new Vector3(0.88f,.04f,.01f),chrome);

        // ── 7. Pathayam (Teak grain chest) ────────────────────────────────────
        var pathayam = Obj(root.transform, "Pathayam", new Vector3(-3f, 0f, 0f));
        Prim(pathayam,PrimitiveType.Cube,"ChestBody",new Vector3(0,.50f,0),       new Vector3(1.5f,.8f,.80f),wood);
        foreach (var fp in new[]{new Vector3(-.65f,.055f,-.30f),new Vector3(.65f,.055f,-.30f),new Vector3(-.65f,.055f,.30f),new Vector3(.65f,.055f,.30f)})
            Prim(pathayam,PrimitiveType.Cube,"Foot",fp,new Vector3(.14f,.11f,.14f),wood);
        Prim(pathayam,PrimitiveType.Cube,"Lid",  new Vector3(0,.935f,0),      new Vector3(1.52f,.04f,.82f),wood);
        Prim(pathayam,PrimitiveType.Cube,"Lock", new Vector3(0,.60f,.402f),   new Vector3(0.11f,.24f,.01f),brass);
        Prim(pathayam,PrimitiveType.Cube,"HingeL",new Vector3(-.44f,.84f,.402f),new Vector3(.075f,.075f,.01f),brass);
        Prim(pathayam,PrimitiveType.Cube,"HingeR",new Vector3( .44f,.84f,.402f),new Vector3(.075f,.075f,.01f),brass);
        // carving strip on front face
        Prim(pathayam,PrimitiveType.Cube,"CarvingH",new Vector3(0,.30f,.402f),new Vector3(1.44f,.025f,.01f),brass);
        Prim(pathayam,PrimitiveType.Cube,"CarvingTop",new Vector3(0,.80f,.402f),new Vector3(1.44f,.025f,.01f),brass);

        // ── 8. Pinjanam Bowl (Ceramic) ────────────────────────────────────────
        var bowl = Obj(root.transform, "PinjanamBowl", new Vector3(-3f, 0.94f, 0f)); // on pathayam
        Revolved(bowl,"BowlMesh",Vector3.zero,new[]{V2(0,0),V2(0.15f,0),V2(0.23f,0.03f),V2(0.32f,0.12f),V2(0.33f,0.155f),V2(0.32f,0.165f),V2(0.30f,0.155f),V2(0.21f,0.04f),V2(0,0.02f)},24,ceramic);
        Cyl(bowl,"Rim",new Vector3(0,0.155f,0),new Vector3(0.335f,0.005f,0.335f),dark);

        // ── 9. Kooja (Terracotta water pot) ───────────────────────────────────
        var kooja = Obj(root.transform, "Kooja", new Vector3(-1.8f, 0f, 1.8f));
        Revolved(kooja,"KoojaMesh",Vector3.zero,new[]{V2(0,0),V2(0.11f,0),V2(0.25f,0.15f),V2(0.25f,0.35f),V2(0.09f,0.52f),V2(0.09f,0.65f),V2(0.12f,0.695f),V2(0.10f,0.715f),V2(0.065f,0.68f),V2(0.065f,0.52f),V2(0,0.10f)},24,clay);

        // ── 10. Kindi (Brass pouring vessel) ─────────────────────────────────
        var kindi = Obj(root.transform, "Kindi", new Vector3(-1.5f, 0f, 1.4f));
        Revolved(kindi,"KindiMesh",Vector3.zero,new[]{V2(0,0),V2(0.13f,0),V2(0.27f,0.11f),V2(0.24f,0.23f),V2(0.11f,0.29f),V2(0.15f,0.33f),V2(0.13f,0.35f),V2(0.095f,0.31f),V2(0.095f,0.27f),V2(0,0.05f)},24,brass);
        Cyl(kindi,"Spout",new Vector3(0.155f,0.155f,0),new Vector3(0.038f,0.15f,0.038f),brass,new Vector3(0,0,-42f));
        // lid
        Revolved(kindi,"Lid",new Vector3(0,0.355f,0),new[]{V2(0,0),V2(0.135f,0),V2(0.135f,0.02f),V2(0.02f,0.04f),V2(0,0.04f)},16,brass);

        // ── 11. Ammikall (Grinding stone + roller) ────────────────────────────
        var ammi = Obj(root.transform, "Ammikall", new Vector3(-3f, 0f, -2.5f));
        Prim(ammi,PrimitiveType.Cube,"Slab",new Vector3(0,.075f,0),new Vector3(0.70f,.15f,.34f),stone);
        Cyl(ammi,"CapL",new Vector3(-.34f,.075f,0),new Vector3(0.34f,.15f,.34f),stone);
        Cyl(ammi,"CapR",new Vector3( .34f,.075f,0),new Vector3(0.34f,.15f,.34f),stone);
        // roller
        Cyl(ammi,"Roller",new Vector3(0,.215f,0),new Vector3(0.085f,.42f,0.085f),stone,new Vector3(0,0,90f));
        Sphere(ammi,"RollerEnd",new Vector3(.22f,.215f,0),new Vector3(0.09f,0.09f,0.09f),stone);

        // ── 12. Torch (Vintage chrome flashlight) ─────────────────────────────
        var torch = Obj(root.transform, "Torch", new Vector3(0f, 0.80f, 3.5f)); // on desk
        // Body (lying sideways on desk - rotate whole object)
        torch.transform.localEulerAngles = new Vector3(0, -90f, 15f);
        Cyl(torch,"Body",    new Vector3(0,0,0),        new Vector3(0.065f,.32f,0.065f),chrome,new Vector3(90,0,0));
        Cyl(torch,"Head",    new Vector3(0,0,.22f),     new Vector3(0.13f,.07f,0.13f),chrome,new Vector3(90,0,0));
        Cyl(torch,"Lens",    new Vector3(0,0,.258f),    new Vector3(0.11f,.005f,0.11f),emissive,new Vector3(90,0,0));
        Prim(torch,PrimitiveType.Cube,"Switch",new Vector3(0,0.075f,0f),new Vector3(0.018f,0.018f,0.055f),redPlastic);
        // rubber grip rings
        for (int g=0;g<3;g++) Cyl(torch,"Grip"+g,new Vector3(0,0,-0.04f-g*0.05f),new Vector3(0.072f,.012f,0.072f),dark,new Vector3(90,0,0));

        // ── Camera ────────────────────────────────────────────────────────────
        var cam = GameObject.Find("Main Camera");
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 2.4f, -3.5f);
            cam.transform.eulerAngles = new Vector3(22f, 0f, 0f);
        }

        // ── Save ──────────────────────────────────────────────────────────────
        string savePath = "Assets/Scenes/room.unity";
        EditorSceneManager.SaveScene(scene, savePath);
        AssetDatabase.Refresh();

        Debug.Log("[RoomBuilder] ✓ room.unity saved with all 12 traditional Kerala objects!");
        EditorUtility.DisplayDialog("Room Builder", "✓ 'room' scene created!\n\nAll 12 traditional Kerala objects are in the Hierarchy under 'TraditionalRoomLayout'.", "OK");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    static GameObject Obj(Transform parent, string name, Vector3 worldPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        return go;
    }

    static void Prim(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale    = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        // strip physics colliders (editor only scene, not needed)
        foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
    }
    static void Prim(GameObject parent, PrimitiveType type, string name, Vector3 lp, Vector3 s, Material mat)
        => Prim(parent.transform, type, name, lp, s, mat);

    static void Cyl(Transform parent, string name, Vector3 lp, Vector3 scale, Material mat, Vector3 rot = default)
    {
        Prim(parent, PrimitiveType.Cylinder, name, lp, scale, mat);
        parent.Find(name).localEulerAngles = rot;
    }
    static void Cyl(GameObject parent, string name, Vector3 lp, Vector3 scale, Material mat, Vector3 rot = default)
        => Cyl(parent.transform, name, lp, scale, mat, rot);

    static void Sphere(Transform parent, string name, Vector3 lp, Vector3 scale, Material mat)
        => Prim(parent, PrimitiveType.Sphere, name, lp, scale, mat);
    static void Sphere(GameObject parent, string name, Vector3 lp, Vector3 scale, Material mat)
        => Sphere(parent.transform, name, lp, scale, mat);

    static void Revolved(GameObject parent, string meshName, Vector3 localPos, Vector2[] profile, int segs, Material mat)
    {
        var go = new GameObject(meshName);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = BuildRevolvedMesh(profile, segs, meshName);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }

    static Mesh BuildRevolvedMesh(Vector2[] profile, int segs, string name)
    {
        int pn = profile.Length;
        var verts = new Vector3[pn * (segs + 1)];
        var norms = new Vector3[verts.Length];
        var uvs   = new Vector2[verts.Length];

        for (int s = 0; s <= segs; s++)
        {
            float a = s / (float)segs * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            for (int p = 0; p < pn; p++)
            {
                int i = s * pn + p;
                verts[i] = new Vector3(profile[p].x * ca, profile[p].y, profile[p].x * sa);
                uvs[i]   = new Vector2(s/(float)segs, p/(float)(pn-1));
                // approximate surface normal
                if (p > 0 && p < pn-1)
                {
                    var t = (profile[p+1]-profile[p-1]).normalized;
                    norms[i] = new Vector3(-t.y*ca, t.x, -t.y*sa).normalized;
                }
                else { norms[i] = new Vector3(ca,0,sa); }
            }
        }
        var tris = new int[(pn-1)*segs*6];
        int ti = 0;
        for (int s = 0; s < segs; s++)
            for (int p = 0; p < pn-1; p++)
            {
                int a=s*pn+p, b=a+1, c=(s+1)*pn+p, d=c+1;
                tris[ti++]=a; tris[ti++]=c; tris[ti++]=b;
                tris[ti++]=b; tris[ti++]=c; tris[ti++]=d;
            }
        var m = new Mesh { name=name, vertices=verts, normals=norms, uv=uvs, triangles=tris };
        m.RecalculateBounds();
        return m;
    }

    static Material Mat(Color c, float metallic, float smooth, string matName)
    {
        string path = "Assets/Materials/" + matName + ".mat";
        // Reuse existing if already created
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = matName, color = c };
        if (m.HasProperty("_BaseColor"))   m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Metallic"))    m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness"))  m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness"))  m.SetFloat("_Glossiness", smooth);

        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Materials"));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static Material Mat(Color32 c, float metallic, float smooth, string n) => Mat((Color)c, metallic, smooth, n);

    static void SetEmission(Material m, Color ec)
    {
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", ec);
    }

    static Vector2 V2(float x, float y) => new Vector2(x, y);
}
#endif
