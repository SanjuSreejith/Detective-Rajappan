using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public readonly struct LightingGenerationResult
    {
        public bool Success { get; }
        public int LightCount { get; }
        public GameObject LightingRoot { get; }
        public IReadOnlyList<string> Warnings { get; }
        public string Message { get; }

        public LightingGenerationResult(
            bool success,
            int lightCount,
            GameObject lightingRoot,
            IReadOnlyList<string> warnings,
            string message)
        {
            Success = success;
            LightCount = lightCount;
            LightingRoot = lightingRoot;
            Warnings = warnings;
            Message = message;
        }
    }

    /// <summary>
    /// Modular generator and preset manager for Phase 7A room-level lighting under <c>_RRS_Lighting</c>.
    /// Preserves <c>_Manual_Lighting</c> and all unrelated scene lights.
    /// </summary>
    public static class RRSLightingGenerator
    {
        public static LightingGenerationResult GenerateLights(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return new LightingGenerationResult(false, 0, null, Array.Empty<string>(), "No RRSRoomRoot provided.");
            }

            RoomDefinition def = roomRoot.RoomDefinition;
            if (def == null)
            {
                return new LightingGenerationResult(false, 0, null, Array.Empty<string>(), $"Room root '{roomRoot.name}' is missing a RoomDefinition.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Generate RRS Lights ({def.RoomName})");

            RemoveExistingLightingRoot(roomRoot.transform);

            List<RoomLightEntry> entries = def.Lighting.Lights;
            if (entries.Count == 0)
            {
                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
                return new LightingGenerationResult(true, 0, null, Array.Empty<string>(), "Cleared _RRS_Lighting (no lights configured).");
            }

            var lightingRoot = new GameObject(RRSRoomRoot.GeneratedLightingName);
            lightingRoot.transform.SetParent(roomRoot.transform, false);
            RRSGenerationUtility.ResetLocalTransform(lightingRoot.transform);

            var warnings = new List<string>();
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                RoomLightEntry entry = entries[i];
                if (entry == null) continue;

                string goName = string.IsNullOrWhiteSpace(entry.LightName) ? $"Light_{i + 1}" : entry.LightName;
                var lightGo = new GameObject(goName);
                lightGo.transform.SetParent(lightingRoot.transform, false);
                lightGo.transform.localPosition = entry.LocalPosition;
                lightGo.transform.localRotation = Quaternion.Euler(entry.LocalEulerAngles);
                lightGo.transform.localScale = Vector3.one;

                var lightComp = lightGo.AddComponent<Light>();
                lightComp.type = ToUnityLightType(entry.LightType);
                lightComp.intensity = Mathf.Max(0f, entry.Intensity);
                lightComp.range = Mathf.Max(0.1f, entry.Range);
                lightComp.spotAngle = Mathf.Clamp(entry.SpotAngle, 1f, 179f);
                lightComp.color = entry.Color;
                lightComp.shadows = entry.Shadows;

                if (entry.FixturePrefab != null)
                {
                    GameObject fixture = PrefabUtility.InstantiatePrefab(entry.FixturePrefab) as GameObject
                                         ?? UnityEngine.Object.Instantiate(entry.FixturePrefab);
                    if (fixture != null)
                    {
                        fixture.name = $"{goName}_Fixture";
                        fixture.transform.SetParent(lightGo.transform, false);
                        fixture.transform.localPosition = Vector3.zero;
                        fixture.transform.localRotation = Quaternion.Euler(entry.FixtureLocalEulerAngles);
                        fixture.transform.localScale = entry.FixtureScale;
                    }
                    else
                    {
                        warnings.Add($"Failed to instantiate fixture prefab for '{goName}'.");
                    }
                }

                count++;
            }

            Undo.RegisterCreatedObjectUndo(lightingRoot, $"Generate RRS Lights ({def.RoomName})");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            return new LightingGenerationResult(
                true,
                count,
                lightingRoot,
                warnings,
                $"Generated {count} light(s) under '{RRSRoomRoot.GeneratedLightingName}'.");
        }

        public static LightingGenerationResult ClearLights(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return new LightingGenerationResult(false, 0, null, Array.Empty<string>(), "No RRSRoomRoot provided.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            bool removed = RemoveExistingLightingRoot(roomRoot.transform);
            Undo.CollapseUndoOperations(undoGroup);

            if (removed)
            {
                EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            }

            return new LightingGenerationResult(
                true,
                0,
                null,
                Array.Empty<string>(),
                removed ? $"Cleared '{RRSRoomRoot.GeneratedLightingName}'." : "No generated lights to clear.");
        }

        public static void ApplyBuiltInPreset(RoomDefinition room, RRSLightingPresetType presetType)
        {
            if (room == null) return;
            Undo.RecordObject(room, $"Apply Lighting Preset ({presetType})");

            float y = Mathf.Max(1.0f, room.WallHeight - 0.35f);
            List<RoomLightEntry> lights = room.Lighting.Lights;
            lights.Clear();

            switch (presetType)
            {
                case RRSLightingPresetType.DaylightInterior:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.Daylight6000K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Daylight_Main",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, y, 0f),
                        Intensity = 4.5f,
                        Range = Mathf.Max(room.Width, room.Length) + 4f,
                        Color = GetColorForTemperature(RRSColorTemperaturePreset.Daylight6000K),
                        Shadows = LightShadows.Soft
                    });
                    break;

                case RRSLightingPresetType.WarmEvening:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.WarmTungsten2700K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Evening_Ceiling",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, y, 0f),
                        Intensity = 2.6f,
                        Range = Mathf.Max(room.Width, room.Length) + 2f,
                        Color = GetColorForTemperature(RRSColorTemperaturePreset.WarmTungsten2700K),
                        Shadows = LightShadows.Soft
                    });
                    break;

                case RRSLightingPresetType.DimInterior:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.WarmWhite3200K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Dim_Ambient",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, y, 0f),
                        Intensity = 1.1f,
                        Range = 6f,
                        Color = new Color(0.85f, 0.78f, 0.70f, 1f),
                        Shadows = LightShadows.Soft
                    });
                    break;

                case RRSLightingPresetType.CandleAtmosphere:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.Candle1900K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Candle_Lamp",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, 1.1f, 0f),
                        Intensity = 1.4f,
                        Range = 4.5f,
                        Color = GetColorForTemperature(RRSColorTemperaturePreset.Candle1900K),
                        Shadows = LightShadows.Soft
                    });
                    break;

                case RRSLightingPresetType.InvestigationLighting:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.Neutral4500K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Investigation_Overhead",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, y, 0f),
                        Intensity = 3.2f,
                        Range = Mathf.Max(room.Width, room.Length) + 3f,
                        Color = GetColorForTemperature(RRSColorTemperaturePreset.Neutral4500K),
                        Shadows = LightShadows.Soft
                    });
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Investigation_FocusSpot",
                        LightType = RRSLightType.Spot,
                        LocalPosition = new Vector3(0f, y, 0f),
                        LocalEulerAngles = new Vector3(90f, 0f, 0f),
                        Intensity = 4.0f,
                        Range = room.WallHeight + 2f,
                        SpotAngle = 48f,
                        Color = new Color(0.95f, 0.97f, 1.0f, 1f),
                        Shadows = LightShadows.Soft
                    });
                    break;

                case RRSLightingPresetType.NeutralLighting:
                default:
                    room.Lighting.RecommendedColorTemp = RRSColorTemperaturePreset.Neutral4500K;
                    lights.Add(new RoomLightEntry
                    {
                        LightName = "Neutral_Main",
                        LightType = RRSLightType.Point,
                        LocalPosition = new Vector3(0f, y, 0f),
                        Intensity = 2.8f,
                        Range = 8f,
                        Color = GetColorForTemperature(RRSColorTemperaturePreset.Neutral4500K),
                        Shadows = LightShadows.Soft
                    });
                    break;
            }

            EditorUtility.SetDirty(room);
        }

        public static void ApplyPresetAsset(RoomDefinition room, RRSLightingPresetAsset asset)
        {
            if (room == null || asset == null) return;
            Undo.RecordObject(room, $"Apply Lighting Preset ({asset.PresetName})");
            room.Lighting.RecommendedColorTemp = asset.RecommendedColorTemp;
            room.Lighting.Lights.Clear();
            for (int i = 0; i < asset.Lights.Count; i++)
            {
                if (asset.Lights[i] == null) continue;
                RoomLightEntry clone = asset.Lights[i].Clone();
                clone.LightName = asset.Lights[i].LightName;
                room.Lighting.Lights.Add(clone);
            }

            EditorUtility.SetDirty(room);
        }

        public static Color GetColorForTemperature(RRSColorTemperaturePreset temp)
        {
            switch (temp)
            {
                case RRSColorTemperaturePreset.Candle1900K: return new Color(1.0f, 0.58f, 0.24f, 1f);
                case RRSColorTemperaturePreset.WarmTungsten2700K: return new Color(1.0f, 0.78f, 0.52f, 1f);
                case RRSColorTemperaturePreset.WarmWhite3200K: return new Color(1.0f, 0.85f, 0.68f, 1f);
                case RRSColorTemperaturePreset.Neutral4500K: return new Color(1.0f, 0.96f, 0.90f, 1f);
                case RRSColorTemperaturePreset.Daylight6000K: return new Color(0.95f, 0.98f, 1.0f, 1f);
                case RRSColorTemperaturePreset.CoolOvercast7500K: return new Color(0.82f, 0.90f, 1.0f, 1f);
                default: return Color.white;
            }
        }

        private static bool RemoveExistingLightingRoot(Transform roomTransform)
        {
            Transform existing = roomTransform.Find(RRSRoomRoot.GeneratedLightingName);
            if (existing == null) return false;
            Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }

        private static LightType ToUnityLightType(RRSLightType type)
        {
            switch (type)
            {
                case RRSLightType.Spot: return LightType.Spot;
                case RRSLightType.Directional: return LightType.Directional;
                case RRSLightType.Area: return LightType.Rectangle;
                case RRSLightType.Point:
                default: return LightType.Point;
            }
        }
    }
}
