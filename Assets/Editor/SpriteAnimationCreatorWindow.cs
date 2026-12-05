using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DetectiveRajappan.EditorTools
{
    /// <summary>
    /// Simple editor window that combines all sliced sprites from a spritesheet
    /// into a single AnimationClip with a configurable per-frame interval (default: 1 second).
    /// </summary>
    public sealed class SpriteAnimationCreatorWindow : EditorWindow
    {
        private enum ToolMode
        {
            CreateNew,
            UpdateExisting,
            ReverseClip,
            ChangeSpeed
        }

        private enum TargetComponent
        {
            SpriteRenderer,
            UIImage
        }

        private ToolMode mode = ToolMode.CreateNew;
        private AnimationClip existingClip;
        private AnimationClip reverseSourceClip;
        private string reverseClipName = string.Empty;
        private AnimationClip speedSourceClip;
        private float speedMultiplier = 1f;
        private string speedClipName = string.Empty;
        private string animationName = string.Empty;
        private Texture2D spritesheet;
        private float secondsPerFrame = 1f;
        private bool loopAnimation = true;
        private bool reverseAnimation = false;
        private TargetComponent targetComponent = TargetComponent.SpriteRenderer;
        private string outputFolder = string.Empty;

        private readonly List<Sprite> cachedSprites = new List<Sprite>();
        private Texture2D cachedTexture;
        private Vector2 previewScroll;
        private string statusMessage;
        private MessageType statusType = MessageType.None;

        [MenuItem("Tools/Detective/Sprite Animation Creator")]
        public static void ShowWindow()
        {
            var window = GetWindow<SpriteAnimationCreatorWindow>("Sprite Animation Creator");
            window.minSize = new Vector2(380f, 340f);
            window.TryLoadFromSelection();
        }

        [MenuItem("Assets/Create/Sprite Animation From Sheet", false, 401)]
        private static void CreateFromSelectedTexture()
        {
            var window = GetWindow<SpriteAnimationCreatorWindow>("Sprite Animation Creator");
            window.minSize = new Vector2(380f, 340f);
            window.TryLoadFromSelection();
        }

        [MenuItem("Assets/Create/Sprite Animation From Sheet", true)]
        private static bool ValidateCreateFromSelectedTexture()
        {
            return Selection.activeObject is Texture2D;
        }

        private void OnEnable()
        {
            RefreshSprites();
        }

        private void TryLoadFromSelection()
        {
            if (Selection.activeObject is AnimationClip clip)
            {
                mode = ToolMode.UpdateExisting;
                SetExistingClip(clip);
                SetReverseSourceClip(clip);
                SetSpeedSourceClip(clip);
            }
            else if (Selection.activeObject is Texture2D tex)
            {
                mode = ToolMode.CreateNew;
                SetSpritesheet(tex);
            }
        }

        private void SetSpeedSourceClip(AnimationClip clip)
        {
            speedSourceClip = clip;
            if (speedSourceClip != null)
            {
                speedClipName = speedSourceClip.name + "_Speed";
                string clipPath = AssetDatabase.GetAssetPath(speedSourceClip);
                if (!string.IsNullOrEmpty(clipPath))
                {
                    outputFolder = Path.GetDirectoryName(clipPath)?.Replace('\\', '/') ?? "Assets";
                }
            }
        }

        private void SetReverseSourceClip(AnimationClip clip)
        {
            reverseSourceClip = clip;
            if (reverseSourceClip != null)
            {
                reverseClipName = reverseSourceClip.name + "_Reversed";
                string clipPath = AssetDatabase.GetAssetPath(reverseSourceClip);
                if (!string.IsNullOrEmpty(clipPath))
                {
                    outputFolder = Path.GetDirectoryName(clipPath)?.Replace('\\', '/') ?? "Assets";
                }
            }
        }

        private void SetExistingClip(AnimationClip clip)
        {
            existingClip = clip;
            cachedSprites.Clear();
            reverseAnimation = false;

            if (existingClip == null)
            {
                return;
            }

            EditorCurveBinding[] bindings = AnimationUtility.GetObjectReferenceCurveBindings(existingClip);
            EditorCurveBinding spriteBinding = default;
            bool foundSpriteBinding = false;

            foreach (EditorCurveBinding b in bindings)
            {
                if (b.propertyName == "m_Sprite" && (b.type == typeof(SpriteRenderer) || b.type == typeof(Image)))
                {
                    spriteBinding = b;
                    foundSpriteBinding = true;
                    targetComponent = b.type == typeof(Image) ? TargetComponent.UIImage : TargetComponent.SpriteRenderer;
                    break;
                }
            }

            if (foundSpriteBinding)
            {
                ObjectReferenceKeyframe[] keyframes = AnimationUtility.GetObjectReferenceCurve(existingClip, spriteBinding);
                if (keyframes != null && keyframes.Length > 0)
                {
                    int count = keyframes.Length;
                    // Exclude trailing hold-frame duplicate if present
                    if (count >= 2 && keyframes[count - 1].value == keyframes[count - 2].value)
                    {
                        count--;
                    }

                    for (int i = 0; i < count; i++)
                    {
                        if (keyframes[i].value is Sprite s)
                        {
                            cachedSprites.Add(s);
                        }
                    }

                    if (keyframes.Length >= 2)
                    {
                        float delta = keyframes[1].time - keyframes[0].time;
                        if (delta >= 0.01f)
                        {
                            secondsPerFrame = delta;
                        }
                    }
                }
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(existingClip);
            loopAnimation = settings.loopTime;
            cachedTexture = spritesheet;
        }

        private void SetSpritesheet(Texture2D newTexture)
        {
            spritesheet = newTexture;
            if (spritesheet != null)
            {
                if (string.IsNullOrWhiteSpace(animationName))
                {
                    animationName = spritesheet.name;
                }

                string texPath = AssetDatabase.GetAssetPath(spritesheet);
                if (!string.IsNullOrEmpty(texPath))
                {
                    outputFolder = Path.GetDirectoryName(texPath)?.Replace('\\', '/') ?? "Assets";
                }
            }

            RefreshSprites();
        }

        private void RefreshSprites()
        {
            cachedSprites.Clear();
            cachedTexture = spritesheet;

            if (spritesheet == null)
            {
                return;
            }

            string path = AssetDatabase.GetAssetPath(spritesheet);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (UnityEngine.Object asset in assets)
            {
                if (asset is Sprite sprite)
                {
                    cachedSprites.Add(sprite);
                }
            }

            cachedSprites.Sort((a, b) => CompareNatural(a.name, b.name));
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Sprite Animation Creator", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var newMode = (ToolMode)GUILayout.Toolbar((int)mode, new[] { "Create New", "Update Existing", "Reverse Clip", "Change Speed" });
            if (EditorGUI.EndChangeCheck() && newMode != mode)
            {
                mode = newMode;
                statusMessage = null;
                if (mode == ToolMode.CreateNew)
                {
                    RefreshSprites();
                }
                else if (mode == ToolMode.UpdateExisting)
                {
                    SetExistingClip(existingClip);
                }
                else if (mode == ToolMode.ReverseClip && reverseSourceClip == null && existingClip != null)
                {
                    SetReverseSourceClip(existingClip);
                }
                else if (mode == ToolMode.ChangeSpeed && speedSourceClip == null)
                {
                    AnimationClip fallback = existingClip != null ? existingClip : reverseSourceClip;
                    if (fallback != null) SetSpeedSourceClip(fallback);
                }
            }

            EditorGUILayout.Space(4f);
            string helpText = mode switch
            {
                ToolMode.CreateNew => "Give an animation name and a sliced spritesheet to combine all sprites into a single AnimationClip (.anim).",
                ToolMode.UpdateExisting => "Select an existing AnimationClip (.anim) to edit its frames, timing, loop, reverse order, or replace sprites from a spritesheet.",
                ToolMode.ReverseClip => "Reverse an entire existing AnimationClip (all sprites, positions, rotations, scales, value curves, and events) as a new clip or in-place.",
                ToolMode.ChangeSpeed => "Change only the playback speed of an existing AnimationClip (all sprites, positions, value curves, and events) as a new clip or in-place.",
                _ => string.Empty
            };
            EditorGUILayout.HelpBox(helpText, MessageType.Info);

            EditorGUILayout.Space(6f);

            if (mode == ToolMode.ReverseClip)
            {
                DrawReverseClipMode();
                DrawStatusMessage();
                return;
            }

            if (mode == ToolMode.ChangeSpeed)
            {
                DrawChangeSpeedMode();
                DrawStatusMessage();
                return;
            }

            if (mode == ToolMode.UpdateExisting)
            {
                EditorGUI.BeginChangeCheck();
                var newClip = (AnimationClip)EditorGUILayout.ObjectField("Existing Animation", existingClip, typeof(AnimationClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    statusMessage = null;
                    SetExistingClip(newClip);
                }
            }

            EditorGUI.BeginChangeCheck();
            string sheetLabel = mode == ToolMode.CreateNew ? "Spritesheet" : "Spritesheet (Optional)";
            var newTexture = (Texture2D)EditorGUILayout.ObjectField(sheetLabel, spritesheet, typeof(Texture2D), false);
            if (EditorGUI.EndChangeCheck())
            {
                statusMessage = null;
                SetSpritesheet(newTexture);
            }

            if (mode == ToolMode.CreateNew && cachedTexture != spritesheet)
            {
                RefreshSprites();
            }

            if (mode == ToolMode.CreateNew)
            {
                animationName = EditorGUILayout.TextField("Animation Name", animationName);
            }

            secondsPerFrame = Mathf.Max(0.01f, EditorGUILayout.FloatField("Seconds Per Frame", secondsPerFrame));
            loopAnimation = EditorGUILayout.Toggle("Loop Animation", loopAnimation);
            reverseAnimation = EditorGUILayout.Toggle("Reverse Animation", reverseAnimation);
            targetComponent = (TargetComponent)EditorGUILayout.EnumPopup("Target Component", targetComponent);

            if (mode == ToolMode.CreateNew)
            {
                DrawOutputFolderField();
            }

            EditorGUILayout.Space(8f);
            DrawSpriteSummary();

            EditorGUILayout.Space(8f);
            if (mode == ToolMode.CreateNew)
            {
                using (new EditorGUI.DisabledScope(!CanCreateAnimation()))
                {
                    if (GUILayout.Button("Create Animation", GUILayout.Height(32f)))
                    {
                        CreateAnimationClip();
                    }
                }
            }
            else
            {
                using (new EditorGUI.DisabledScope(!CanUpdateAnimation()))
                {
                    if (GUILayout.Button("Update Animation", GUILayout.Height(32f)))
                    {
                        UpdateExistingAnimationClip();
                    }
                }
            }

            DrawStatusMessage();
        }

        private void DrawStatusMessage()
        {
            if (!string.IsNullOrEmpty(statusMessage))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(statusMessage, statusType);
            }
        }

        private void DrawOutputFolderField()
        {
            EditorGUILayout.BeginHorizontal();
            outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
            if (GUILayout.Button("Browse", GUILayout.Width(64f)))
            {
                string startDir = string.IsNullOrEmpty(outputFolder) ? "Assets" : outputFolder;
                string selected = EditorUtility.OpenFolderPanel("Select Output Folder", startDir, string.Empty);
                if (!string.IsNullOrEmpty(selected))
                {
                    string projectAssets = Application.dataPath.Replace('\\', '/');
                    selected = selected.Replace('\\', '/');
                    if (selected.StartsWith(projectAssets, StringComparison.OrdinalIgnoreCase))
                    {
                        outputFolder = "Assets" + selected.Substring(projectAssets.Length);
                    }
                    else
                    {
                        EditorUtility.DisplayDialog(
                            "Invalid Folder",
                            "Please select a folder inside this project's Assets directory.",
                            "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawReverseClipMode()
        {
            EditorGUI.BeginChangeCheck();
            var newSource = (AnimationClip)EditorGUILayout.ObjectField("Source Animation", reverseSourceClip, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck())
            {
                statusMessage = null;
                SetReverseSourceClip(newSource);
            }

            if (reverseSourceClip == null)
            {
                EditorGUILayout.HelpBox("Assign an AnimationClip (.anim) to reverse all of its curves, sprites, positions, and events.", MessageType.None);
                return;
            }

            DrawClipSummary(reverseSourceClip);

            EditorGUILayout.Space(6f);
            reverseClipName = EditorGUILayout.TextField("New Clip Name", reverseClipName);
            DrawOutputFolderField();

            EditorGUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(reverseClipName)))
            {
                if (GUILayout.Button("Create Reversed Copy (.anim)", GUILayout.Height(30f)))
                {
                    CreateReversedCopy();
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Reverse Existing Clip In-Place", GUILayout.Height(28f)))
            {
                ReverseExistingClipInPlace();
            }
        }

        private void DrawClipSummary(AnimationClip clip)
        {
            EditorCurveBinding[] valueBindings = AnimationUtility.GetCurveBindings(clip);
            EditorCurveBinding[] objBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);
            float duration = GetClipDuration(clip);

            EditorGUILayout.LabelField(
                $"Length: {duration:0.###} s  |  FPS: {clip.frameRate:0.##}  |  Value Curves: {valueBindings.Length}  |  Object Curves: {objBindings.Length}  |  Events: {events.Length}",
                EditorStyles.miniBoldLabel);
        }

        private void DrawChangeSpeedMode()
        {
            EditorGUI.BeginChangeCheck();
            var newSource = (AnimationClip)EditorGUILayout.ObjectField("Source Animation", speedSourceClip, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck())
            {
                statusMessage = null;
                SetSpeedSourceClip(newSource);
            }

            if (speedSourceClip == null)
            {
                EditorGUILayout.HelpBox("Assign an AnimationClip (.anim) to scale its playback speed.", MessageType.None);
                return;
            }

            DrawClipSummary(speedSourceClip);
            float oldDuration = GetClipDuration(speedSourceClip);

            EditorGUILayout.Space(6f);
            speedMultiplier = Mathf.Clamp(EditorGUILayout.FloatField("Speed Multiplier", speedMultiplier), 0.01f, 100f);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Presets");
            if (GUILayout.Button("0.5x")) speedMultiplier = 0.5f;
            if (GUILayout.Button("0.75x")) speedMultiplier = 0.75f;
            if (GUILayout.Button("1.5x")) speedMultiplier = 1.5f;
            if (GUILayout.Button("2x")) speedMultiplier = 2f;
            EditorGUILayout.EndHorizontal();

            float newDuration = oldDuration / speedMultiplier;
            EditorGUILayout.LabelField(
                $"New Length: {newDuration:0.###} s  (was {oldDuration:0.###} s at 1x)",
                EditorStyles.miniBoldLabel);

            EditorGUILayout.Space(6f);
            speedClipName = EditorGUILayout.TextField("New Clip Name", speedClipName);
            DrawOutputFolderField();

            EditorGUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(speedClipName)))
            {
                if (GUILayout.Button("Create Speed-Adjusted Copy (.anim)", GUILayout.Height(30f)))
                {
                    CreateSpeedAdjustedCopy();
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Apply Speed to Existing Clip In-Place", GUILayout.Height(28f)))
            {
                ApplySpeedToExistingClipInPlace();
            }
        }

        private void DrawSpriteSummary()
        {
            if (mode == ToolMode.CreateNew && spritesheet == null)
            {
                EditorGUILayout.HelpBox("Assign a spritesheet texture to preview its sliced sprites.", MessageType.None);
                return;
            }

            if (mode == ToolMode.UpdateExisting && existingClip == null && spritesheet == null)
            {
                EditorGUILayout.HelpBox("Assign an existing AnimationClip (.anim) to inspect and update its frames.", MessageType.None);
                return;
            }

            if (cachedSprites.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No sprites in list. Reload from the spritesheet/clip, or ensure the texture is sliced in Sprite Editor.",
                    MessageType.Warning);
                EditorGUILayout.BeginHorizontal();
                if (spritesheet != null && GUILayout.Button("Load From Sheet", GUILayout.Width(120f)))
                {
                    RefreshSprites();
                }
                if (mode == ToolMode.UpdateExisting && existingClip != null && GUILayout.Button("Reload From Clip", GUILayout.Width(120f)))
                {
                    SetExistingClip(existingClip);
                }
                EditorGUILayout.EndHorizontal();
                return;
            }

            float totalDuration = cachedSprites.Count * secondsPerFrame;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                $"Sprites: {cachedSprites.Count}   |   Length: {totalDuration:0.##} s ({secondsPerFrame:0.##} s/frame)",
                EditorStyles.miniBoldLabel);
            if (spritesheet != null && GUILayout.Button("Load Sheet", GUILayout.Width(84f)))
            {
                RefreshSprites();
            }
            if (mode == ToolMode.UpdateExisting && existingClip != null && GUILayout.Button("Reset Clip", GUILayout.Width(84f)))
            {
                SetExistingClip(existingClip);
            }
            EditorGUILayout.EndHorizontal();

            previewScroll = EditorGUILayout.BeginScrollView(
                previewScroll,
                GUILayout.Height(102f),
                GUILayout.ExpandWidth(true));
            EditorGUILayout.BeginHorizontal();

            for (int i = 0; i < cachedSprites.Count; i++)
            {
                int sourceIndex = reverseAnimation ? (cachedSprites.Count - 1 - i) : i;
                Sprite sprite = cachedSprites[sourceIndex];
                Texture2D preview = AssetPreview.GetAssetPreview(sprite) ?? AssetPreview.GetMiniThumbnail(sprite);
                EditorGUILayout.BeginVertical(GUILayout.Width(58f));
                GUILayout.Box(preview, GUILayout.Width(52f), GUILayout.Height(52f));
                GUILayout.Label($"{i}: {i * secondsPerFrame:0.##}s", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(52f));
                if (GUILayout.Button("×", GUILayout.Width(52f), GUILayout.Height(18f)))
                {
                    cachedSprites.RemoveAt(sourceIndex);
                    EditorGUILayout.EndVertical();
                    break;
                }
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
        }

        private bool CanCreateAnimation()
        {
            return spritesheet != null && cachedSprites.Count > 0 && !string.IsNullOrWhiteSpace(animationName);
        }

        private bool CanUpdateAnimation()
        {
            return existingClip != null && cachedSprites.Count > 0;
        }

        private void CreateAnimationClip()
        {
            string cleanName = SanitizeFileName(animationName.Trim());
            if (string.IsNullOrEmpty(cleanName))
            {
                statusMessage = "Please enter a valid animation name.";
                statusType = MessageType.Error;
                return;
            }

            string folder = string.IsNullOrWhiteSpace(outputFolder) ? "Assets" : outputFolder.Replace('\\', '/').TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                statusMessage = $"Output folder '{folder}' does not exist inside Assets.";
                statusType = MessageType.Error;
                return;
            }

            string assetPath = $"{folder}/{cleanName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Overwrite Animation?",
                    $"An animation already exists at:\n{assetPath}\n\nDo you want to overwrite it?",
                    "Overwrite",
                    "Cancel");
                if (!overwrite)
                {
                    return;
                }

                AssetDatabase.DeleteAsset(assetPath);
            }

            var clip = new AnimationClip { name = cleanName };
            ApplySpritesToClip(clip);

            AssetDatabase.CreateAsset(clip, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(clip);
            Selection.activeObject = clip;

            statusMessage = $"Created '{assetPath}' with {cachedSprites.Count} sprites ({cachedSprites.Count * secondsPerFrame:0.##}s total).";
            statusType = MessageType.Info;
        }

        private void UpdateExistingAnimationClip()
        {
            if (existingClip == null || cachedSprites.Count == 0)
            {
                return;
            }

            Undo.RecordObject(existingClip, "Update Sprite Animation");

            // Clear previous m_Sprite curves in case TargetComponent changed.
            foreach (EditorCurveBinding oldBinding in AnimationUtility.GetObjectReferenceCurveBindings(existingClip))
            {
                if (oldBinding.propertyName == "m_Sprite")
                {
                    AnimationUtility.SetObjectReferenceCurve(existingClip, oldBinding, null);
                }
            }

            ApplySpritesToClip(existingClip);

            EditorUtility.SetDirty(existingClip);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(existingClip);
            Selection.activeObject = existingClip;

            string clipPath = AssetDatabase.GetAssetPath(existingClip);
            statusMessage = $"Updated '{clipPath}' with {cachedSprites.Count} sprites ({cachedSprites.Count * secondsPerFrame:0.##}s total).";
            statusType = MessageType.Info;
        }

        private void ApplySpritesToClip(AnimationClip clip)
        {
            clip.frameRate = secondsPerFrame >= 1f
                ? 1f
                : Mathf.Clamp(Mathf.Round(1f / secondsPerFrame), 1f, 60f);

            var binding = new EditorCurveBinding
            {
                type = targetComponent == TargetComponent.SpriteRenderer ? typeof(SpriteRenderer) : typeof(Image),
                path = string.Empty,
                propertyName = "m_Sprite"
            };

            // Add an extra end keyframe so the final sprite holds for a full secondsPerFrame duration.
            var keyframes = new ObjectReferenceKeyframe[cachedSprites.Count + 1];
            for (int i = 0; i < cachedSprites.Count; i++)
            {
                int sourceIndex = reverseAnimation ? (cachedSprites.Count - 1 - i) : i;
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i * secondsPerFrame,
                    value = cachedSprites[sourceIndex]
                };
            }

            int lastSourceIndex = reverseAnimation ? 0 : (cachedSprites.Count - 1);
            keyframes[cachedSprites.Count] = new ObjectReferenceKeyframe
            {
                time = cachedSprites.Count * secondsPerFrame,
                value = cachedSprites[lastSourceIndex]
            };

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loopAnimation;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        private void CreateReversedCopy()
        {
            if (reverseSourceClip == null) return;

            string cleanName = SanitizeFileName(reverseClipName.Trim());
            if (string.IsNullOrEmpty(cleanName))
            {
                statusMessage = "Please enter a valid clip name.";
                statusType = MessageType.Error;
                return;
            }

            string folder = string.IsNullOrWhiteSpace(outputFolder) ? "Assets" : outputFolder.Replace('\\', '/').TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                statusMessage = $"Output folder '{folder}' does not exist inside Assets.";
                statusType = MessageType.Error;
                return;
            }

            string assetPath = $"{folder}/{cleanName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Overwrite Animation?",
                    $"An animation already exists at:\n{assetPath}\n\nDo you want to overwrite it?",
                    "Overwrite",
                    "Cancel");
                if (!overwrite) return;

                AssetDatabase.DeleteAsset(assetPath);
            }

            var newClip = new AnimationClip { name = cleanName };
            ReverseFullAnimationClip(reverseSourceClip, newClip);

            AssetDatabase.CreateAsset(newClip, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(newClip);
            Selection.activeObject = newClip;

            statusMessage = $"Created reversed clip '{assetPath}' ({GetClipDuration(newClip):0.###}s).";
            statusType = MessageType.Info;
        }

        private void ReverseExistingClipInPlace()
        {
            if (reverseSourceClip == null) return;

            Undo.RecordObject(reverseSourceClip, "Reverse Animation Clip");
            ReverseFullAnimationClip(reverseSourceClip, reverseSourceClip);

            EditorUtility.SetDirty(reverseSourceClip);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(reverseSourceClip);
            Selection.activeObject = reverseSourceClip;

            string clipPath = AssetDatabase.GetAssetPath(reverseSourceClip);
            statusMessage = $"Reversed '{clipPath}' in-place ({GetClipDuration(reverseSourceClip):0.###}s).";
            statusType = MessageType.Info;
        }

        private static float GetClipDuration(AnimationClip clip)
        {
            if (clip == null) return 0f;
            if (clip.length > 0f) return clip.length;

            float maxTime = 0f;
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                if (c != null && c.length > 0)
                {
                    maxTime = Mathf.Max(maxTime, c.keys[c.length - 1].time);
                }
            }

            foreach (EditorCurveBinding b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, b);
                if (keys != null && keys.Length > 0)
                {
                    maxTime = Mathf.Max(maxTime, keys[keys.Length - 1].time);
                }
            }

            foreach (AnimationEvent evt in AnimationUtility.GetAnimationEvents(clip))
            {
                maxTime = Mathf.Max(maxTime, evt.time);
            }

            return maxTime;
        }

        private static void ReverseFullAnimationClip(AnimationClip source, AnimationClip target)
        {
            float duration = GetClipDuration(source);

            // Snapshot source data before clearing target (supports in-place reversal when source == target).
            EditorCurveBinding[] valueBindings = AnimationUtility.GetCurveBindings(source);
            var reversedValueCurves = new List<(EditorCurveBinding binding, AnimationCurve curve)>(valueBindings.Length);
            foreach (EditorCurveBinding binding in valueBindings)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(source, binding);
                if (srcCurve != null)
                {
                    reversedValueCurves.Add((binding, ReverseAnimationCurve(srcCurve, duration)));
                }
            }

            EditorCurveBinding[] objBindings = AnimationUtility.GetObjectReferenceCurveBindings(source);
            var reversedObjCurves = new List<(EditorCurveBinding binding, ObjectReferenceKeyframe[] keys)>(objBindings.Length);
            foreach (EditorCurveBinding binding in objBindings)
            {
                ObjectReferenceKeyframe[] srcKeys = AnimationUtility.GetObjectReferenceCurve(source, binding);
                if (srcKeys != null)
                {
                    reversedObjCurves.Add((binding, ReverseObjectReferenceKeyframes(srcKeys, duration)));
                }
            }

            AnimationEvent[] srcEvents = AnimationUtility.GetAnimationEvents(source);
            var reversedEvents = new AnimationEvent[srcEvents.Length];
            for (int i = 0; i < srcEvents.Length; i++)
            {
                AnimationEvent evt = srcEvents[srcEvents.Length - 1 - i];
                evt.time = Mathf.Clamp(duration - evt.time, 0f, duration);
                reversedEvents[i] = evt;
            }
            Array.Sort(reversedEvents, (a, b) => a.time.CompareTo(b.time));

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(source);
            float frameRate = source.frameRate;
            WrapMode wrapMode = source.wrapMode;

            // Clear old curves on target and write reversed data.
            target.ClearCurves();
            target.frameRate = frameRate;
            target.wrapMode = wrapMode;

            foreach (var (binding, curve) in reversedValueCurves)
            {
                AnimationUtility.SetEditorCurve(target, binding, curve);
            }

            foreach (var (binding, keys) in reversedObjCurves)
            {
                AnimationUtility.SetObjectReferenceCurve(target, binding, keys);
            }

            AnimationUtility.SetAnimationEvents(target, reversedEvents);
            AnimationUtility.SetAnimationClipSettings(target, settings);
        }

        private static AnimationCurve ReverseAnimationCurve(AnimationCurve srcCurve, float duration)
        {
            Keyframe[] srcKeys = srcCurve.keys;
            int count = srcKeys.Length;
            var dstKeys = new Keyframe[count];
            var leftModes = new AnimationUtility.TangentMode[count];
            var rightModes = new AnimationUtility.TangentMode[count];
            var brokenFlags = new bool[count];

            for (int i = 0; i < count; i++)
            {
                int srcIdx = count - 1 - i;
                Keyframe oldKey = srcKeys[srcIdx];

                float inTan = float.IsInfinity(oldKey.outTangent) ? oldKey.outTangent : -oldKey.outTangent;
                float outTan = float.IsInfinity(oldKey.inTangent) ? oldKey.inTangent : -oldKey.inTangent;

                WeightedMode weighted = oldKey.weightedMode switch
                {
                    WeightedMode.In => WeightedMode.Out,
                    WeightedMode.Out => WeightedMode.In,
                    _ => oldKey.weightedMode
                };

                dstKeys[i] = new Keyframe(
                    Mathf.Max(0f, duration - oldKey.time),
                    oldKey.value,
                    inTan,
                    outTan,
                    oldKey.outWeight,
                    oldKey.inWeight)
                {
                    weightedMode = weighted
                };

                leftModes[i] = AnimationUtility.GetKeyRightTangentMode(srcCurve, srcIdx);
                rightModes[i] = AnimationUtility.GetKeyLeftTangentMode(srcCurve, srcIdx);
                brokenFlags[i] = AnimationUtility.GetKeyBroken(srcCurve, srcIdx);
            }

            var dstCurve = new AnimationCurve(dstKeys)
            {
                preWrapMode = srcCurve.postWrapMode,
                postWrapMode = srcCurve.preWrapMode
            };

            for (int i = 0; i < count; i++)
            {
                AnimationUtility.SetKeyBroken(dstCurve, i, brokenFlags[i]);
                AnimationUtility.SetKeyLeftTangentMode(dstCurve, i, leftModes[i]);
                AnimationUtility.SetKeyRightTangentMode(dstCurve, i, rightModes[i]);
            }

            return dstCurve;
        }

        private static ObjectReferenceKeyframe[] ReverseObjectReferenceKeyframes(ObjectReferenceKeyframe[] srcKeys, float duration)
        {
            int n = srcKeys.Length;
            if (n == 0) return Array.Empty<ObjectReferenceKeyframe>();

            var dstKeys = new ObjectReferenceKeyframe[n];
            bool hasTrailingHold = n >= 2 && srcKeys[n - 1].value == srcKeys[n - 2].value;

            if (hasTrailingHold)
            {
                // Preserve exact per-frame hold intervals when a trailing hold-frame duplicate is present.
                for (int i = 0; i < n - 1; i++)
                {
                    dstKeys[i] = new ObjectReferenceKeyframe
                    {
                        time = Mathf.Max(0f, duration - srcKeys[n - 1 - i].time),
                        value = srcKeys[n - 2 - i].value
                    };
                }

                dstKeys[n - 1] = new ObjectReferenceKeyframe
                {
                    time = Mathf.Max(0f, duration - srcKeys[0].time),
                    value = srcKeys[0].value
                };
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    int srcIdx = n - 1 - i;
                    dstKeys[i] = new ObjectReferenceKeyframe
                    {
                        time = Mathf.Max(0f, duration - srcKeys[srcIdx].time),
                        value = srcKeys[srcIdx].value
                    };
                }
            }

            return dstKeys;
        }

        private void CreateSpeedAdjustedCopy()
        {
            if (speedSourceClip == null) return;

            string cleanName = SanitizeFileName(speedClipName.Trim());
            if (string.IsNullOrEmpty(cleanName))
            {
                statusMessage = "Please enter a valid clip name.";
                statusType = MessageType.Error;
                return;
            }

            string folder = string.IsNullOrWhiteSpace(outputFolder) ? "Assets" : outputFolder.Replace('\\', '/').TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                statusMessage = $"Output folder '{folder}' does not exist inside Assets.";
                statusType = MessageType.Error;
                return;
            }

            string assetPath = $"{folder}/{cleanName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Overwrite Animation?",
                    $"An animation already exists at:\n{assetPath}\n\nDo you want to overwrite it?",
                    "Overwrite",
                    "Cancel");
                if (!overwrite) return;

                AssetDatabase.DeleteAsset(assetPath);
            }

            var newClip = new AnimationClip { name = cleanName };
            ScaleFullAnimationClipSpeed(speedSourceClip, newClip, speedMultiplier);

            AssetDatabase.CreateAsset(newClip, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(newClip);
            Selection.activeObject = newClip;

            statusMessage = $"Created '{assetPath}' at {speedMultiplier:0.##}x speed ({GetClipDuration(newClip):0.###}s).";
            statusType = MessageType.Info;
        }

        private void ApplySpeedToExistingClipInPlace()
        {
            if (speedSourceClip == null) return;

            Undo.RecordObject(speedSourceClip, "Change Animation Clip Speed");
            ScaleFullAnimationClipSpeed(speedSourceClip, speedSourceClip, speedMultiplier);

            EditorUtility.SetDirty(speedSourceClip);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(speedSourceClip);
            Selection.activeObject = speedSourceClip;

            string clipPath = AssetDatabase.GetAssetPath(speedSourceClip);
            statusMessage = $"Updated '{clipPath}' to {speedMultiplier:0.##}x speed ({GetClipDuration(speedSourceClip):0.###}s).";
            statusType = MessageType.Info;
        }

        private static void ScaleFullAnimationClipSpeed(AnimationClip source, AnimationClip target, float multiplier)
        {
            float safeMultiplier = Mathf.Max(0.01f, multiplier);
            float timeScale = 1f / safeMultiplier;

            EditorCurveBinding[] valueBindings = AnimationUtility.GetCurveBindings(source);
            var scaledValueCurves = new List<(EditorCurveBinding binding, AnimationCurve curve)>(valueBindings.Length);
            foreach (EditorCurveBinding binding in valueBindings)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(source, binding);
                if (srcCurve != null)
                {
                    scaledValueCurves.Add((binding, ScaleAnimationCurveSpeed(srcCurve, safeMultiplier, timeScale)));
                }
            }

            EditorCurveBinding[] objBindings = AnimationUtility.GetObjectReferenceCurveBindings(source);
            var scaledObjCurves = new List<(EditorCurveBinding binding, ObjectReferenceKeyframe[] keys)>(objBindings.Length);
            foreach (EditorCurveBinding binding in objBindings)
            {
                ObjectReferenceKeyframe[] srcKeys = AnimationUtility.GetObjectReferenceCurve(source, binding);
                if (srcKeys != null)
                {
                    var dstKeys = new ObjectReferenceKeyframe[srcKeys.Length];
                    for (int i = 0; i < srcKeys.Length; i++)
                    {
                        dstKeys[i] = new ObjectReferenceKeyframe
                        {
                            time = srcKeys[i].time * timeScale,
                            value = srcKeys[i].value
                        };
                    }
                    scaledObjCurves.Add((binding, dstKeys));
                }
            }

            AnimationEvent[] srcEvents = AnimationUtility.GetAnimationEvents(source);
            var scaledEvents = new AnimationEvent[srcEvents.Length];
            for (int i = 0; i < srcEvents.Length; i++)
            {
                AnimationEvent evt = srcEvents[i];
                evt.time *= timeScale;
                scaledEvents[i] = evt;
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(source);
            float frameRate = source.frameRate;
            WrapMode wrapMode = source.wrapMode;

            target.ClearCurves();
            target.frameRate = frameRate;
            target.wrapMode = wrapMode;

            foreach (var (binding, curve) in scaledValueCurves)
            {
                AnimationUtility.SetEditorCurve(target, binding, curve);
            }

            foreach (var (binding, keys) in scaledObjCurves)
            {
                AnimationUtility.SetObjectReferenceCurve(target, binding, keys);
            }

            AnimationUtility.SetAnimationEvents(target, scaledEvents);
            AnimationUtility.SetAnimationClipSettings(target, settings);
        }

        private static AnimationCurve ScaleAnimationCurveSpeed(AnimationCurve srcCurve, float speedMultiplier, float timeScale)
        {
            Keyframe[] srcKeys = srcCurve.keys;
            int count = srcKeys.Length;
            var dstKeys = new Keyframe[count];
            var leftModes = new AnimationUtility.TangentMode[count];
            var rightModes = new AnimationUtility.TangentMode[count];
            var brokenFlags = new bool[count];

            for (int i = 0; i < count; i++)
            {
                Keyframe oldKey = srcKeys[i];
                float inTan = float.IsInfinity(oldKey.inTangent) ? oldKey.inTangent : oldKey.inTangent * speedMultiplier;
                float outTan = float.IsInfinity(oldKey.outTangent) ? oldKey.outTangent : oldKey.outTangent * speedMultiplier;

                dstKeys[i] = new Keyframe(
                    oldKey.time * timeScale,
                    oldKey.value,
                    inTan,
                    outTan,
                    oldKey.inWeight,
                    oldKey.outWeight)
                {
                    weightedMode = oldKey.weightedMode
                };

                leftModes[i] = AnimationUtility.GetKeyLeftTangentMode(srcCurve, i);
                rightModes[i] = AnimationUtility.GetKeyRightTangentMode(srcCurve, i);
                brokenFlags[i] = AnimationUtility.GetKeyBroken(srcCurve, i);
            }

            var dstCurve = new AnimationCurve(dstKeys)
            {
                preWrapMode = srcCurve.preWrapMode,
                postWrapMode = srcCurve.postWrapMode
            };

            for (int i = 0; i < count; i++)
            {
                AnimationUtility.SetKeyBroken(dstCurve, i, brokenFlags[i]);
                AnimationUtility.SetKeyLeftTangentMode(dstCurve, i, leftModes[i]);
                AnimationUtility.SetKeyRightTangentMode(dstCurve, i, rightModes[i]);
            }

            return dstCurve;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(name.Where(c => !invalid.Contains(c)).ToArray());
        }

        private static int CompareNatural(string a, string b)
        {
            var regex = new Regex(@"(\d+)|(\D+)");
            MatchCollection matchesA = regex.Matches(a ?? string.Empty);
            MatchCollection matchesB = regex.Matches(b ?? string.Empty);

            int count = Math.Min(matchesA.Count, matchesB.Count);
            for (int i = 0; i < count; i++)
            {
                string partA = matchesA[i].Value;
                string partB = matchesB[i].Value;

                if (int.TryParse(partA, out int numA) && int.TryParse(partB, out int numB))
                {
                    int cmp = numA.CompareTo(numB);
                    if (cmp != 0)
                    {
                        return cmp;
                    }
                }
                else
                {
                    int cmp = string.Compare(partA, partB, StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0)
                    {
                        return cmp;
                    }
                }
            }

            return matchesA.Count.CompareTo(matchesB.Count);
        }
    }
}
