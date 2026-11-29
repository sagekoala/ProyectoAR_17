using System;
using System.Collections.Generic;
using ProyectoAR.Room;
using ProyectoAR.Settings;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace ProyectoAR.Targets
{
    /// <summary>
    /// Keeps up to <see cref="GameSettings.MaxTargets"/> targets alive on real walls and
    /// tables. If the room has no suitable surfaces (no Space Setup, permission denied,
    /// Editor) it falls back to positions floating around the player so the game never blocks.
    /// </summary>
    public sealed class TargetSpawner : MonoBehaviour
    {
        const float k_MinSeparation = 0.4f;
        const int k_PoseAttempts = 6;

        [SerializeField]
        Target m_TargetPrefab;

        [SerializeField]
        RoomSurfaces m_RoomSurfaces;

        [SerializeField]
        SettingsHub m_SettingsHub;

        [SerializeField, Tooltip("The player's head (XR camera).")]
        Transform m_Head;

        [SerializeField]
        PlaneClassifications m_SurfaceTypes = PlaneClassifications.WallFace | PlaneClassifications.Table;

        [SerializeField]
        float m_MinDistance = 1f;

        [SerializeField]
        float m_MaxDistance = 6f;

        [SerializeField, Tooltip("Distance the target floats off the surface (m).")]
        float m_SurfaceOffset = 0.02f;

        readonly List<Target> m_Active = new List<Target>();
        float m_NextSpawnTime;

        /// <summary>Raised when any spawned target is hit.</summary>
        public event Action<Target> TargetHit;

        public Target TargetPrefab { get => m_TargetPrefab; set => m_TargetPrefab = value; }
        public RoomSurfaces RoomSurfaces { get => m_RoomSurfaces; set => m_RoomSurfaces = value; }
        public SettingsHub SettingsHub { get => m_SettingsHub; set => m_SettingsHub = value; }
        public Transform Head { get => m_Head; set => m_Head = value; }
        public int ActiveCount => m_Active.Count;

        void OnEnable()
        {
            if (m_TargetPrefab == null || m_RoomSurfaces == null || m_SettingsHub == null || m_Head == null)
            {
                Debug.LogError($"{nameof(TargetSpawner)} is missing references.", this);
                enabled = false;
            }
        }

        void Update()
        {
            m_Active.RemoveAll(t => t == null || t.IsHit);

            var settings = m_SettingsHub.Settings;
            if (m_Active.Count >= settings.MaxTargets || Time.time < m_NextSpawnTime)
                return;

            m_NextSpawnTime = Time.time + settings.SpawnInterval;
            if (TryFindPose(out var pose))
                Spawn(pose);
        }

        /// <summary>Destroys all active targets (used when restarting the game).</summary>
        public void ClearTargets()
        {
            foreach (var target in m_Active)
            {
                if (target != null)
                    Destroy(target.gameObject);
            }

            m_Active.Clear();
            m_NextSpawnTime = 0f;
        }

        bool TryFindPose(out Pose pose)
        {
            for (var i = 0; i < k_PoseAttempts; i++)
            {
                if (!m_RoomSurfaces.TryGetRandomPose(m_SurfaceTypes, m_Head.position, m_MinDistance, m_MaxDistance, out pose))
                    break;
                if (IsFarFromOthers(pose.position))
                    return true;
            }

            for (var i = 0; i < k_PoseAttempts; i++)
            {
                pose = FallbackPose();
                if (IsFarFromOthers(pose.position))
                    return true;
            }

            pose = default;
            return false;
        }

        // A point in front of the player (±60°), facing them.
        Pose FallbackPose()
        {
            var forward = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            forward = Quaternion.Euler(0f, UnityEngine.Random.Range(-60f, 60f), 0f) * forward.normalized;

            var distance = UnityEngine.Random.Range(m_MinDistance + 0.5f, m_MinDistance + 2f);
            var position = m_Head.position + forward * distance + Vector3.up * UnityEngine.Random.Range(-0.3f, 0.3f);
            return new Pose(position, Quaternion.FromToRotation(Vector3.up, -forward));
        }

        bool IsFarFromOthers(Vector3 position)
        {
            foreach (var target in m_Active)
            {
                if (target != null && Vector3.Distance(target.transform.position, position) < k_MinSeparation)
                    return false;
            }

            return true;
        }

        void Spawn(Pose pose)
        {
            var up = pose.rotation * Vector3.up;
            var target = Instantiate(m_TargetPrefab, pose.position + up * m_SurfaceOffset, pose.rotation);
            target.WasHit += OnTargetHit;
            m_Active.Add(target);
        }

        void OnTargetHit(Target target)
        {
            target.WasHit -= OnTargetHit;
            TargetHit?.Invoke(target);
        }
    }
}
