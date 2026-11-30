using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 7A Lighting & Atmosphere Tools.
    /// </summary>
    public sealed class RRSLightingPanel
    {
        private readonly RRSSceneViewLightingOverlay overlay;
        private readonly Action onLightingMutated;

        private RoomDefinition activeRoom;
        private string selectedLightId = string.Empty;
        private VisualElement contentContainer;
        private HelpBox feedbackBox;

        public RRSLightingPanel(RRSSceneViewLightingOverlay overlay, Action onLightingMutated)
        {
            this.overlay = overlay;
            this.onLightingMutated = onLightingMutated;
        }

        public void SelectLight(string lightId)
        {
            selectedLightId = lightId ?? string.Empty;
            overlay?.SelectLight(selectedLightId);
            RebuildUI();
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.marginBottom = 6f;

            var genBtn = RRSUIStyles.CreatePrimaryButton("Generate / Regen Lights", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null)
                {
                    ShowFeedback("Create or generate the room in the scene first.", HelpBoxMessageType.Warning);
                    return;
                }

                LightingGenerationResult res = RRSLightingGenerator.GenerateLights(root);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            genBtn.style.flexGrow = 1f;
            genBtn.style.marginRight = 4f;
            topRow.Add(genBtn);

            var clearBtn = RRSUIStyles.CreateSecondaryButton("Clear", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null) return;
                LightingGenerationResult res = RRSLightingGenerator.ClearLights(root);
                ShowFeedback(res.Message, HelpBoxMessageType.Info);
            });
            clearBtn.style.width = 64f;
            clearBtn.style.height = 24f;
            topRow.Add(clearBtn);

            panel.Add(topRow);

            var previewToggle = new Toggle("SceneView Lighting Guides")
            {
                value = overlay != null && overlay.ShowLightingGuides
            };
            previewToggle.style.marginBottom = 6f;
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null) overlay.ShowLightingGuides = evt.newValue;
            });
            panel.Add(previewToggle);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginBottom = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            contentContainer = new VisualElement();
            panel.Add(contentContainer);

            RebuildUI();
            return panel;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                selectedLightId = activeRoom != null && activeRoom.Lighting.Lights.Count > 0
                    ? activeRoom.Lighting.Lights[0].LightId
                    : string.Empty;
            }

            if (feedbackBox != null) feedbackBox.style.display = DisplayStyle.None;
            overlay?.SelectLight(selectedLightId);
            RebuildUI();
        }

        public void RebuildUI()
        {
            if (contentContainer == null) return;
            contentContainer.Clear();
            if (activeRoom == null) return;

            contentContainer.Add(BuildPresetsCard());
            contentContainer.Add(BuildLightsListCard());

            RoomLightEntry selected = FindSelectedLight();
            if (selected != null)
            {
                contentContainer.Add(BuildSelectedLightInspector(selected));
            }
        }

        private VisualElement BuildPresetsCard()
        {
            var card = RRSUIStyles.CreateSubCard("Lighting & Atmosphere Presets");

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 4f;

            var presetField = new EnumField("Built-in Preset", RRSLightingPresetType.WarmEvening);
            presetField.style.flexGrow = 1f;
            presetField.style.marginRight = 4f;
            row.Add(presetField);

            var applyBtn = RRSUIStyles.CreateSecondaryButton("Apply", () =>
            {
                RRSLightingGenerator.ApplyBuiltInPreset(activeRoom, (RRSLightingPresetType)presetField.value);
                selectedLightId = activeRoom.Lighting.Lights.Count > 0 ? activeRoom.Lighting.Lights[0].LightId : string.Empty;
                overlay?.SelectLight(selectedLightId);
                NotifyMutated(rebuildUI: true);
                ShowFeedback($"Applied lighting preset '{presetField.value}'. Click 'Generate / Regen Lights' to update scene.", HelpBoxMessageType.Info);
            });
            applyBtn.style.width = 56f;
            row.Add(applyBtn);
            card.Add(row);

            var assetRow = new VisualElement();
            assetRow.style.flexDirection = FlexDirection.Row;
            var presetAssetField = new ObjectField("Preset Asset")
            {
                objectType = typeof(RRSLightingPresetAsset),
                allowSceneObjects = false
            };
            presetAssetField.style.flexGrow = 1f;
            presetAssetField.style.marginRight = 4f;
            assetRow.Add(presetAssetField);

            var applyAssetBtn = RRSUIStyles.CreateSecondaryButton("Apply", () =>
            {
                var asset = presetAssetField.value as RRSLightingPresetAsset;
                if (asset == null) return;
                RRSLightingGenerator.ApplyPresetAsset(activeRoom, asset);
                selectedLightId = activeRoom.Lighting.Lights.Count > 0 ? activeRoom.Lighting.Lights[0].LightId : string.Empty;
                overlay?.SelectLight(selectedLightId);
                NotifyMutated(rebuildUI: true);
            });
            applyAssetBtn.style.width = 56f;
            assetRow.Add(applyAssetBtn);
            card.Add(assetRow);

            var saveAssetBtn = RRSUIStyles.CreateSecondaryButton("Save Current Lights as Preset Asset", SaveCurrentAsPresetAsset);
            saveAssetBtn.style.marginTop = 4f;
            card.Add(saveAssetBtn);

            return card;
        }

        private VisualElement BuildLightsListCard()
        {
            var lights = activeRoom.Lighting.Lights;
            var card = RRSUIStyles.CreateSubCard($"Room Lights ({lights.Count})");

            var addBtn = RRSUIStyles.CreateSecondaryButton("+ Add Light", () =>
            {
                Undo.RecordObject(activeRoom, "Add Room Light");
                var entry = new RoomLightEntry
                {
                    LightName = $"Light_{lights.Count + 1}",
                    LocalPosition = new Vector3(0f, Mathf.Max(0.8f, activeRoom.WallHeight - 0.35f), 0f)
                };
                lights.Add(entry);
                selectedLightId = entry.LightId;
                overlay?.SelectLight(selectedLightId);
                NotifyMutated(rebuildUI: true);
            });
            addBtn.style.marginBottom = 4f;
            card.Add(addBtn);

            if (lights.Count == 0)
            {
                card.Add(RRSUIStyles.CreateEmptyState("No lights configured. Click '+ Add Light' or apply a preset."));
                return card;
            }

            for (int i = 0; i < lights.Count; i++)
            {
                int idx = i;
                RoomLightEntry l = lights[idx];
                bool isSel = l.LightId == selectedLightId;

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 3f;
                row.style.paddingLeft = 4f;
                row.style.backgroundColor = isSel ? new Color(0.22f, 0.27f, 0.34f, 1f) : Color.clear;

                var selBtn = new Button(() => SelectLight(l.LightId))
                {
                    text = $"{l.LightName} ({l.LightType})"
                };
                selBtn.style.flexGrow = 1f;
                selBtn.style.unityTextAlign = TextAnchor.MiddleLeft;
                selBtn.style.marginRight = 3f;
                row.Add(selBtn);

                var dupBtn = RRSUIStyles.CreateSecondaryButton("Dup", () =>
                {
                    Undo.RecordObject(activeRoom, "Duplicate Room Light");
                    RoomLightEntry copy = l.Clone();
                    lights.Add(copy);
                    selectedLightId = copy.LightId;
                    overlay?.SelectLight(selectedLightId);
                    NotifyMutated(rebuildUI: true);
                });
                dupBtn.style.width = 36f;
                dupBtn.style.marginRight = 3f;
                row.Add(dupBtn);

                var focusBtn = RRSUIStyles.CreateSecondaryButton("Focus", () => FocusLightInSceneView(l));
                focusBtn.style.width = 44f;
                focusBtn.style.marginRight = 3f;
                row.Add(focusBtn);

                var delBtn = RRSUIStyles.CreateSecondaryButton("Del", () =>
                {
                    Undo.RecordObject(activeRoom, "Delete Room Light");
                    lights.RemoveAt(idx);
                    if (selectedLightId == l.LightId)
                    {
                        selectedLightId = lights.Count > 0 ? lights[0].LightId : string.Empty;
                        overlay?.SelectLight(selectedLightId);
                    }

                    NotifyMutated(rebuildUI: true);
                });
                delBtn.style.width = 36f;
                row.Add(delBtn);

                card.Add(row);
            }

            return card;
        }

        private VisualElement BuildSelectedLightInspector(RoomLightEntry l)
        {
            var card = RRSUIStyles.CreateSubCard($"Selected: {l.LightName}");

            var nameField = new TextField("Name") { value = l.LightName };
            nameField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Name");
                l.LightName = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(nameField);

            var typeField = new EnumField("Light Type", l.LightType);
            typeField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Type");
                l.LightType = (RRSLightType)evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            card.Add(typeField);

            var posField = new Vector3Field("Local Position") { value = l.LocalPosition };
            posField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Position");
                l.LocalPosition = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(posField);

            if (l.LightType != RRSLightType.Point)
            {
                var rotField = new Vector3Field("Local Rotation") { value = l.LocalEulerAngles };
                rotField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Light Rotation");
                    l.LocalEulerAngles = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                card.Add(rotField);
            }

            var intField = new FloatField("Intensity") { value = l.Intensity };
            intField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Intensity");
                l.Intensity = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(intField);

            if (l.LightType != RRSLightType.Directional)
            {
                var rangeField = new FloatField("Range (m)") { value = l.Range };
                rangeField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Light Range");
                    l.Range = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                card.Add(rangeField);
            }

            if (l.LightType == RRSLightType.Spot)
            {
                var angleField = new FloatField("Spot Angle (°)") { value = l.SpotAngle };
                angleField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Spot Angle");
                    l.SpotAngle = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                card.Add(angleField);
            }

            var colorField = new ColorField("Color") { value = l.Color };
            colorField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Color");
                l.Color = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(colorField);

            var tempField = new EnumField("Color Temp Tint", RRSColorTemperaturePreset.Custom);
            tempField.RegisterValueChangedCallback(evt =>
            {
                var temp = (RRSColorTemperaturePreset)evt.newValue;
                if (temp == RRSColorTemperaturePreset.Custom) return;
                Undo.RecordObject(activeRoom, "Apply Color Temperature");
                l.Color = RRSLightingGenerator.GetColorForTemperature(temp);
                colorField.SetValueWithoutNotify(l.Color);
                NotifyMutated(rebuildUI: false);
            });
            card.Add(tempField);

            var shadowsField = new EnumField("Shadows", l.Shadows);
            shadowsField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Light Shadows");
                l.Shadows = (LightShadows)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(shadowsField);

            var fixtureField = new ObjectField("Fixture Prefab")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false,
                value = l.FixturePrefab
            };
            fixtureField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Fixture Prefab");
                l.FixturePrefab = evt.newValue as GameObject;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(fixtureField);

            var fixScaleField = new Vector3Field("Fixture Scale") { value = l.FixtureScale };
            fixScaleField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Fixture Scale");
                l.FixtureScale = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(fixScaleField);

            return card;
        }

        private RoomLightEntry FindSelectedLight()
        {
            if (activeRoom == null || string.IsNullOrEmpty(selectedLightId)) return null;
            for (int i = 0; i < activeRoom.Lighting.Lights.Count; i++)
            {
                if (activeRoom.Lighting.Lights[i] != null && activeRoom.Lighting.Lights[i].LightId == selectedLightId)
                {
                    return activeRoom.Lighting.Lights[i];
                }
            }

            return null;
        }

        private void FocusLightInSceneView(RoomLightEntry l)
        {
            if (activeRoom == null || l == null) return;
            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null || SceneView.lastActiveSceneView == null) return;
            Vector3 worldPos = root.transform.TransformPoint(l.LocalPosition);
            SceneView.lastActiveSceneView.LookAt(worldPos, SceneView.lastActiveSceneView.rotation, 4f);
        }

        private void SaveCurrentAsPresetAsset()
        {
            if (activeRoom == null) return;
            string path = EditorUtility.SaveFilePanelInProject(
                "Save Lighting Preset",
                $"{activeRoom.RoomName}_LightingPreset",
                "asset",
                "Choose a location to save the lighting preset asset.",
                "Assets/RajappanRoomStudio/Data");
            if (string.IsNullOrEmpty(path)) return;

            var preset = ScriptableObject.CreateInstance<RRSLightingPresetAsset>();
            preset.PresetName = $"{activeRoom.RoomName} Lighting";
            preset.RecommendedColorTemp = activeRoom.Lighting.RecommendedColorTemp;
            for (int i = 0; i < activeRoom.Lighting.Lights.Count; i++)
            {
                RoomLightEntry clone = activeRoom.Lighting.Lights[i].Clone();
                clone.LightName = activeRoom.Lighting.Lights[i].LightName;
                preset.Lights.Add(clone);
            }

            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            ShowFeedback($"Saved lighting preset to '{path}'.", HelpBoxMessageType.Info);
        }

        private void NotifyMutated(bool rebuildUI)
        {
            if (activeRoom != null)
            {
                EditorUtility.SetDirty(activeRoom);
            }

            if (rebuildUI) RebuildUI();
            onLightingMutated?.Invoke();
            SceneView.RepaintAll();
        }

        private void ShowFeedback(string message, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = message;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
