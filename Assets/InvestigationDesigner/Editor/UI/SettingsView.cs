using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Phase 11 Centralized Settings &amp; Audio Configuration View inside InvestigationDesignerWindow.
    /// Supports General Audio, Connection Audio (with non-linked Bulk Assignment &amp; independent
    /// Correct/Wrong/Useless categories), Dialogue Audio, Validation, and Settings Management.
    /// </summary>
    public class SettingsView : VisualElement, IDisposable
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action onDirtyStateChanged;

        private ScrollView mainScroll;
        private AudioClip bulkClipToApply;
        private BulkAudioTarget bulkTarget = BulkAudioTarget.AllConnectionOutcomes;

        private GameObject previewHost;
        private AudioSource previewSource;

        public SettingsView(InvestigationDesignerDataContext context, Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;

            if (context.AudioSettings == null)
                context.EnsureAudioSettingsAsset();

            mainScroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 16, paddingRight = 16, paddingTop = 12, paddingBottom = 16 } };
            Add(mainScroll);

            Rebuild();
        }

        public void Dispose()
        {
            StopPreview();
            if (previewHost != null)
            {
                UnityEngine.Object.DestroyImmediate(previewHost);
                previewHost = null;
                previewSource = null;
            }
        }

        public void Rebuild()
        {
            mainScroll.Clear();

            var settings = context.AudioSettings;
            var hdrRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 10 } };
            hdrRow.Add(new Label("Settings — Investigation Audio Configuration").WithClass("id-pane-header"));

            if (settings != null)
            {
                hdrRow.Add(new Button(() => EditorGUIUtility.PingObject(settings)) { text = "Ping Settings SO" });
            }
            mainScroll.Add(hdrRow);

            if (settings == null)
            {
                mainScroll.Add(new Button(() =>
                {
                    context.EnsureAudioSettingsAsset();
                    Rebuild();
                })
                { text = "Create InvestigationAudioSettings.asset" });
                return;
            }

            // Validation Summary Banner
            BuildValidationBanner(settings);

            var so = new SerializedObject(settings);

            // A. General Audio
            BuildGeneralAudioSection(settings, so);

            // B. Connection Audio (Bulk Assignment + Individual Categories)
            BuildConnectionAudioSection(settings, so);

            // C. Dialogue Audio
            BuildDialogueAudioSection(settings, so);

            // D. Settings Management
            BuildSettingsManagementSection(settings);
        }

        private void BuildValidationBanner(InvestigationAudioSettingsSO settings)
        {
            var issues = InvestigationAudioSettingsValidator.Validate(settings);
            if (issues.Count == 0) return;

            var banner = CreateSectionBox("Audio Settings Diagnostics");
            bool hasErr = issues.Any(i => i.severity == AudioValidationSeverity.Error);
            banner.style.borderLeftWidth = 3;
            banner.style.borderLeftColor = hasErr ? new Color(0.85f, 0.28f, 0.28f) : new Color(0.9f, 0.72f, 0.25f);

            foreach (var issue in issues)
            {
                banner.Add(new Label($"[{issue.severity}] {issue.code}: {issue.message} ({issue.suggestedFix})")
                {
                    style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 2 }
                });
            }
            mainScroll.Add(banner);
        }

        private void BuildGeneralAudioSection(InvestigationAudioSettingsSO settings, SerializedObject so)
        {
            var box = CreateSectionBox("A. General Audio Settings");

            var enableToggle = BindToggle(so, "enableAudio", "Enable Audio", "Master switch for all investigation connection and dialogue audio.", box, _ => Rebuild());
            var muteToggle = BindToggle(so, "muteAll", "Mute All", "Silences playback without modifying saved volume sliders or clip assignments.", box, _ => Rebuild());
            muteToggle.SetEnabled(settings.enableAudio);

            var volumesGroup = new VisualElement();
            volumesGroup.SetEnabled(settings.enableAudio);

            BindSlider(so, "masterVolume", "Master Volume", "Global volume multiplier applied to all investigation audio.", volumesGroup);
            BindSlider(so, "voiceVolume", "Voice Volume", "Volume multiplier for voice clips.", volumesGroup);
            BindSlider(so, "soundEffectsVolume", "Sound Effects Volume", "Volume multiplier for connection sound effects.", volumesGroup);
            BindSlider(so, "dialogueVolume", "Dialogue Volume", "Volume multiplier for dialogue reaction and idle lines.", volumesGroup);

            box.Add(volumesGroup);
            mainScroll.Add(box);
        }

        private void BuildConnectionAudioSection(InvestigationAudioSettingsSO settings, SerializedObject so)
        {
            var box = CreateSectionBox("B. Connection Audio Settings");
            box.SetEnabled(settings.enableAudio);

            // 5.1 Bulk Audio Assignment
            var bulkCard = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.18f, 0.21f, 0.25f),
                    paddingLeft = 10, paddingRight = 10, paddingTop = 8, paddingBottom = 8,
                    marginBottom = 10,
                    borderLeftWidth = 3,
                    borderLeftColor = new Color(0.45f, 0.72f, 0.95f)
                }
            };
            bulkCard.Add(new Label("Bulk Audio Assignment (Copies Reference Independently)")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12, marginBottom = 4 }
            });
            bulkCard.Add(new Label("Assign one AudioClip to multiple connection outcomes at once. Categories remain independent and can be edited or cleared individually afterward.")
            {
                style = { fontSize = 10.5f, color = new Color(0.78f, 0.82f, 0.86f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
            });

            var clipPicker = new ObjectField("Bulk AudioClip")
            {
                objectType = typeof(AudioClip),
                value = bulkClipToApply,
                allowSceneObjects = false,
                tooltip = "Select an AudioClip to copy into the selected connection categories."
            };
            clipPicker.RegisterValueChangedCallback(evt => bulkClipToApply = evt.newValue as AudioClip);
            bulkCard.Add(clipPicker);

            var targetChoices = new List<string>
            {
                "All Connection Outcomes (Correct + Wrong + Useless)",
                "Correct + Wrong",
                "Correct + Useless",
                "Wrong + Useless"
            };
            var targetDrop = new DropdownField("Target Outcomes", targetChoices, (int)bulkTarget);
            var affectLabel = new Label(DescribeBulkTarget(bulkTarget))
            {
                style = { fontSize = 10.5f, color = new Color(0.65f, 0.88f, 0.72f), marginTop = 2, marginBottom = 6 }
            };
            targetDrop.RegisterValueChangedCallback(_ =>
            {
                bulkTarget = (BulkAudioTarget)Mathf.Clamp(targetDrop.index, 0, 3);
                affectLabel.text = DescribeBulkTarget(bulkTarget);
            });
            bulkCard.Add(targetDrop);
            bulkCard.Add(affectLabel);

            var applyBtn = new Button(() =>
            {
                Undo.RecordObject(settings, "Bulk Assign Connection Audio");
                settings.ApplyBulkConnectionAudio(bulkClipToApply, bulkTarget);
                EditorUtility.SetDirty(settings);
                onDirtyStateChanged?.Invoke();
                Rebuild();
            })
            {
                text = "Apply Audio",
                tooltip = "Copies the selected AudioClip into each targeted connection category independently."
            };
            bulkCard.Add(applyBtn);
            box.Add(bulkCard);

            // 5.2 Individual Connection Categories
            BuildSingleConnectionCategory(settings, so, "correctConnection", "Correct Connection Audio", ConnectionOutcomeType.Correct, box);
            BuildSingleConnectionCategory(settings, so, "wrongConnection", "Wrong Connection Audio", ConnectionOutcomeType.Wrong, box);
            BuildSingleConnectionCategory(settings, so, "uselessConnection", "Useless / Irrelevant Connection Audio", ConnectionOutcomeType.Useless, box);

            mainScroll.Add(box);
        }

        private void BuildSingleConnectionCategory(
            InvestigationAudioSettingsSO settings,
            SerializedObject so,
            string propRoot,
            string title,
            ConnectionOutcomeType outcome,
            VisualElement parent)
        {
            var cat = settings.GetConnectionCategory(outcome);
            var card = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.18f, 0.18f, 0.2f),
                    paddingLeft = 10, paddingRight = 10, paddingTop = 8, paddingBottom = 8,
                    marginBottom = 8
                }
            };

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            topRow.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11.5f } });

            if (cat.enabled && cat.clip == null)
            {
                var warn = new Label("NO CLIP") { tooltip = "Optional: assign an AudioClip or use Bulk Assignment." };
                warn.AddToClassList("id-badge-warning");
                topRow.Add(warn);
            }
            card.Add(topRow);

            BindToggle(so, $"{propRoot}.enabled", "Enable Audio", $"Enable or disable {title}.", card, _ => Rebuild());

            var controls = new VisualElement();
            controls.SetEnabled(cat.enabled);

            var clipProp = so.FindProperty($"{propRoot}.clip");
            if (clipProp != null)
            {
                var clipField = new PropertyField(clipProp, "AudioClip");
                clipField.Bind(so);
                clipField.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(settings);
                    onDirtyStateChanged?.Invoke();
                    Rebuild();
                });
                controls.Add(clipField);
            }

            BindSlider(so, $"{propRoot}.volume", "Volume", $"Independent volume for {title}.", controls);

            var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            var previewBtn = new Button(() =>
            {
                var resolved = InvestigationAudioSettingsService.ResolveConnectionAudio(settings, outcome);
                PreviewClip(resolved.clip, resolved.volume > 0f ? resolved.volume : cat.volume);
            })
            {
                text = "Preview Audio",
                tooltip = "Preview this clip in the Editor without triggering gameplay events or mistake counters."
            };
            previewBtn.SetEnabled(cat.clip != null);
            actionRow.Add(previewBtn);

            var clearBtn = new Button(() =>
            {
                Undo.RecordObject(settings, $"Clear {title}");
                cat.clip = null;
                EditorUtility.SetDirty(settings);
                onDirtyStateChanged?.Invoke();
                Rebuild();
            })
            {
                text = "Clear Audio",
                tooltip = "Clears only this category's AudioClip without affecting other categories."
            };
            clearBtn.SetEnabled(cat.clip != null);
            actionRow.Add(clearBtn);

            controls.Add(actionRow);
            card.Add(controls);
            parent.Add(card);
        }

        private void BuildDialogueAudioSection(InvestigationAudioSettingsSO settings, SerializedObject so)
        {
            var box = CreateSectionBox("C. Dialogue Audio Settings");
            box.SetEnabled(settings.enableAudio);

            BindToggle(so, "enableReactionAudio", "Enable Dialogue Reaction Audio", "Enables voice/audio playback for investigation reaction lines.", box, _ => Rebuild());
            var reactGrp = new VisualElement();
            reactGrp.SetEnabled(settings.enableReactionAudio);
            BindSlider(so, "reactionDefaultVolume", "Reaction Default Volume", "Default volume multiplier for dialogue reactions.", reactGrp);
            var reactClipProp = so.FindProperty("defaultReactionClip");
            if (reactClipProp != null)
            {
                var rf = new PropertyField(reactClipProp, "Default Reaction Fallback Clip");
                rf.Bind(so);
                rf.RegisterValueChangeCallback(_ => { EditorUtility.SetDirty(settings); onDirtyStateChanged?.Invoke(); });
                reactGrp.Add(rf);
            }
            var prevReact = new Button(() => PreviewClip(settings.defaultReactionClip, settings.reactionDefaultVolume)) { text = "Preview Default Reaction Clip" };
            prevReact.SetEnabled(settings.defaultReactionClip != null);
            reactGrp.Add(prevReact);
            box.Add(reactGrp);

            BindToggle(so, "enableIdleDialogueAudio", "Enable Idle Dialogue Audio", "Enables audio playback for scheduled idle dialogue.", box, _ => Rebuild());
            var idleGrp = new VisualElement();
            idleGrp.SetEnabled(settings.enableIdleDialogueAudio);
            BindSlider(so, "idleDialogueDefaultVolume", "Idle Dialogue Volume", "Default volume multiplier for idle dialogue.", idleGrp);
            var idleClipProp = so.FindProperty("defaultIdleClip");
            if (idleClipProp != null)
            {
                var idf = new PropertyField(idleClipProp, "Default Idle Fallback Clip");
                idf.Bind(so);
                idf.RegisterValueChangeCallback(_ => { EditorUtility.SetDirty(settings); onDirtyStateChanged?.Invoke(); });
                idleGrp.Add(idf);
            }
            var prevIdle = new Button(() => PreviewClip(settings.defaultIdleClip, settings.idleDialogueDefaultVolume)) { text = "Preview Default Idle Clip" };
            prevIdle.SetEnabled(settings.defaultIdleClip != null);
            idleGrp.Add(prevIdle);
            box.Add(idleGrp);

            mainScroll.Add(box);
        }

        private void BuildSettingsManagementSection(InvestigationAudioSettingsSO settings)
        {
            var box = CreateSectionBox("D. Settings Management");
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            row.Add(new Button(() =>
            {
                context.SaveAllDirtyAssets();
                onDirtyStateChanged?.Invoke();
            })
            {
                text = "Save Settings",
                tooltip = "Persist all Investigation Designer settings to disk."
            });

            row.Add(new Button(() =>
            {
                if (!EditorUtility.DisplayDialog(
                    "Reset Audio Settings?",
                    "Reset all General, Connection, and Dialogue audio settings back to defaults?",
                    "Reset Settings",
                    "Cancel"))
                {
                    return;
                }

                Undo.RecordObject(settings, "Reset Audio Settings To Defaults");
                settings.ResetToDefaults();
                EditorUtility.SetDirty(settings);
                onDirtyStateChanged?.Invoke();
                Rebuild();
            })
            {
                text = "Reset Settings to Defaults",
                tooltip = "Resets audio settings after confirmation. Does not touch investigation save data."
            });

            row.Add(new Button(StopPreview) { text = "Stop Preview" });
            box.Add(row);
            mainScroll.Add(box);
        }

        private Toggle BindToggle(SerializedObject so, string propName, string label, string tooltip, VisualElement parent, Action<bool> onChanged = null)
        {
            var p = so.FindProperty(propName);
            var t = new Toggle(label) { tooltip = tooltip };
            if (p != null)
            {
                t.BindProperty(p);
                t.RegisterValueChangedCallback(evt =>
                {
                    EditorUtility.SetDirty(context.AudioSettings);
                    onDirtyStateChanged?.Invoke();
                    onChanged?.Invoke(evt.newValue);
                });
            }
            parent.Add(t);
            return t;
        }

        private void BindSlider(SerializedObject so, string propName, string label, string tooltip, VisualElement parent)
        {
            var p = so.FindProperty(propName);
            if (p == null) return;
            var s = new Slider(label, 0f, 1f) { showInputField = true, tooltip = tooltip };
            s.BindProperty(p);
            s.RegisterValueChangedCallback(_ =>
            {
                context.AudioSettings.ClampAllVolumes();
                EditorUtility.SetDirty(context.AudioSettings);
                onDirtyStateChanged?.Invoke();
            });
            parent.Add(s);
        }

        /// <summary>
        /// Isolated Editor preview playback. Never invokes DetectiveGameManager, MistakeCounterService,
        /// ConnectionManager, or DialogueReactionCoordinator.
        /// </summary>
        private void PreviewClip(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (previewHost == null)
            {
                previewHost = new GameObject("_InvestigationAudioPreviewHost")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                previewSource = previewHost.AddComponent<AudioSource>();
                previewSource.playOnAwake = false;
            }
            previewSource.Stop();
            previewSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void StopPreview()
        {
            if (previewSource != null)
                previewSource.Stop();
        }

        private static string DescribeBulkTarget(BulkAudioTarget target)
        {
            switch (target)
            {
                case BulkAudioTarget.AllConnectionOutcomes:
                    return "Affects: Correct Connection, Wrong Connection, Useless Connection";
                case BulkAudioTarget.CorrectAndWrong:
                    return "Affects: Correct Connection, Wrong Connection";
                case BulkAudioTarget.CorrectAndUseless:
                    return "Affects: Correct Connection, Useless Connection";
                case BulkAudioTarget.WrongAndUseless:
                    return "Affects: Wrong Connection, Useless Connection";
                default:
                    return "";
            }
        }

        private static VisualElement CreateSectionBox(string title)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = new Color(0.92f, 0.85f, 0.6f) } });
            return box;
        }
    }
}
