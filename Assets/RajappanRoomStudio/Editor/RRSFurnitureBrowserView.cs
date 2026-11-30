using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Virtualized UI Toolkit browser for <see cref="RRSFurnitureCatalog"/>.
    /// Uses <see cref="ListView"/> and <see cref="AssetPreview"/> without instantiating prefabs
    /// or blocking the Editor while thumbnails load.
    /// </summary>
    public sealed class RRSFurnitureBrowserView
    {
        private readonly RRSFurnitureCatalog catalog;
        private readonly Action<GameObject> onPrefabSelected;
        private readonly List<RRSFurnitureCatalogEntry> filteredEntries = new List<RRSFurnitureCatalogEntry>();

        private RRSFurnitureCategory selectedCategory = RRSFurnitureCategory.All;
        private string searchQuery = string.Empty;
        private GameObject currentSelectedPrefab;

        private EnumField categoryField;
        private TextField searchField;
        private Label countLabel;
        private ListView listView;
        private Label emptyLabel;
        private IVisualElementScheduledItem previewPollItem;

        public RRSFurnitureBrowserView(RRSFurnitureCatalog catalog, Action<GameObject> onPrefabSelected)
        {
            this.catalog = catalog;
            this.onPrefabSelected = onPrefabSelected;
        }

        public VisualElement Build()
        {
            var foldout = new Foldout
            {
                text = "Furniture Catalog Browser",
                value = false
            };
            foldout.style.marginTop = 4f;
            foldout.style.marginBottom = 4f;

            var filterRow = new VisualElement();
            filterRow.style.flexDirection = FlexDirection.Row;
            filterRow.style.alignItems = Align.Center;
            filterRow.style.marginBottom = 4f;

            categoryField = new EnumField(selectedCategory);
            categoryField.style.width = 115f;
            categoryField.style.marginRight = 4f;
            categoryField.RegisterValueChangedCallback(evt =>
            {
                selectedCategory = (RRSFurnitureCategory)evt.newValue;
                ApplyFilter();
            });

            searchField = new TextField();
            searchField.style.flexGrow = 1f;
            searchField.style.marginRight = 4f;
            searchField.RegisterValueChangedCallback(evt =>
            {
                searchQuery = evt.newValue ?? string.Empty;
                ApplyFilter();
            });

            var refreshBtn = new Button(HandleRefresh)
            {
                text = "Refresh"
            };
            refreshBtn.style.width = 62f;
            refreshBtn.style.height = 20f;

            filterRow.Add(categoryField);
            filterRow.Add(searchField);
            filterRow.Add(refreshBtn);
            foldout.Add(filterRow);

            countLabel = new Label("Catalog: 0 prefabs");
            countLabel.style.fontSize = 10f;
            countLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
            countLabel.style.marginBottom = 3f;
            foldout.Add(countLabel);

            emptyLabel = new Label("No matching prefabs found. Click Refresh or clear filters.");
            emptyLabel.style.fontSize = 11f;
            emptyLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
            emptyLabel.style.marginBottom = 4f;
            foldout.Add(emptyLabel);

            listView = new ListView(filteredEntries, 42f, MakeRow, BindRow)
            {
                selectionType = SelectionType.Single
            };
            listView.style.height = 175f;
            listView.style.backgroundColor = new Color(0.16f, 0.16f, 0.17f, 1f);
            listView.style.borderTopLeftRadius = 3f;
            listView.style.borderTopRightRadius = 3f;
            listView.style.borderBottomLeftRadius = 3f;
            listView.style.borderBottomRightRadius = 3f;

            listView.selectionChanged += items =>
            {
                foreach (object item in items)
                {
                    if (item is RRSFurnitureCatalogEntry entry && entry.Prefab != null)
                    {
                        currentSelectedPrefab = entry.Prefab;
                        onPrefabSelected?.Invoke(entry.Prefab);
                        break;
                    }
                }
            };

            foldout.Add(listView);

            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue && !catalog.HasScanned)
                {
                    catalog.EnsureScanned();
                    ApplyFilter();
                }
            });

            ApplyFilter();
            return foldout;
        }

        public void SetSelectedPrefab(GameObject prefab)
        {
            currentSelectedPrefab = prefab;
            SyncListSelection();
        }

        public void HandleRefresh()
        {
            catalog.Refresh();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            filteredEntries.Clear();
            if (catalog.HasScanned)
            {
                filteredEntries.AddRange(catalog.Filter(selectedCategory, searchQuery));
            }

            if (countLabel != null)
            {
                countLabel.text = catalog.HasScanned
                    ? $"Showing {filteredEntries.Count} of {catalog.Entries.Count} discovered prefab(s)"
                    : "Expand browser or click Refresh to scan project prefabs.";
            }

            if (emptyLabel != null)
            {
                emptyLabel.style.display = (catalog.HasScanned && filteredEntries.Count == 0)
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            }

            if (listView != null)
            {
                listView.style.display = filteredEntries.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                listView.Rebuild();
                SyncListSelection();
            }
        }

        private void SyncListSelection()
        {
            if (listView == null) return;

            if (currentSelectedPrefab == null)
            {
                listView.ClearSelection();
                return;
            }

            int idx = filteredEntries.FindIndex(e => e.Prefab == currentSelectedPrefab);
            if (idx >= 0)
            {
                listView.SetSelectionWithoutNotify(new[] { idx });
            }
            else
            {
                listView.ClearSelection();
            }
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 4f;
            row.style.paddingRight = 6f;

            var thumb = new Image { name = "thumb" };
            thumb.style.width = 32f;
            thumb.style.height = 32f;
            thumb.style.marginRight = 8f;
            thumb.scaleMode = ScaleMode.ScaleToFit;
            row.Add(thumb);

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1f;
            textCol.style.justifyContent = Justify.Center;

            var nameLabel = new Label { name = "name" };
            nameLabel.style.fontSize = 11f;
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

            var catLabel = new Label { name = "category" };
            catLabel.style.fontSize = 9.5f;
            catLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);

            textCol.Add(nameLabel);
            textCol.Add(catLabel);
            row.Add(textCol);

            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (index < 0 || index >= filteredEntries.Count)
            {
                return;
            }

            RRSFurnitureCatalogEntry entry = filteredEntries[index];
            var thumb = element.Q<Image>("thumb");
            var nameLabel = element.Q<Label>("name");
            var catLabel = element.Q<Label>("category");

            if (nameLabel != null) nameLabel.text = entry.Name;
            if (catLabel != null) catLabel.text = entry.Category.ToString();

            if (thumb != null)
            {
                Texture2D preview = entry.Prefab != null
                    ? AssetPreview.GetAssetPreview(entry.Prefab)
                    : null;

                if (preview == null && entry.Prefab != null)
                {
                    if (AssetPreview.IsLoadingAssetPreview(entry.Prefab.GetInstanceID()))
                    {
                        SchedulePreviewRefresh();
                    }

                    preview = AssetPreview.GetMiniThumbnail(entry.Prefab);
                }

                thumb.image = preview;
            }
        }

        private void SchedulePreviewRefresh()
        {
            if (listView == null || previewPollItem != null)
            {
                return;
            }

            previewPollItem = listView.schedule.Execute(() =>
            {
                previewPollItem = null;
                listView?.RefreshItems();
            }).StartingIn(150);
        }
    }
}
