using ProyectoAR.Settings;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ProyectoAR.Room
{
    /// <summary>
    /// Switches the scanned room mesh between the depth-only occlusion material
    /// (invisible, hides virtual objects behind real furniture) and a visible debug
    /// material, following <see cref="GameSettings.RoomMeshVisible"/>.
    /// </summary>
    public sealed class RoomMeshVisibility : MonoBehaviour
    {
        [SerializeField]
        ARMeshManager m_MeshManager;

        [SerializeField]
        SettingsHub m_SettingsHub;

        [SerializeField, Tooltip("Depth-only material: writes depth, no colour.")]
        Material m_OcclusionMaterial;

        [SerializeField, Tooltip("Semi-transparent material used to show the scanned mesh.")]
        Material m_VisibleMaterial;

        public ARMeshManager MeshManager
        {
            get => m_MeshManager;
            set => m_MeshManager = value;
        }

        public SettingsHub SettingsHub
        {
            get => m_SettingsHub;
            set => m_SettingsHub = value;
        }

        public Material OcclusionMaterial
        {
            get => m_OcclusionMaterial;
            set => m_OcclusionMaterial = value;
        }

        public Material VisibleMaterial
        {
            get => m_VisibleMaterial;
            set => m_VisibleMaterial = value;
        }

        void OnEnable()
        {
            if (m_MeshManager == null || m_SettingsHub == null || m_OcclusionMaterial == null || m_VisibleMaterial == null)
            {
                Debug.LogError($"{nameof(RoomMeshVisibility)} is missing references.", this);
                enabled = false;
                return;
            }

            m_MeshManager.meshesChanged += OnMeshesChanged;
            m_SettingsHub.Settings.Changed += OnSettingsChanged;
        }

        // Not in OnEnable: ARMeshManager creates its mesh list in Awake, which may run after our OnEnable.
        void Start() => ApplyToAll();

        void OnDisable()
        {
            if (m_MeshManager != null)
                m_MeshManager.meshesChanged -= OnMeshesChanged;
            if (m_SettingsHub != null)
                m_SettingsHub.Settings.Changed -= OnSettingsChanged;
        }

        Material CurrentMaterial => m_SettingsHub.Settings.RoomMeshVisible ? m_VisibleMaterial : m_OcclusionMaterial;

        void OnSettingsChanged(GameSettings _) => ApplyToAll();

        void OnMeshesChanged(ARMeshesChangedEventArgs args)
        {
            foreach (var meshFilter in args.added)
                Apply(meshFilter);
        }

        void ApplyToAll()
        {
            foreach (var meshFilter in m_MeshManager.meshes)
                Apply(meshFilter);
        }

        void Apply(MeshFilter meshFilter)
        {
            if (meshFilter != null && meshFilter.TryGetComponent(out MeshRenderer meshRenderer))
                meshRenderer.sharedMaterial = CurrentMaterial;
        }
    }
}
