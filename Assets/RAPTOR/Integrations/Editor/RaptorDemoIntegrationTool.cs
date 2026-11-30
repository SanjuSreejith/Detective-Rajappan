using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RAPTOR.Integrations.Editor
{
    /// <summary>
    /// Idempotent Editor verification and setup helper for Detective Rajappan's
    /// representative Phase 3.5 integration in <c>Assets/DEMO/DEMO_EDIT.unity</c>.
    /// </summary>
    public static class RaptorDemoIntegrationTool
    {
        [MenuItem("Tools/RAPTOR/Verify or Setup Representative Scene Integration")]
        public static void VerifyOrSetupActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("[RAPTOR Integration] No active scene loaded.");
                return;
            }

            RaptorRuntime runtime = Object.FindFirstObjectByType<RaptorRuntime>();
            if (runtime == null)
            {
                Debug.LogWarning("[RAPTOR Integration] No RaptorRuntime found in the active scene.", null);
                return;
            }

            int changes = 0;

            // 1. Wrap HouseholdRoomZone (Bedroom) with RaptorHouseholdRoomZoneAdapter
            HouseholdRoomZone roomZone = Object.FindFirstObjectByType<HouseholdRoomZone>();
            RaptorHouseholdRoomZoneAdapter roomAdapter = null;
            if (roomZone != null)
            {
                roomAdapter = roomZone.GetComponent<RaptorHouseholdRoomZoneAdapter>();
                if (roomAdapter == null)
                {
                    roomAdapter = Undo.AddComponent<RaptorHouseholdRoomZoneAdapter>(roomZone.gameObject);
                    changes++;
                }

                SerializedObject soZone = new SerializedObject(roomAdapter);
                SerializedProperty spRoom = soZone.FindProperty("roomZone");
                if (spRoom != null && spRoom.objectReferenceValue != roomZone)
                {
                    spRoom.objectReferenceValue = roomZone;
                    soZone.ApplyModifiedPropertiesWithoutUndo();
                    changes++;
                }
            }

            // 2. Wire Maid's HouseholdResidentAI to RaptorResidentSafetyAdapter & assignedZone
            HouseholdResidentAI resident = Object.FindFirstObjectByType<HouseholdResidentAI>();
            if (resident != null)
            {
                RaptorResidentSafetyAdapter safetyAdapter = resident.GetComponent<RaptorResidentSafetyAdapter>();
                if (safetyAdapter == null)
                {
                    safetyAdapter = Undo.AddComponent<RaptorResidentSafetyAdapter>(resident.gameObject);
                    changes++;
                }

                SerializedObject soSafety = new SerializedObject(safetyAdapter);
                SerializedProperty spRes = soSafety.FindProperty("resident");
                SerializedProperty spZone = soSafety.FindProperty("assignedZone");
                bool dirty = false;
                if (spRes != null && spRes.objectReferenceValue != resident)
                {
                    spRes.objectReferenceValue = resident;
                    dirty = true;
                }
                if (spZone != null && roomAdapter != null && spZone.objectReferenceValue != roomAdapter)
                {
                    spZone.objectReferenceValue = roomAdapter;
                    dirty = true;
                }
                if (dirty)
                {
                    soSafety.ApplyModifiedPropertiesWithoutUndo();
                    changes++;
                }
            }

            // 3. Optionally bind any existing MirrorCamera to RaptorMirrorAdapter (non-invasive Phase 4 integration)
            MirrorCamera mirror = Object.FindFirstObjectByType<MirrorCamera>();
            RaptorMirrorAdapter mirrorAdapter = null;
            if (mirror != null)
            {
                mirrorAdapter = mirror.GetComponent<RaptorMirrorAdapter>();
                if (mirrorAdapter == null)
                {
                    mirrorAdapter = Undo.AddComponent<RaptorMirrorAdapter>(mirror.gameObject);
                    changes++;
                }

                SerializedObject soMirror = new SerializedObject(mirrorAdapter);
                SerializedProperty spMirrorScript = soMirror.FindProperty("mirrorCameraScript");
                SerializedProperty spMirrorCam = soMirror.FindProperty("mirrorUnityCamera");
                SerializedProperty spMirrorZone = soMirror.FindProperty("assignedZone");
                bool mDirty = false;
                if (spMirrorScript != null && spMirrorScript.objectReferenceValue != mirror)
                {
                    spMirrorScript.objectReferenceValue = mirror;
                    mDirty = true;
                }
                Camera camComp = mirror.GetComponent<Camera>();
                if (spMirrorCam != null && camComp != null && spMirrorCam.objectReferenceValue != camComp)
                {
                    spMirrorCam.objectReferenceValue = camComp;
                    mDirty = true;
                }
                if (spMirrorZone != null && roomAdapter != null && spMirrorZone.objectReferenceValue == null)
                {
                    spMirrorZone.objectReferenceValue = roomAdapter;
                    mDirty = true;
                }
                if (mDirty)
                {
                    soMirror.ApplyModifiedPropertiesWithoutUndo();
                    changes++;
                }
            }

            if (changes > 0)
                EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log(
                $"[RAPTOR Integration] Scene '{scene.name}' checked. Adjustments={changes}. " +
                $"RoomZoneAdapter={(roomAdapter != null ? roomAdapter.name : "Missing")}, " +
                $"ResidentSafety={(resident != null ? resident.name : "Missing")}, " +
                $"MirrorAdapter={(mirrorAdapter != null ? mirrorAdapter.name : "None")}.");
        }

        [MenuItem("Tools/RAPTOR/Attach Validation HUD to Runtime")]
        public static void AttachValidationHud()
        {
            RaptorRuntime runtime = Object.FindFirstObjectByType<RaptorRuntime>();
            if (runtime == null)
            {
                Debug.LogWarning("[RAPTOR Integration] No RaptorRuntime found in the active scene.");
                return;
            }

            RaptorValidationHud hud = runtime.GetComponent<RaptorValidationHud>();
            if (hud == null)
            {
                hud = Undo.AddComponent<RaptorValidationHud>(runtime.gameObject);
                EditorSceneManager.MarkSceneDirty(runtime.gameObject.scene);
            }

            Selection.activeGameObject = runtime.gameObject;
            Debug.Log("[RAPTOR Integration] RaptorValidationHud ready on '" + runtime.gameObject.name + "' (Press F9 in Play Mode to toggle overlay, F8 to run ON vs OFF benchmark).", runtime);
        }
    }
}
