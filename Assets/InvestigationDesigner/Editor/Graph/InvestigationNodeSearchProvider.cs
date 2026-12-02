using System;
using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

namespace InvestigationDesigner.Editor
{
    public enum GraphSearchEntryKind
    {
        Node = 0,
        StickyNote = 1,
        Group = 2
    }

    public class GraphSearchItem
    {
        public GraphSearchEntryKind Kind;
        public InvestigationNodeType NodeType;
    }

    /// <summary>
    /// Searchable node/element creation menu (Spacebar / Right-Click -> Create Node).
    /// </summary>
    public class InvestigationNodeSearchProvider : ScriptableObject, ISearchWindowProvider
    {
        private Action<GraphSearchItem, Vector2> onSelectCallback;
        private Texture2D indentIcon;

        public void Initialize(Action<GraphSearchItem, Vector2> onSelect)
        {
            onSelectCallback = onSelect;
            if (indentIcon == null)
            {
                indentIcon = new Texture2D(1, 1);
                indentIcon.SetPixel(0, 0, Color.clear);
                indentIcon.Apply();
            }
        }

        private void OnDestroy()
        {
            if (indentIcon != null)
            {
                DestroyImmediate(indentIcon);
                indentIcon = null;
            }
        }

        public List<SearchTreeEntry> CreateSearchTree(SearchWindowContext context)
        {
            var tree = new List<SearchTreeEntry>
            {
                new SearchTreeGroupEntry(new GUIContent("Create Investigation Element"), 0),
                new SearchTreeGroupEntry(new GUIContent("Evidence & Suspects"), 1),
                Entry("Clue Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Clue }, 2),
                Entry("Suspect Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Suspect }, 2),
                new SearchTreeGroupEntry(new GUIContent("Logic & Deductions"), 1),
                Entry("Connection Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Connection }, 2),
                Entry("Deduction Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Deduction }, 2),
                Entry("Condition Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Condition }, 2),
                new SearchTreeGroupEntry(new GUIContent("Narrative & Progression"), 1),
                Entry("Dialogue Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Dialogue }, 2),
                Entry("Event Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Event }, 2),
                Entry("Progression Node", new GraphSearchItem { Kind = GraphSearchEntryKind.Node, NodeType = InvestigationNodeType.Progression }, 2),
                new SearchTreeGroupEntry(new GUIContent("Organization"), 1),
                Entry("Sticky Note / Comment", new GraphSearchItem { Kind = GraphSearchEntryKind.StickyNote }, 2),
                Entry("Group Selected Nodes", new GraphSearchItem { Kind = GraphSearchEntryKind.Group }, 2)
            };
            return tree;
        }

        private SearchTreeEntry Entry(string label, GraphSearchItem userData, int level)
        {
            return new SearchTreeEntry(new GUIContent($"  {label}", indentIcon))
            {
                level = level,
                userData = userData
            };
        }

        public bool OnSelectEntry(SearchTreeEntry entry, SearchWindowContext context)
        {
            if (entry.userData is GraphSearchItem item)
            {
                onSelectCallback?.Invoke(item, context.screenMousePosition);
                return true;
            }
            return false;
        }
    }
}
