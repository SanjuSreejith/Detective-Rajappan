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
    /// Unified Phase 7 + Phase 8 Dialogue Designer inside InvestigationDesignerWindow.
    /// Tabs:
    /// 1) Reaction Groups & Mistake/Idle Config
    /// 2) Dialogue Arrays & Entry Authoring
    /// 3) Playback Debugger (Queue, History, Cooldowns, Rejections/Cancellations)
    /// </summary>
    public class DialogueReactionDesignerView : VisualElement
    {
        private enum SubTab
        {
            Groups = 0,
            Arrays = 1,
            Debugger = 2
        }

        private readonly InvestigationDesignerDataContext context;
        private readonly Action onDirtyStateChanged;

        private SubTab activeTab = SubTab.Groups;
        private VisualElement tabContentHost;
        private Button groupsTabBtn;
        private Button arraysTabBtn;
        private Button debuggerTabBtn;

        // Groups sub-tab controls
        private TextField searchField;
        private DropdownField suspectFilter;
        private DropdownField eventTypeFilter;
        private Label countLabel;
        private ListView groupListView;
        private ScrollView inspectorScroll;
        private ScrollView previewScroll;
        private List<DialogueGroupSO> filteredGroups = new List<DialogueGroupSO>();
        private DialogueGroupSO selectedGroup;

        // Arrays sub-tab controls
        private TextField arraySearchField;
        private DropdownField arrayModeFilter;
        private DropdownField arrayRepeatFilter;
        private Label arrayCountLabel;
        private ListView arrayListView;
        private ScrollView arrayInspectorScroll;
        private ScrollView arrayPreviewScroll;
        private List<DialogueArraySO> filteredArrays = new List<DialogueArraySO>();
        private DialogueArraySO selectedArray;
        private readonly DialoguePlaybackHistory editorTestHistory = new DialoguePlaybackHistory();
        private readonly DialogueArraySelector editorTestSelector = new DialogueArraySelector();
        private readonly List<string> arrayTestLog = new List<string>();

        // Preview simulation state
        private DialogueTriggerType previewEvent = DialogueTriggerType.IncorrectConnection;
        private string previewSuspectId = "";
        private int previewMistakeCount = 1;
        private bool previewStoryActive = false;

        public DialogueReactionDesignerView(
            InvestigationDesignerDataContext context,
            Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;
            style.flexDirection = FlexDirection.Column;

            BuildSubTabBar();
            tabContentHost = new VisualElement { style = { flexGrow = 1 } };
            Add(tabContentHost);

            SwitchSubTab(SubTab.Groups);
        }

        private void BuildSubTabBar()
        {
            var bar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 10, paddingRight = 10, paddingTop = 6, paddingBottom = 6,
                    backgroundColor = new Color(0.16f, 0.16f, 0.18f),
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(0.26f, 0.26f, 0.28f)
                }
            };

            groupsTabBtn = new Button(() => SwitchSubTab(SubTab.Groups)) { text = "Reaction Groups & Config" };
            arraysTabBtn = new Button(() => SwitchSubTab(SubTab.Arrays)) { text = "Dialogue Arrays & Entries" };
            debuggerTabBtn = new Button(() => SwitchSubTab(SubTab.Debugger)) { text = "Playback Debugger" };

            bar.Add(groupsTabBtn);
            bar.Add(arraysTabBtn);
            bar.Add(debuggerTabBtn);
            Add(bar);
        }

        private void SwitchSubTab(SubTab tab)
        {
            activeTab = tab;
            tabContentHost.Clear();

            groupsTabBtn.style.backgroundColor = tab == SubTab.Groups ? new Color(0.28f, 0.38f, 0.52f) : StyleKeyword.Null;
            arraysTabBtn.style.backgroundColor = tab == SubTab.Arrays ? new Color(0.28f, 0.38f, 0.52f) : StyleKeyword.Null;
            debuggerTabBtn.style.backgroundColor = tab == SubTab.Debugger ? new Color(0.28f, 0.38f, 0.52f) : StyleKeyword.Null;

            switch (tab)
            {
                case SubTab.Groups:
                    BuildGroupsTab();
                    RefreshList();
                    if (filteredGroups.Count > 0 && selectedGroup == null)
                        SelectGroup(filteredGroups[0]);
                    else
                        RebuildInspectorAndPreview();
                    break;

                case SubTab.Arrays:
                    BuildArraysTab();
                    RefreshArrayList();
                    if (filteredArrays.Count > 0 && selectedArray == null)
                        SelectArray(filteredArrays[0]);
                    else
                        RebuildArrayInspectorAndPreview();
                    break;

                case SubTab.Debugger:
                    BuildDebuggerTab();
                    break;
            }
        }

        // ============================================================
        // TAB 1: REACTION GROUPS, MISTAKE CONFIG & IDLE CONFIG
        // ============================================================

        private void BuildGroupsTab()
        {
            var split = new TwoPaneSplitView(0, 320, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            tabContentHost.Add(split);

            var leftPane = new VisualElement();
            leftPane.style.paddingLeft = 8;
            leftPane.style.paddingRight = 8;
            leftPane.style.paddingTop = 8;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            topRow.Add(new Label("Reaction Groups") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            topRow.Add(new Button(() =>
            {
                var created = context.CreateBlankDialogueGroup();
                RefreshList();
                SelectGroup(created);
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Group" });
            leftPane.Add(topRow);

            searchField = new TextField { label = "" };
            searchField.tooltip = "Search by Group ID, Group Title, or Suspect ID";
            searchField.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(searchField);

            var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            suspectFilter = new DropdownField(BuildSuspectFilterChoices(), 0);
            suspectFilter.style.flexGrow = 1;
            suspectFilter.RegisterValueChangedCallback(_ => RefreshList());

            eventTypeFilter = new DropdownField(BuildEventFilterChoices(), 0);
            eventTypeFilter.style.flexGrow = 1;
            eventTypeFilter.RegisterValueChangedCallback(_ => RefreshList());

            filterRow.Add(suspectFilter);
            filterRow.Add(eventTypeFilter);
            leftPane.Add(filterRow);

            countLabel = new Label("") { style = { fontSize = 10.5f, color = new Color(0.68f, 0.68f, 0.7f), marginTop = 4, marginBottom = 2 } };
            leftPane.Add(countLabel);

            groupListView = new ListView
            {
                fixedItemHeight = 44,
                selectionType = SelectionType.Single
            };
            groupListView.style.flexGrow = 1;
            groupListView.style.marginTop = 4;
            groupListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 4, paddingRight = 6 } };
                var enabledToggle = new Toggle { name = "enabled-toggle", style = { marginRight = 4 } };
                enabledToggle.RegisterValueChangedCallback(evt =>
                {
                    if (enabledToggle.userData is DialogueGroupSO target && target.enabled != evt.newValue)
                    {
                        Undo.RecordObject(target, "Toggle Reaction Group Enabled");
                        target.enabled = evt.newValue;
                        EditorUtility.SetDirty(target);
                        RebuildInspectorAndPreview();
                        onDirtyStateChanged?.Invoke();
                    }
                });
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(enabledToggle);
                row.Add(title);
                row.Add(badge);
                return row;
            };
            groupListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredGroups.Count) return;
                var grp = filteredGroups[idx];
                string disp = string.IsNullOrEmpty(grp.groupName) ? grp.groupId : grp.groupName;
                string scopeTag = string.IsNullOrEmpty(grp.associatedSuspectId) ? "Global" : grp.associatedSuspectId;
                el.Q<Label>("title").text = $"{grp.groupId} — {disp}\n{scopeTag} • {grp.triggerType}";

                var toggle = el.Q<Toggle>("enabled-toggle");
                toggle.userData = grp;
                toggle.SetValueWithoutNotify(grp.enabled);

                int entryCount = grp.GetEffectiveEntryCount();
                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-ok");
                badge.RemoveFromClassList("id-badge-warning");
                badge.text = $"{entryCount} line{(entryCount == 1 ? "" : "s")}";
                badge.AddToClassList(grp.enabled && entryCount > 0 ? "id-badge-ok" : "id-badge-warning");
            };
            groupListView.selectionChanged += objs =>
            {
                var g = objs.FirstOrDefault() as DialogueGroupSO;
                SelectGroup(g);
            };
            leftPane.Add(groupListView);
            split.Add(leftPane);

            var rightSplit = new TwoPaneSplitView(1, 290, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorScroll = new ScrollView();
            inspectorScroll.style.flexGrow = 1;
            inspectorScroll.style.paddingLeft = 14;
            inspectorScroll.style.paddingRight = 14;
            inspectorScroll.style.paddingTop = 10;

            previewScroll = new ScrollView();
            previewScroll.style.paddingLeft = 10;
            previewScroll.style.paddingRight = 10;
            previewScroll.style.paddingTop = 10;
            previewScroll.style.backgroundColor = new Color(0.14f, 0.14f, 0.15f);

            rightSplit.Add(inspectorScroll);
            rightSplit.Add(previewScroll);
            split.Add(rightSplit);
        }

        private List<string> BuildSuspectFilterChoices()
        {
            var list = new List<string> { "ALL", "GLOBAL" };
            foreach (var s in context.AllSuspects)
            {
                if (s != null && !string.IsNullOrEmpty(s.suspectId))
                    list.Add(s.suspectId);
            }
            return list;
        }

        private static List<string> BuildEventFilterChoices()
        {
            var list = new List<string> { "All Events" };
            foreach (DialogueTriggerType val in Enum.GetValues(typeof(DialogueTriggerType)))
                list.Add(val.ToString());
            return list;
        }

        public void RefreshList()
        {
            if (activeTab == SubTab.Arrays)
            {
                RefreshArrayList();
                return;
            }
            if (activeTab == SubTab.Debugger)
            {
                BuildDebuggerTab();
                return;
            }
            if (groupListView == null) return;

            if (suspectFilter != null)
            {
                string prev = suspectFilter.value;
                var choices = BuildSuspectFilterChoices();
                suspectFilter.choices = choices;
                if (!choices.Contains(prev)) suspectFilter.SetValueWithoutNotify("ALL");
            }

            filteredGroups = context.FilterDialogueGroups(
                searchField?.value,
                suspectFilter?.value ?? "ALL",
                eventTypeFilter?.index ?? 0);

            int enabledCount = context.AllDialogueGroups.Count(g => g != null && g.enabled);
            if (countLabel != null)
                countLabel.text = $"Showing {filteredGroups.Count} of {context.AllDialogueGroups.Count} groups ({enabledCount} enabled)";

            groupListView.itemsSource = filteredGroups;
            groupListView.Rebuild();

            if (selectedGroup != null)
            {
                int idx = filteredGroups.IndexOf(selectedGroup);
                if (idx >= 0) groupListView.SetSelectionWithoutNotify(new[] { idx });
            }
        }

        public void SelectGroup(DialogueGroupSO group)
        {
            selectedGroup = group;
            if (groupListView != null && group != null)
            {
                int idx = filteredGroups.IndexOf(group);
                if (idx >= 0) groupListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildInspectorAndPreview();
        }

        public void RebuildInspectorAndPreview()
        {
            if (activeTab != SubTab.Groups || inspectorScroll == null || previewScroll == null)
                return;

            inspectorScroll.Clear();
            previewScroll.Clear();

            if (selectedGroup == null)
            {
                inspectorScroll.Add(new Label("Select a DialogueGroupSO from the left browser or click '+ New Group' to author reaction rules.")
                {
                    style = { color = new Color(0.68f, 0.68f, 0.68f), marginBottom = 12 }
                });
            }
            else
            {
                BuildGroupInspector(selectedGroup);
            }

            BuildMistakeConfigPanel();
            BuildIdleConfigPanel();
            BuildPreviewPanel();
        }

        private VisualElement CreateSectionBox(string title)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = new Color(0.92f, 0.85f, 0.6f) } });
            return box;
        }

        private void BuildGroupInspector(DialogueGroupSO grp)
        {
            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            headerRow.Add(new Label($"Reaction Group: {grp.groupId}").WithClass("id-pane-header"));

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            if (context.ActiveCase != null && context.ActiveCase.dialogueGroups != null && !context.ActiveCase.dialogueGroups.Contains(grp))
            {
                btnRow.Add(new Button(() =>
                {
                    Undo.RecordObject(context.ActiveCase, "Add DialogueGroup To Active Case");
                    context.ActiveCase.dialogueGroups.Add(grp);
                    EditorUtility.SetDirty(context.ActiveCase);
                    BuildPreviewPanel();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "Add To Case" });
            }
            btnRow.Add(new Button(() => EditorGUIUtility.PingObject(grp)) { text = "Ping SO" });
            headerRow.Add(btnRow);
            inspectorScroll.Add(headerRow);

            var so = new SerializedObject(grp);

            void BindGrp(string propName, string label, VisualElement parent)
            {
                var p = so.FindProperty(propName);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(so);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(grp);
                    RefreshList();
                    BuildPreviewPanel();
                    onDirtyStateChanged?.Invoke();
                });
                parent.Add(f);
            }

            var idBox = CreateSectionBox("1. Reaction Group Identity & Scoping");
            BindGrp("enabled", "Enabled", idBox);
            BindGrp("groupId", "Group ID", idBox);
            BindGrp("groupName", "Group Title", idBox);
            BindGrp("associatedSuspectId", "Associated Suspect ID (Empty = Global)", idBox);

            var suspectChoices = new List<string> { "(Global - Any Suspect)" };
            suspectChoices.AddRange(context.AllSuspects.Where(s => s != null && !string.IsNullOrEmpty(s.suspectId)).Select(s => s.suspectId));
            int suspIdx = string.IsNullOrEmpty(grp.associatedSuspectId) ? 0 : Mathf.Max(0, suspectChoices.IndexOf(grp.associatedSuspectId));
            var suspDrop = new DropdownField("Quick Pick Suspect Scope", suspectChoices, suspIdx);
            suspDrop.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(grp, "Set Reaction Group Suspect");
                grp.associatedSuspectId = suspDrop.index <= 0 ? "" : evt.newValue;
                EditorUtility.SetDirty(grp);
                RefreshList();
                RebuildInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            });
            idBox.Add(suspDrop);
            inspectorScroll.Add(idBox);

            var triggerBox = CreateSectionBox("2. Trigger Events, Priority, Queue & Interruption");
            BindGrp("triggerType", "Primary Trigger Event", triggerBox);
            BindGrp("applicableEventTypes", "Applicable Event Types", triggerBox);
            BindGrp("mistakeThreshold", "Mistake Threshold (0 = Any / Non-Threshold)", triggerBox);
            BindGrp("priority", "Selection Priority (Higher Wins Within Tier)", triggerBox);
            BindGrp("defaultPriority", "Priority Category", triggerBox);
            BindGrp("interruptionPolicy", "Interruption Policy", triggerBox);
            BindGrp("canBeInterrupted", "Can Be Interrupted", triggerBox);
            BindGrp("allowMultipleLines", "Play Multiple Lines Sequentially", triggerBox);
            BindGrp("lineIntervalSeconds", "Interval Between Lines (s)", triggerBox);
            BindGrp("maxQueueWaitSeconds", "Max Queue Wait Expiration (s)", triggerBox);
            BindGrp("surviveSuspectSwitch", "Survive Suspect Switch", triggerBox);
            BindGrp("cancelOnBoardClose", "Cancel On Board Close", triggerBox);
            BindGrp("idleEligible", "Idle Eligible", triggerBox);
            BindGrp("playOncePerSession", "Play Once Per Session", triggerBox);
            BindGrp("groupCooldownSeconds", "Group Cooldown (s)", triggerBox);
            BindGrp("perSuspectCooldownSeconds", "Per-Suspect Cooldown (s)", triggerBox);
            BindGrp("perEventCooldownSeconds", "Per-Event Cooldown (s)", triggerBox);
            BindGrp("minDialogueIntervalSeconds", "Min Global Interval (s)", triggerBox);
            BindGrp("responseDelaySeconds", "Response Delay (s)", triggerBox);
            BindGrp("conditions", "Investigation Conditions", triggerBox);
            inspectorScroll.Add(triggerBox);

            var entriesBox = CreateSectionBox("3. Direct Entries & Referenced Dialogue Arrays");
            var btnBar = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            btnBar.Add(new Button(() =>
            {
                context.CreateDialogueEntryForGroup(grp);
                RefreshList();
                RebuildInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Direct Entry" });
            btnBar.Add(new Button(() =>
            {
                var arr = context.CreateBlankDialogueArray();
                Undo.RecordObject(grp, "Link Dialogue Array to Group");
                grp.arrays.Add(arr);
                EditorUtility.SetDirty(grp);
                selectedArray = arr;
                SwitchSubTab(SubTab.Arrays);
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Linked Array" });
            entriesBox.Add(btnBar);

            BindGrp("entries", "Direct Dialogue Entry References", entriesBox);
            BindGrp("arrays", "Linked Dialogue Arrays", entriesBox);
            inspectorScroll.Add(entriesBox);
        }

        private void BuildMistakeConfigPanel()
        {
            var cfgBox = CreateSectionBox("4. Case Mistake Counter Configuration");

            if (context.ActiveCase == null)
            {
                cfgBox.Add(new Label("Assign an Active Case to configure mistake counting, reset policies, and thresholds.")
                {
                    style = { color = new Color(0.75f, 0.75f, 0.75f) }
                });
                inspectorScroll.Add(cfgBox);
                return;
            }

            if (context.ActiveCase.mistakeConfig == null)
                context.ActiveCase.mistakeConfig = new MistakeTrackingConfig();

            var caseSo = new SerializedObject(context.ActiveCase);

            void BindMistakeProp(string subPropName, string label)
            {
                var p = caseSo.FindProperty($"mistakeConfig.{subPropName}");
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(caseSo);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(context.ActiveCase);
                    BuildPreviewPanel();
                    onDirtyStateChanged?.Invoke();
                });
                cfgBox.Add(f);
            }

            BindMistakeProp("scope", "Counting Scope");
            BindMistakeProp("countingBehavior", "Repeated Pair Behaviour");
            BindMistakeProp("repeatedPairCooldownSeconds", "Repeated Pair Cooldown (s)");
            BindMistakeProp("resetOnSuspectSwitch", "Reset On Suspect Switch");
            BindMistakeProp("resetOnCaseSwitch", "Reset On Case Switch");
            BindMistakeProp("resetOnBoardReopen", "Reset On Board Reopen");
            BindMistakeProp("resetOnInvestigationRestart", "Reset On Investigation Restart");
            BindMistakeProp("persistAcrossSessions", "Persist Across Sessions (ID_MistakeState_v1)");
            BindMistakeProp("duplicateEventSuppressionSeconds", "Duplicate Event Suppression Window (s)");
            BindMistakeProp("thresholds", "Mistake Threshold Rules");
            BindMistakeProp("perSuspectOverrides", "Per-Suspect Threshold Overrides");
            inspectorScroll.Add(cfgBox);
        }

        private void BuildIdleConfigPanel()
        {
            var idleBox = CreateSectionBox("5. Case Queue & Idle Dialogue Scheduler Configuration");
            if (context.ActiveCase == null)
            {
                idleBox.Add(new Label("Assign an Active Case to configure queue capacity & idle dialogue."));
                inspectorScroll.Add(idleBox);
                return;
            }

            if (context.ActiveCase.idleDialogueConfig == null)
                context.ActiveCase.idleDialogueConfig = new IdleDialogueConfig();

            var caseSo = new SerializedObject(context.ActiveCase);
            void BindCaseProp(string propPath, string label)
            {
                var p = caseSo.FindProperty(propPath);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(caseSo);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(context.ActiveCase);
                    onDirtyStateChanged?.Invoke();
                });
                idleBox.Add(f);
            }

            BindCaseProp("maxReactionQueueCapacity", "Max Reaction Queue Capacity");
            BindCaseProp("idleDialogueConfig.enabled", "Enable Idle Dialogue");
            BindCaseProp("idleDialogueConfig.initialIdleDelaySeconds", "Initial Idle Delay (s)");
            BindCaseProp("idleDialogueConfig.minIdleIntervalSeconds", "Min Idle Interval (s)");
            BindCaseProp("idleDialogueConfig.maxIdleIntervalSeconds", "Max Idle Interval (s)");
            BindCaseProp("idleDialogueConfig.idleCooldownSeconds", "Idle Cooldown (s)");
            BindCaseProp("idleDialogueConfig.maxIdleReactionsPerSession", "Max Idle Reactions Per Session");
            BindCaseProp("idleDialogueConfig.defaultIdleGroupId", "Default Idle Group ID");
            BindCaseProp("idleDialogueConfig.perSuspectIdleGroups", "Per-Suspect Idle Groups");
            inspectorScroll.Add(idleBox);
        }

        private void BuildPreviewPanel()
        {
            previewScroll.Clear();

            previewScroll.Add(new Label("Reaction Preview & Precedence")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 8 }
            });

            var simBox = CreateSectionBox("Simulate Context");

            var eventChoices = Enum.GetNames(typeof(DialogueTriggerType)).ToList();
            var eventDrop = new DropdownField("Event Type", eventChoices, Math.Max(0, eventChoices.IndexOf(previewEvent.ToString())));
            eventDrop.RegisterValueChangedCallback(evt =>
            {
                if (Enum.TryParse(evt.newValue, out DialogueTriggerType parsed))
                {
                    previewEvent = parsed;
                    BuildPreviewPanel();
                }
            });
            simBox.Add(eventDrop);

            var suspectChoices = new List<string> { "(None / Any)" };
            suspectChoices.AddRange(context.AllSuspects.Where(s => s != null && !string.IsNullOrEmpty(s.suspectId)).Select(s => s.suspectId));
            int suspIdx = string.IsNullOrEmpty(previewSuspectId) ? 0 : Math.Max(0, suspectChoices.IndexOf(previewSuspectId));
            var suspDrop = new DropdownField("Active Suspect", suspectChoices, suspIdx);
            suspDrop.RegisterValueChangedCallback(evt =>
            {
                previewSuspectId = suspDrop.index <= 0 ? "" : evt.newValue;
                BuildPreviewPanel();
            });
            simBox.Add(suspDrop);

            var mistakeField = new IntegerField("Mistake Count") { value = previewMistakeCount };
            mistakeField.RegisterValueChangedCallback(evt =>
            {
                previewMistakeCount = Mathf.Max(0, evt.newValue);
                BuildPreviewPanel();
            });
            simBox.Add(mistakeField);

            var storyToggle = new Toggle("Story-Critical Dialogue Active") { value = previewStoryActive };
            storyToggle.RegisterValueChangedCallback(evt =>
            {
                previewStoryActive = evt.newValue;
                BuildPreviewPanel();
            });
            simBox.Add(storyToggle);

            previewScroll.Add(simBox);

            var previewManager = new DialogueReactionManager();
            var ctx = new DialogueReactionContext
            {
                eventType = previewEvent,
                caseId = context.ActiveCase != null ? context.ActiveCase.caseId : "",
                activeSuspectId = previewSuspectId,
                mistakeCount = previewMistakeCount,
                isStoryCriticalDialogueActive = previewStoryActive
            };

            if (context.ActiveCase?.mistakeConfig?.thresholds != null)
            {
                foreach (var th in context.ActiveCase.mistakeConfig.thresholds)
                {
                    if (th != null && th.mistakeCount == previewMistakeCount)
                    {
                        ctx.reachedThreshold = th;
                        break;
                    }
                }
            }

            IReadOnlyList<DialogueGroupSO> groups = context.ActiveCase != null && context.ActiveCase.dialogueGroups != null
                ? (IReadOnlyList<DialogueGroupSO>)context.ActiveCase.dialogueGroups
                : context.AllDialogueGroups;

            var result = previewManager.SelectReaction(groups, ctx, commitCooldown: false);

            var outBox = CreateSectionBox("Selection Result");
            var pill = new Label(result.hasReaction
                ? $"MATCH ({result.selectionReason})"
                : (result.suppressedByStoryDialogue ? "BLOCKED (Story Priority)" : $"NO REACTION ({result.selectionReason})"));
            pill.AddToClassList(result.hasReaction ? "id-badge-ok" : "id-badge-warning");
            pill.style.alignSelf = Align.FlexStart;
            pill.style.marginBottom = 6;
            outBox.Add(pill);

            if (result.hasReaction)
            {
                outBox.Add(new Label($"Selected Group: {result.selectedGroup.groupId} • Lines: {result.lines.Count}")
                {
                    style = { fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
                });
                if (result.selectedArray != null)
                {
                    outBox.Add(new Label($"Source Array: {result.selectedArray.arrayId} ({result.selectedArray.playbackMode})")
                    {
                        style = { fontSize = 10.5f, color = new Color(0.75f, 0.88f, 1f), marginBottom = 4 }
                    });
                }

                for (int i = 0; i < result.lines.Count; i++)
                {
                    var line = result.lines[i];
                    var quoteBox = new VisualElement
                    {
                        style =
                        {
                            backgroundColor = new Color(0.18f, 0.22f, 0.26f),
                            paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6,
                            marginBottom = 4
                        }
                    };
                    quoteBox.Add(new Label($"{i + 1}. {line.speaker}: \"{line.text}\"")
                    {
                        style = { fontSize = 11, color = new Color(0.95f, 0.92f, 0.82f), whiteSpace = WhiteSpace.Normal }
                    });
                    outBox.Add(quoteBox);
                }
            }
            else
            {
                outBox.Add(new Label("No reaction dispatched for the simulated state.")
                {
                    style = { fontSize = 10.5f, color = new Color(0.75f, 0.75f, 0.75f), whiteSpace = WhiteSpace.Normal }
                });
            }

            previewScroll.Add(outBox);
        }

        // ============================================================
        // TAB 2: DIALOGUE ARRAYS & ENTRY AUTHORING
        // ============================================================

        private void BuildArraysTab()
        {
            var split = new TwoPaneSplitView(0, 300, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            tabContentHost.Add(split);

            var leftPane = new VisualElement { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 8 } };
            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            topRow.Add(new Label("Dialogue Arrays") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            topRow.Add(new Button(() =>
            {
                var created = context.CreateBlankDialogueArray();
                RefreshArrayList();
                SelectArray(created);
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Array" });
            leftPane.Add(topRow);

            arraySearchField = new TextField();
            arraySearchField.RegisterValueChangedCallback(_ => RefreshArrayList());
            leftPane.Add(arraySearchField);

            var modeChoices = new List<string> { "All Modes" };
            modeChoices.AddRange(Enum.GetNames(typeof(DialoguePlaybackMode)));
            arrayModeFilter = new DropdownField(modeChoices, 0);
            arrayModeFilter.style.marginTop = 4;
            arrayModeFilter.RegisterValueChangedCallback(_ => RefreshArrayList());
            leftPane.Add(arrayModeFilter);

            var repChoices = new List<string> { "All Repeat Policies" };
            repChoices.AddRange(Enum.GetNames(typeof(DialogueRepeatPolicy)));
            arrayRepeatFilter = new DropdownField(repChoices, 0);
            arrayRepeatFilter.style.marginTop = 4;
            arrayRepeatFilter.RegisterValueChangedCallback(_ => RefreshArrayList());
            leftPane.Add(arrayRepeatFilter);

            arrayCountLabel = new Label("") { style = { fontSize = 10.5f, color = new Color(0.68f, 0.68f, 0.7f), marginTop = 4, marginBottom = 2 } };
            leftPane.Add(arrayCountLabel);

            arrayListView = new ListView { fixedItemHeight = 42, selectionType = SelectionType.Single };
            arrayListView.style.flexGrow = 1;
            arrayListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 4, paddingRight = 6 } };
                var toggle = new Toggle { name = "arr-toggle", style = { marginRight = 4 } };
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (toggle.userData is DialogueArraySO a && a.enabled != evt.newValue)
                    {
                        Undo.RecordObject(a, "Toggle Dialogue Array Enabled");
                        a.enabled = evt.newValue;
                        EditorUtility.SetDirty(a);
                        RebuildArrayInspectorAndPreview();
                        onDirtyStateChanged?.Invoke();
                    }
                });
                var title = new Label { name = "arr-title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "arr-badge" };
                row.Add(toggle);
                row.Add(title);
                row.Add(badge);
                return row;
            };
            arrayListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredArrays.Count) return;
                var arr = filteredArrays[idx];
                el.Q<Label>("arr-title").text = $"{arr.arrayId}\n{arr.playbackMode} • {arr.repeatPolicy}";

                var t = el.Q<Toggle>("arr-toggle");
                t.userData = arr;
                t.SetValueWithoutNotify(arr.enabled);

                int cnt = arr.entries != null ? arr.entries.Count : 0;
                var badge = el.Q<Label>("arr-badge");
                badge.RemoveFromClassList("id-badge-ok");
                badge.RemoveFromClassList("id-badge-warning");
                badge.text = $"{cnt} entr{(cnt == 1 ? "y" : "ies")}";
                badge.AddToClassList(arr.enabled && cnt > 0 ? "id-badge-ok" : "id-badge-warning");
            };
            arrayListView.selectionChanged += objs => SelectArray(objs.FirstOrDefault() as DialogueArraySO);
            leftPane.Add(arrayListView);
            split.Add(leftPane);

            var rightSplit = new TwoPaneSplitView(1, 290, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            arrayInspectorScroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 14, paddingRight = 14, paddingTop = 10 } };
            arrayPreviewScroll = new ScrollView { style = { paddingLeft = 10, paddingRight = 10, paddingTop = 10, backgroundColor = new Color(0.14f, 0.14f, 0.15f) } };
            rightSplit.Add(arrayInspectorScroll);
            rightSplit.Add(arrayPreviewScroll);
            split.Add(rightSplit);
        }

        private void RefreshArrayList()
        {
            if (arrayListView == null) return;
            filteredArrays = context.FilterDialogueArrays(
                arraySearchField?.value,
                arrayModeFilter?.index ?? 0,
                arrayRepeatFilter?.index ?? 0);

            if (arrayCountLabel != null)
                arrayCountLabel.text = $"Showing {filteredArrays.Count} of {context.AllDialogueArrays.Count} arrays";

            arrayListView.itemsSource = filteredArrays;
            arrayListView.Rebuild();
            if (selectedArray != null)
            {
                int idx = filteredArrays.IndexOf(selectedArray);
                if (idx >= 0) arrayListView.SetSelectionWithoutNotify(new[] { idx });
            }
        }

        private void SelectArray(DialogueArraySO arr)
        {
            selectedArray = arr;
            arrayTestLog.Clear();
            if (arrayListView != null && arr != null)
            {
                int idx = filteredArrays.IndexOf(arr);
                if (idx >= 0) arrayListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildArrayInspectorAndPreview();
        }

        private void RebuildArrayInspectorAndPreview()
        {
            if (activeTab != SubTab.Arrays || arrayInspectorScroll == null || arrayPreviewScroll == null)
                return;

            arrayInspectorScroll.Clear();
            arrayPreviewScroll.Clear();

            if (selectedArray == null)
            {
                arrayInspectorScroll.Add(new Label("Select a DialogueArraySO or click '+ New Array' to create one.")
                {
                    style = { color = new Color(0.68f, 0.68f, 0.68f), marginTop = 20 }
                });
                return;
            }

            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
            headerRow.Add(new Label($"Array: {selectedArray.arrayId}").WithClass("id-pane-header"));
            var btns = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            btns.Add(new Button(() =>
            {
                var dup = context.DuplicateDialogueArray(selectedArray);
                RefreshArrayList();
                SelectArray(dup);
                onDirtyStateChanged?.Invoke();
            })
            { text = "Duplicate" });
            btns.Add(new Button(() => EditorGUIUtility.PingObject(selectedArray)) { text = "Ping SO" });
            headerRow.Add(btns);
            arrayInspectorScroll.Add(headerRow);

            var so = new SerializedObject(selectedArray);
            void BindArr(string propName, string label, VisualElement parent)
            {
                var p = so.FindProperty(propName);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(so);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(selectedArray);
                    RefreshArrayList();
                    onDirtyStateChanged?.Invoke();
                });
                parent.Add(f);
            }

            var cfgBox = CreateSectionBox("Array Configuration");
            BindArr("enabled", "Enabled", cfgBox);
            BindArr("arrayId", "Array ID", cfgBox);
            BindArr("displayName", "Display Name", cfgBox);
            BindArr("playbackMode", "Selection Mode", cfgBox);
            BindArr("repeatPolicy", "Repeat Policy", cfgBox);
            BindArr("cooldownSeconds", "Array Cooldown (s)", cfgBox);
            BindArr("minIntervalBetweenEntriesSeconds", "Min Interval Between Entries (s)", cfgBox);
            BindArr("useFixedSeed", "Use Fixed Random Seed", cfgBox);
            BindArr("randomSeed", "Random Seed", cfgBox);
            BindArr("suspectIdFilter", "Suspect ID Filter", cfgBox);
            BindArr("conditions", "Array Conditions", cfgBox);
            arrayInspectorScroll.Add(cfgBox);

            var entriesBox = CreateSectionBox("Entries & Inline Entry Inspector");
            entriesBox.Add(new Button(() =>
            {
                context.CreateDialogueEntryForArray(selectedArray);
                RefreshArrayList();
                RebuildArrayInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ Create & Add New Entry" });

            BindArr("entries", "Dialogue Entries List", entriesBox);

            if (selectedArray.entries != null)
            {
                for (int i = 0; i < selectedArray.entries.Count; i++)
                {
                    var e = selectedArray.entries[i];
                    if (e == null) continue;
                    var eBox = new VisualElement
                    {
                        style =
                        {
                            backgroundColor = new Color(0.18f, 0.18f, 0.2f),
                            paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6,
                            marginTop = 6
                        }
                    };
                    var eSo = new SerializedObject(e);
                    eBox.Add(new Label($"Entry #{i + 1}: {e.dialogueId}") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, marginBottom = 4 } });
                    void BindE(string pName, string lbl)
                    {
                        var p = eSo.FindProperty(pName);
                        if (p == null) return;
                        var f = new PropertyField(p, lbl);
                        f.Bind(eSo);
                        f.RegisterValueChangeCallback(_ =>
                        {
                            EditorUtility.SetDirty(e);
                            onDirtyStateChanged?.Invoke();
                        });
                        eBox.Add(f);
                    }
                    BindE("enabled", "Enabled");
                    BindE("speaker", "Speaker");
                    BindE("text", "Dialogue Text");
                    BindE("voiceClip", "Voice AudioClip");
                    BindE("playbackWeight", "Weight (WeightedRandom)");
                    BindE("optionalDurationSeconds", "Display Duration (s)");
                    BindE("delayBeforeSeconds", "Delay Before (s)");
                    BindE("delayAfterSeconds", "Delay After (s)");
                    BindE("cooldownSeconds", "Entry Cooldown (s)");
                    BindE("playOncePerSession", "Play Once Per Session");
                    BindE("conditions", "Conditions");
                    entriesBox.Add(eBox);
                }
            }
            arrayInspectorScroll.Add(entriesBox);

            // Array selection tester
            arrayPreviewScroll.Add(new Label("Array Selection Tester") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 8 } });
            var testBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            testBtns.Add(new Button(() =>
            {
                var ctx = new DialogueReactionContext { caseId = context.ActiveCase?.caseId ?? "editor", activeSuspectId = selectedArray.suspectIdFilter };
                var chosen = editorTestSelector.SelectNextEntry(selectedArray, ctx, editorTestHistory, EditorApplication.timeSinceStartup, commitHistory: true);
                if (chosen != null)
                {
                    editorTestHistory.MarkArrayPlayed(selectedArray, ctx, EditorApplication.timeSinceStartup);
                    arrayTestLog.Insert(0, $"[{arrayTestLog.Count + 1}] {chosen.dialogueId}: \"{chosen.text}\"");
                }
                else
                {
                    arrayTestLog.Insert(0, $"[{arrayTestLog.Count + 1}] (None — blocked by repeat policy / empty / cooldown)");
                }
                RebuildArrayInspectorAndPreview();
            })
            { text = "Test Selection" });

            testBtns.Add(new Button(() =>
            {
                editorTestHistory.ResetArrayHistory(selectedArray);
                arrayTestLog.Insert(0, "--- History Reset ---");
                RebuildArrayInspectorAndPreview();
            })
            { text = "Reset History" });
            arrayPreviewScroll.Add(testBtns);

            foreach (string log in arrayTestLog.Take(20))
            {
                arrayPreviewScroll.Add(new Label(log) { style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
            }
        }

        // ============================================================
        // TAB 3: PLAYBACK DEBUGGER
        // ============================================================

        private void BuildDebuggerTab()
        {
            var scroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 14, paddingRight = 14, paddingTop = 10 } };
            tabContentHost.Add(scroll);

            var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
            hdr.Add(new Label("Playback Debugger (History, Cooldowns & Selection Diagnostics)").WithClass("id-pane-header"));
            hdr.Add(new Button(() =>
            {
                editorTestHistory.ClearDebugLog();
                BuildDebuggerTab();
            })
            { text = "Clear Debug History" });
            scroll.Add(hdr);

            DialoguePlaybackHistory hist = editorTestHistory;

            var stateBox = CreateSectionBox("Playback State & Diagnostics");
            stateBox.Add(new Label($"Last Played Group: {(string.IsNullOrEmpty(hist.LastPlayedGroupId) ? "None" : hist.LastPlayedGroupId)}"));
            stateBox.Add(new Label($"Last Played Entry: {(string.IsNullOrEmpty(hist.LastPlayedEntryId) ? "None" : hist.LastPlayedEntryId)}"));
            stateBox.Add(new Label($"Last Selection Reason: {hist.LastSelectionReason}"));
            stateBox.Add(new Label($"Last Rejection Reason: {(string.IsNullOrEmpty(hist.LastRejectionReason) ? "None" : hist.LastRejectionReason)}"));
            stateBox.Add(new Label($"Last Cancellation Reason: {(string.IsNullOrEmpty(hist.LastCancellationReason) ? "None" : hist.LastCancellationReason)}"));
            stateBox.Add(new Label($"Tracked Group Cooldowns: {hist.GroupCooldownTimestamps.Count} • Tracked Array Cooldowns: {hist.ArrayCooldownTimestamps.Count}"));
            scroll.Add(stateBox);

            var logBox = CreateSectionBox("Recent History & Events Log");
            if (hist.DebugLog.Count == 0)
            {
                logBox.Add(new Label("No debug events recorded yet. Use 'Test Selection' in the Dialogue Arrays tab to trace selection & reset history.")
                {
                    style = { color = new Color(0.7f, 0.7f, 0.7f), whiteSpace = WhiteSpace.Normal }
                });
            }
            else
            {
                for (int i = hist.DebugLog.Count - 1; i >= 0; i--)
                {
                    logBox.Add(new Label(hist.DebugLog[i]) { style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 2 } });
                }
            }
            scroll.Add(logBox);
        }
    }
}
