using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace ProyectoAR.Room
{
    /// <summary>
    /// Meta's OpenXR runtime only provides planes, meshes, bounding boxes and occlusion
    /// after the user grants <c>com.oculus.permission.USE_SCENE</c>. The AR managers that
    /// need that data start disabled and this component enables them once permission
    /// is granted. Based on the PermissionsCheck sample in Unity OpenXR: Meta.
    /// </summary>
    public sealed class ScenePermissionGate : MonoBehaviour
    {
        public const string ScenePermission = "com.oculus.permission.USE_SCENE";

        [SerializeField, Tooltip("Components enabled once the scene permission is granted.")]
        Behaviour[] m_EnableOnGranted = new Behaviour[0];

        public Behaviour[] EnableOnGranted
        {
            get => m_EnableOnGranted;
            set => m_EnableOnGranted = value ?? new Behaviour[0];
        }

        /// <summary>True once the permission was granted (always true outside an Android device).</summary>
        public bool IsGranted { get; private set; }

        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(ScenePermission))
            {
                OnGranted(ScenePermission);
                return;
            }

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += OnGranted;
            callbacks.PermissionDenied += OnDenied;
            Debug.Log($"[{nameof(ScenePermissionGate)}] Requesting {ScenePermission}");
            Permission.RequestUserPermission(ScenePermission, callbacks);
#else
            // In the Editor (XR Simulation / Link) there is no Android permission to request.
            OnGranted(ScenePermission);
#endif
        }

        void OnGranted(string permission)
        {
            IsGranted = true;
            Debug.Log($"[{nameof(ScenePermissionGate)}] Granted {permission}; enabling {m_EnableOnGranted.Length} component(s).");
            foreach (var behaviour in m_EnableOnGranted)
            {
                if (behaviour != null)
                    behaviour.enabled = true;
            }
        }

        void OnDenied(string permission)
        {
            Debug.LogWarning($"[{nameof(ScenePermissionGate)}] Denied {permission}. " +
                             "Room planes and mesh will not be available; gameplay falls back to positions around the player.");
        }
    }
}
