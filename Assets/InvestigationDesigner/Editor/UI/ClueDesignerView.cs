using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    public class ClueDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;

        private TextField searchField;
        private DropdownField categoryFilter;
        private DropdownField suspectFilter;
        private DropdownField statusFilter;
        private ListView clueListView;
        private VisualElement inspectorContainer;
        private VisualElement previewContainer;

        private List<ClueDefinitionSO> filteredClues = new List<ClueDefinitionSO>();
        private ClueDefinitionSO selectedClue;

        public ClueDesignerView(InvestigationDesignerDataContext context)
        {
            this.context = context;
            style.flexGrow = 1;
            BuildUI();
            RefreshList();
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 310, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // Left pane: Prefab dropzone + Filters + Searchable Clue List
            var leftPane = new VisualElement();
            leftPane.style.paddingLeft = 8;
            leftPane.style.paddingRight = 8;
            leftPane.style.paddingTop = 8;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
            topRow.Add(new Label("Clues Browser") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            var newBtn = new Button(() =>
            {
                var created = context.CreateBlankClue();
                RefreshList();
                SelectClue(created);
            })
            { text = "+ New Clue" };
            topRow.Add(newBtn);
            leftPane.Add(topRow);

            // Prefab Drag & Drop Registration Zone
            var dropZone = new Label("Drop Existing Clue Prefab Here\nto Register / Link")
            {
                tooltip = "Drag any prefab from Assets/Clues/ to register it without modifying or renaming the prefab."
            };
            dropZone.AddToClassList("id-dropzone");
            dropZone.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (DragAndDrop.objectReferences.Any(o => o is GameObject))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    dropZone.AddToClassList("id-dropzone-active");
                }
            });
            dropZone.RegisterCallback<DragLeaveEvent>(_ => dropZone.RemoveFromClassList("id-dropzone-active"));
            dropZone.RegisterCallback<DragPerformEvent>(_ =>
            {
                dropZone.RemoveFromClassList("id-dropzone-active");
                var prefabs = DragAndDrop.objectReferences.OfType<GameObject>().ToList();
                if (prefabs.Count > 0)
                {
                    DragAndDrop.AcceptDrag();
                    ClueDefinitionSO last = null;
                    foreach (var p in prefabs)
                        last = context.RegisterPrefab(p);
                    RefreshList();
                    if (last != null) SelectClue(last);
                }
            });
            leftPane.Add(dropZone);

            // Quick Prefab ObjectField
            var prefabPicker = new ObjectField("Register Prefab")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false
            };
            prefabPicker.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue is GameObject go)
                {
                    var registered = context.RegisterPrefab(go);
                    prefabPicker.SetValueWithoutNotify(null);
                    RefreshList();
                    if (registered != null) SelectClue(registered);
                }
            });
            leftPane.Add(prefabPicker);

            // Search & Filters
            searchField = new TextField { label = "" };
            searchField.tooltip = "Search by Clue ID, Display Name, Tag, or Discovery Location";
            searchField.style.marginTop = 6;
            searchField.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(searchField);

            var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            categoryFilter = new DropdownField(new List<string> { "All Categories", "MainClue (MC)", "Clue (C)", "Useless (UC)", "Suspect" }, 0);
            categoryFilter.style.flexGrow = 1;
            categoryFilter.RegisterValueChangedCallback(_ => RefreshList());

            statusFilter = new DropdownField(new List<string> { "All Status", "Complete", "Needs Authoring" }, 0);
            statusFilter.style.flexGrow = 1;
            statusFilter.RegisterValueChangedCallback(_ => RefreshList());

            filterRow.Add(categoryFilter);
            filterRow.Add(statusFilter);
            leftPane.Add(filterRow);

            suspectFilter = new DropdownField(BuildSuspectFilterChoices(), 0);
            suspectFilter.style.marginTop = 4;
            suspectFilter.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(suspectFilter);

            clueListView = new ListView
            {
                fixedItemHeight = 40,
                selectionType = SelectionType.Single
            };
            clueListView.style.flexGrow = 1;
            clueListView.style.marginTop = 6;
            clueListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(title);
                row.Add(badge);
                return row;
            };
            clueListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredClues.Count) return;
                var c = filteredClues[idx];
                string disp = string.IsNullOrEmpty(c.displayName) ? "(Needs Name)" : c.displayName;
                el.Q<Label>("title").text = $"{c.clueId}\n{disp}";
                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-warning");
                badge.RemoveFromClassList("id-badge-ok");
                if (c.authoringStatus == AuthoringStatus.NeedsAuthoring)
                {
                    badge.text = "DRAFT";
                    badge.AddToClassList("id-badge-warning");
                }
                else
                {
                    badge.text = c.category.ToString();
                    badge.AddToClassList("id-badge-ok");
                }
            };
            clueListView.selectionChanged += objs =>
            {
                var c = objs.FirstOrDefault() as ClueDefinitionSO;
                SelectClue(c);
            };
            leftPane.Add(clueListView);
            split.Add(leftPane);

            // Right pane: Full Clue Inspector + Live Card Preview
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

        private List<string> BuildSuspectFilterChoices()
        {
            var list = new List<string> { "ALL", "UNASSIGNED" };
            foreach (var s in context.AllSuspects)
            {
                if (s != null && !string.IsNullOrEmpty(s.suspectId))
                    list.Add(s.suspectId);
            }
            return list;
        }

        public void RefreshList()
        {
            if (suspectFilter != null)
            {
                string prev = suspectFilter.value;
                var choices = BuildSuspectFilterChoices();
                suspectFilter.choices = choices;
                if (!choices.Contains(prev)) suspectFilter.SetValueWithoutNotify("ALL");
            }

            filteredClues = context.FilterClues(
                searchField?.value,
                categoryFilter?.index ?? 0,
                suspectFilter?.value ?? "ALL",
                statusFilter?.index ?? 0);

            clueListView.itemsSource = filteredClues;
            clueListView.Rebuild();

            if (selectedClue == null && filteredClues.Count > 0)
            {
                clueListView.SetSelection(0);
            }
            else
            {
                RebuildInspectorAndPreview();
            }
        }

        public void SelectClue(ClueDefinitionSO clue)
        {
            selectedClue = clue;
            if (clue != null)
            {
                int idx = filteredClues.IndexOf(clue);
                if (idx >= 0 && clueListView.selectedIndex != idx)
                    clueListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildInspectorAndPreview();
        }

        private void RebuildInspectorAndPreview()
        {
            inspectorContainer.Clear();
            previewContainer.Clear();

            if (selectedClue == null)
            {
                inspectorContainer.Add(new Label("Select a clue or drag an existing clue prefab into the drop zone to configure its properties.")
                {
                    style = { color = new Color(0.65f, 0.65f, 0.65f), marginTop = 20 }
                });
                return;
            }

            // Validation warnings
            var warnings = context.ValidateClue(selectedClue);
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
            headerRow.Add(new Label($"Clue: {selectedClue.clueId}").WithClass("id-pane-header"));
            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            btnRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedClue)) { text = "Ping SO" });
            if (selectedClue.worldPrefab != null)
                btnRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedClue.worldPrefab)) { text = "Ping Prefab" });
            headerRow.Add(btnRow);
            inspectorContainer.Add(headerRow);

            var so = new SerializedObject(selectedClue);

            // Bind every editable property from ClueDefinitionSO
            AddBoundField(so, "clueId", "Clue ID");
            AddBoundField(so, "displayName", "Display Name");
            AddBoundField(so, "category", "Category (MC / C / UC)");
            AddBoundField(so, "clueTag", "Clue Tag");
            AddBoundField(so, "isMainClue", "Is Main Clue (MC)");
            AddBoundField(so, "isUseless", "Is Useless (UC)");
            AddBoundField(so, "isSuspect", "Is Suspect");

            AddBoundField(so, "shortDescription", "Short Description");
            AddBoundField(so, "detailedTranscript", "Detailed Transcript");
            AddBoundField(so, "discoveryLocation", "Discovery Location");
            AddBoundField(so, "detectiveNotes", "Detective Notes");

            AddBoundField(so, "artwork", "Artwork Sprite");
            AddBoundField(so, "artworkResourceName", "Artwork Resource Name");
            AddBoundField(so, "worldPrefab", "World Prefab");

            // Ownership & Cross-Suspect Visibility
            var visBox = new VisualElement();
            visBox.AddToClassList("id-card-box");
            visBox.style.marginTop = 8;
            visBox.Add(new Label("Ownership & Board Visibility") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });
            inspectorContainer.Add(visBox);

            AddBoundField(so, "assignedSuspectId", "Original Owner (Suspect ID)", visBox);
            AddBoundField(so, "assignedBoardIndex", "Owner Board Index (0..3)", visBox);

            // Explicit Visibility Mode Dropdown (Use Case Default / Assigned Suspect Only / Show On All Suspect Boards)
            var visChoices = new List<string>
            {
                "Use Case Default",
                "Assigned Suspect Only",
                "Show On All Suspect Boards"
            };
            int visIdx = System.Enum.IsDefined(typeof(ClueVisibilityOverride), selectedClue.visibilityOverride)
                ? (int)selectedClue.visibilityOverride
                : 0;
            var visDropdown = new DropdownField("Visibility Mode", visChoices, visIdx);
            visDropdown.RegisterValueChangedCallback(evt =>
            {
                int newIdx = visChoices.IndexOf(evt.newValue);
                if (newIdx >= 0)
                {
                    Undo.RecordObject(selectedClue, "Change Clue Visibility Mode");
                    selectedClue.visibilityOverride = (ClueVisibilityOverride)newIdx;
                    EditorUtility.SetDirty(selectedClue);
                    RebuildInspectorAndPreview();
                }
            });
            visBox.Add(visDropdown);

            // Read-only Visibility Diagnostics Summary
            var suspectMap = context.AllSuspects
                .Where(s => s != null && !string.IsNullOrEmpty(s.suspectId))
                .GroupBy(s => s.suspectId)
                .ToDictionary(g => g.Key, g => g.First());

            EffectiveClueVisibility effVis = ClueVisibilityService.ResolveEffectiveVisibility(selectedClue, context.ActiveCase);
            string ownerText = string.IsNullOrEmpty(selectedClue.assignedSuspectId)
                ? "(None)"
                : selectedClue.assignedSuspectId;

            SuspectDefinitionSO ownerSuspect = null;
            if (!string.IsNullOrEmpty(selectedClue.assignedSuspectId))
                suspectMap.TryGetValue(selectedClue.assignedSuspectId, out ownerSuspect);

            string ownerUnlockText = ownerSuspect == null
                ? "Unknown (No matching SuspectDefinitionSO)"
                : (ownerSuspect.startsUnlocked
                    ? "Unlocked by Default"
                    : $"Locked Initially (Unlocks at ≥ {ownerSuspect.unlockThresholdPercent:0}%)");

            var eligibleBoards = ClueVisibilityService.GetEligibleBoardsForClue(
                selectedClue, context.ActiveCase, context.AllSuspects, suspectMap);
            string boardsListText = eligibleBoards.Count == 0
                ? "None"
                : string.Join(", ", eligibleBoards.Select(b =>
                    $"Board {b.boardIndex} ({b.suspectId}{(b.startsUnlocked ? "" : " [Locked]")})"));

            bool isDiscoveredNow = IsClueDiscoveredInPrefs(selectedClue.clueId);

            visBox.Add(new Label($"• Original Owner: {ownerText}") { style = { fontSize = 11, marginTop = 4 } });
            visBox.Add(new Label($"• Effective Visibility: {(effVis == EffectiveClueVisibility.ShowOnAllSuspectBoards ? "Show On All Suspect Boards" : "Assigned Suspect Only")}") { style = { fontSize = 11 } });
            visBox.Add(new Label($"• Eligible Boards: {boardsListText}") { style = { fontSize = 11, whiteSpace = WhiteSpace.Normal } });
            visBox.Add(new Label($"• Currently Discovered (PlayerPrefs): {(isDiscoveredNow ? "Yes" : "No")}") { style = { fontSize = 11 } });
            visBox.Add(new Label($"• Owner Board Unlock State: {ownerUnlockText}") { style = { fontSize = 11 } });

            if (effVis == EffectiveClueVisibility.ShowOnAllSuspectBoards)
            {
                var sharedWarn = new Label("Shared visibility does not change clue ownership or deduction correctness.");
                sharedWarn.AddToClassList("id-badge-warning");
                sharedWarn.style.marginTop = 6;
                sharedWarn.style.whiteSpace = WhiteSpace.Normal;
                visBox.Add(sharedWarn);
            }

            // Board, Discovery & Connection Settings
            AddBoundField(so, "discoveryRequirementNote", "Discovery Requirements");
            AddBoundField(so, "canConnectToAnyPin", "Can Connect To Any Pin");
            AddBoundField(so, "defaultBoardPosition", "Default Board Position");
            AddBoundField(so, "dialogueEventGroupIds", "Dialogue Event Group IDs");
            AddBoundField(so, "authoringStatus", "Authoring Status");
            AddBoundField(so, "authoringNotes", "Authoring Notes");

            BuildLivePreview();
        }

        private void AddBoundField(SerializedObject so, string propName, string label, VisualElement parent = null)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) return;
            var field = new PropertyField(prop, label);
            field.Bind(so);
            field.RegisterValueChangeCallback(_ =>
            {
                EditorUtility.SetDirty(selectedClue);
                BuildLivePreview();
            });
            (parent ?? inspectorContainer).Add(field);
        }

        private void BuildLivePreview()
        {
            previewContainer.Clear();
            previewContainer.Add(new Label("Live Clue Card Preview")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 }
            });

            var card = new VisualElement();
            card.AddToClassList("id-preview-card");
            card.style.width = 210;

            // Pushpin visual
            var pinDot = new VisualElement
            {
                style =
                {
                    width = 16, height = 16, borderTopLeftRadius = 8, borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    backgroundColor = new Color(0.85f, 0.14f, 0.14f),
                    marginBottom = 4
                }
            };
            card.Add(pinDot);

            var img = new Image
            {
                sprite = selectedClue.artwork,
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = 140, height = 140, marginBottom = 6, backgroundColor = new Color(0.85f, 0.82f, 0.75f) }
            };
            card.Add(img);

            card.Add(new Label(string.IsNullOrEmpty(selectedClue.displayName) ? selectedClue.clueId : selectedClue.displayName)
            {
                style =
                {
                    color = new Color(0.08f, 0.08f, 0.08f),
                    unityFontStyleAndWeight = FontStyle.Bold,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    whiteSpace = WhiteSpace.Normal,
                    marginBottom = 4
                }
            });

            EffectiveClueVisibility effVis = ClueVisibilityService.ResolveEffectiveVisibility(selectedClue, context.ActiveCase);
            string visLabel = effVis == EffectiveClueVisibility.ShowOnAllSuspectBoards
                ? $"SHARED ALL BOARDS (Owner: {(string.IsNullOrEmpty(selectedClue.assignedSuspectId) ? "None" : selectedClue.assignedSuspectId)})"
                : $"OWNER ONLY ({(string.IsNullOrEmpty(selectedClue.assignedSuspectId) ? "Unassigned" : selectedClue.assignedSuspectId)})";
            card.Add(new Label($"{selectedClue.category} • {visLabel}")
            {
                style = { fontSize = 9.5f, color = new Color(0.35f, 0.25f, 0.15f), unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 }
            });

            card.Add(new Label(selectedClue.shortDescription ?? "")
            {
                style = { fontSize = 10, color = new Color(0.2f, 0.2f, 0.2f), whiteSpace = WhiteSpace.Normal }
            });

            previewContainer.Add(card);
        }

        private static bool IsClueDiscoveredInPrefs(string clueId)
        {
            if (string.IsNullOrEmpty(clueId)) return false;
            string saved = PlayerPrefs.GetString("DiscoveredClues_Save", "");
            if (string.IsNullOrEmpty(saved)) return false;
            string[] parts = saved.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == clueId) return true;
            }
            return false;
        }
    }
}
