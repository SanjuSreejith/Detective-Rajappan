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
    public class SuspectDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action<ClueDefinitionSO> onNavigateToClue;

        private TextField searchField;
        private ListView suspectListView;
        private VisualElement inspectorContainer;
        private VisualElement previewContainer;
        private List<SuspectDefinitionSO> filteredSuspects = new List<SuspectDefinitionSO>();
        private SuspectDefinitionSO selectedSuspect;

        public SuspectDesignerView(
            InvestigationDesignerDataContext context,
            Action<ClueDefinitionSO> onNavigateToClue)
        {
            this.context = context;
            this.onNavigateToClue = onNavigateToClue;

            style.flexGrow = 1;
            BuildUI();
            RefreshList();
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 270, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // Left pane: searchable suspect list
            var leftPane = new VisualElement();
            leftPane.style.paddingLeft = 8;
            leftPane.style.paddingRight = 8;
            leftPane.style.paddingTop = 8;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
            topRow.Add(new Label("Suspects") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            var addBtn = new Button(() =>
            {
                var created = context.CreateBlankSuspect();
                RefreshList();
                SelectSuspect(created);
            })
            { text = "+ New Suspect" };
            topRow.Add(addBtn);
            leftPane.Add(topRow);

            searchField = new TextField { label = "" };
            searchField.tooltip = "Search suspects by ID or name";
            searchField.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(searchField);

            suspectListView = new ListView
            {
                fixedItemHeight = 42,
                selectionType = SelectionType.Single
            };
            suspectListView.style.flexGrow = 1;
            suspectListView.style.marginTop = 6;
            suspectListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var titleLbl = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold } };
                var boardBadge = new Label { name = "badge" };
                boardBadge.AddToClassList("id-badge-ok");
                row.Add(titleLbl);
                row.Add(boardBadge);
                return row;
            };
            suspectListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredSuspects.Count) return;
                var s = filteredSuspects[idx];
                el.Q<Label>("title").text = $"{s.suspectId}\n{s.displayName}";
                el.Q<Label>("badge").text = $"Board {s.boardIndex}";
            };
            suspectListView.selectionChanged += objs =>
            {
                var s = objs.FirstOrDefault() as SuspectDefinitionSO;
                SelectSuspect(s);
            };
            leftPane.Add(suspectListView);
            split.Add(leftPane);

            // Right pane: inspector + live profile preview + associated clues
            var rightSplit = new TwoPaneSplitView(1, 240, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorContainer = new ScrollView();
            inspectorContainer.style.flexGrow = 1;
            inspectorContainer.style.paddingLeft = 14;
            inspectorContainer.style.paddingRight = 14;
            inspectorContainer.style.paddingTop = 10;

            previewContainer = new ScrollView();
            previewContainer.style.paddingLeft = 10;
            previewContainer.style.paddingRight = 10;
            previewContainer.style.paddingTop = 10;
            previewContainer.style.backgroundColor = new Color(0.14f, 0.14f, 0.15f);

            rightSplit.Add(inspectorContainer);
            rightSplit.Add(previewContainer);
            split.Add(rightSplit);
        }

        public void RefreshList()
        {
            string q = (searchField?.value ?? "").Trim().ToLowerInvariant();
            filteredSuspects = context.AllSuspects.Where(s =>
                s != null && (string.IsNullOrEmpty(q)
                    || (!string.IsNullOrEmpty(s.suspectId) && s.suspectId.ToLowerInvariant().Contains(q))
                    || (!string.IsNullOrEmpty(s.displayName) && s.displayName.ToLowerInvariant().Contains(q)))).ToList();

            suspectListView.itemsSource = filteredSuspects;
            suspectListView.Rebuild();

            if (selectedSuspect == null && filteredSuspects.Count > 0)
            {
                suspectListView.SetSelection(0);
            }
            else
            {
                RebuildInspectorAndPreview();
            }
        }

        public void SelectSuspect(SuspectDefinitionSO suspect)
        {
            selectedSuspect = suspect;
            if (suspect != null)
            {
                int idx = filteredSuspects.IndexOf(suspect);
                if (idx >= 0 && suspectListView.selectedIndex != idx)
                    suspectListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildInspectorAndPreview();
        }

        private void RebuildInspectorAndPreview()
        {
            inspectorContainer.Clear();
            previewContainer.Clear();

            if (selectedSuspect == null)
            {
                inspectorContainer.Add(new Label("Select a suspect from the list to edit its profile, board index, and unlock conditions.")
                {
                    style = { color = new Color(0.65f, 0.65f, 0.65f), marginTop = 20 }
                });
                return;
            }

            // Validation warnings
            var warnings = context.ValidateSuspect(selectedSuspect);
            if (warnings.Count > 0)
            {
                var warnBox = new VisualElement();
                warnBox.AddToClassList("id-card-box");
                var warnBorder = new Color(0.9f, 0.7f, 0.25f);
                warnBox.style.borderTopColor = warnBorder;
                warnBox.style.borderBottomColor = warnBorder;
                warnBox.style.borderLeftColor = warnBorder;
                warnBox.style.borderRightColor = warnBorder;
                warnBox.Add(new Label("Validation Warnings") { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(1f, 0.82f, 0.4f) } });
                foreach (var w in warnings)
                    warnBox.Add(new Label($"• {w}") { style = { fontSize = 11 } });
                inspectorContainer.Add(warnBox);
            }

            // Header + Ping
            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
            headerRow.Add(new Label($"Suspect: {selectedSuspect.suspectId}").WithClass("id-pane-header"));
            headerRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedSuspect)) { text = "Ping Asset" });
            inspectorContainer.Add(headerRow);

            var so = new SerializedObject(selectedSuspect);
            AddBoundField(so, "suspectId", "Suspect ID");
            AddBoundField(so, "displayName", "Display Name");
            AddBoundField(so, "shortLabel", "Switcher Short Label");
            AddBoundField(so, "boardIndex", "Board Index (0..3)");
            AddBoundField(so, "boardTitle", "Board Title");
            AddBoundField(so, "portrait", "Portrait Sprite");
            AddBoundField(so, "portraitResourceName", "Portrait Resource Name");
            AddBoundField(so, "shortDescription", "Short Description");
            AddBoundField(so, "detailedBio", "Detailed Bio");
            AddBoundField(so, "discoveryLocation", "Discovery Location");
            AddBoundField(so, "detectiveNotes", "Detective Notes");
            AddBoundField(so, "startsUnlocked", "Starts Unlocked");
            AddBoundField(so, "manualUnlockAllowed", "Allow Manual Unlock");
            AddBoundField(so, "unlockThresholdPercent", "Legacy Unlock Threshold (%)");
            AddBoundField(so, "prerequisiteBoardIndices", "Prerequisite Board Indices");
            AddBoundField(so, "unlockLogicMode", "Unlock Condition Logic (All / Any)");
            AddBoundField(so, "unlockConditions", "Unlock Conditions");
            AddBoundField(so, "unlockDependencies", "Unlock Dependencies (Suspect IDs)");
            AddBoundField(so, "associatedStageIds", "Associated Stage IDs");
            AddBoundField(so, "unlockDiaryNarrative", "Unlock Diary Narrative");
            AddBoundField(so, "dialogueGroupIds", "Dialogue Group IDs");
            AddBoundField(so, "authoringStatus", "Authoring Status");

            // Associated clues section
            var assocCard = new VisualElement();
            assocCard.AddToClassList("id-card-box");
            assocCard.style.marginTop = 10;

            var associated = context.AllClues.Where(c =>
                c != null && !c.isSuspect &&
                (c.assignedSuspectId == selectedSuspect.suspectId || c.assignedBoardIndex == selectedSuspect.boardIndex)).ToList();

            assocCard.Add(new Label($"Associated Clues ({associated.Count})")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 }
            });

            if (associated.Count == 0)
            {
                assocCard.Add(new Label("No clues currently assigned to this suspect.") { style = { color = new Color(0.65f, 0.65f, 0.65f) } });
            }
            else
            {
                foreach (var clue in associated)
                {
                    var row = new VisualElement();
                    row.AddToClassList("id-list-item");
                    row.Add(new Label($"{clue.clueId} — {clue.displayName} [{clue.category}]") { style = { flexShrink = 1 } });
                    row.Add(new Button(() => onNavigateToClue?.Invoke(clue)) { text = "Inspect" });
                    assocCard.Add(row);
                }
            }
            inspectorContainer.Add(assocCard);

            // Associated Deductions & Dialogue Groups summary
            var dedList = context.AllDeductions.Where(d => d != null && d.targetSuspectId == selectedSuspect.suspectId).ToList();
            var dlgList = context.AllDialogueGroups.Where(g => g != null && g.associatedSuspectId == selectedSuspect.suspectId).ToList();
            var relBox = new VisualElement();
            relBox.AddToClassList("id-card-box");
            relBox.Add(new Label($"Associated Deductions ({dedList.Count}) & Dialogue Groups ({dlgList.Count})")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 }
            });
            foreach (var d in dedList)
                relBox.Add(new Label($"• Deduction: {d.deductionId} ({d.clueAId} ↔ {d.clueBId})") { style = { fontSize = 10.5f } });
            foreach (var g in dlgList)
                relBox.Add(new Label($"• Dialogue: {g.groupId} ({g.triggerType})") { style = { fontSize = 10.5f } });
            inspectorContainer.Add(relBox);

            BuildLivePreview(associated.Count);
        }

        private void AddBoundField(SerializedObject so, string propName, string label)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) return;
            var field = new PropertyField(prop, label);
            field.Bind(so);
            field.RegisterValueChangeCallback(_ =>
            {
                EditorUtility.SetDirty(selectedSuspect);
                BuildLivePreview(context.AllClues.Count(c =>
                    c != null && !c.isSuspect && c.assignedSuspectId == selectedSuspect.suspectId));
            });
            inspectorContainer.Add(field);
        }

        private void BuildLivePreview(int associatedCount)
        {
            previewContainer.Clear();
            previewContainer.Add(new Label("Live Suspect Profile Preview")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 }
            });

            var card = new VisualElement();
            card.AddToClassList("id-preview-card");
            card.style.width = 210;

            var img = new Image
            {
                sprite = selectedSuspect.portrait,
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = 140, height = 160, marginBottom = 6, backgroundColor = new Color(0.85f, 0.82f, 0.75f) }
            };
            card.Add(img);

            var nameStrip = new Label(string.IsNullOrEmpty(selectedSuspect.shortLabel) ? selectedSuspect.displayName : selectedSuspect.shortLabel)
            {
                style =
                {
                    color = new Color(0.08f, 0.08f, 0.08f),
                    unityFontStyleAndWeight = FontStyle.Bold,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    marginBottom = 4
                }
            };
            card.Add(nameStrip);

            var statusText = selectedSuspect.startsUnlocked
                ? "UNLOCKED BY DEFAULT"
                : $"LOCKED (Unlock ≥ {selectedSuspect.unlockThresholdPercent:0}%)";
            var statusLbl = new Label(statusText)
            {
                style =
                {
                    fontSize = 10,
                    color = selectedSuspect.startsUnlocked ? new Color(0.12f, 0.45f, 0.2f) : new Color(0.65f, 0.2f, 0.15f),
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 4
                }
            };
            card.Add(statusLbl);

            card.Add(new Label($"Board Index: {selectedSuspect.boardIndex} • Clues: {associatedCount}")
            {
                style = { fontSize = 10, color = new Color(0.25f, 0.22f, 0.18f), marginBottom = 6 }
            });

            card.Add(new Label(selectedSuspect.shortDescription ?? "")
            {
                style = { fontSize = 10, color = new Color(0.2f, 0.2f, 0.2f), whiteSpace = WhiteSpace.Normal }
            });

            previewContainer.Add(card);
        }
    }

    internal static class VisualElementExtensions
    {
        public static T WithClass<T>(this T el, string className) where T : VisualElement
        {
            el.AddToClassList(className);
            return el;
        }
    }
}
