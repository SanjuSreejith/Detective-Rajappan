using UnityEngine;

namespace DetectiveRajappan.PivotEditor
{
    /// <summary>
    /// Marks a transform created by the Pivot Editor as an editable pivot wrapper.
    /// This component has no runtime behavior.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class PivotRootMarker : MonoBehaviour
    {
        [SerializeField, HideInInspector]
        private Transform contentRoot;

        public Transform ContentRoot => contentRoot;

        public void Initialize(Transform content)
        {
            contentRoot = content;
        }
    }
}
