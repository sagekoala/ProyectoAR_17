using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ProyectoAR.Room
{
    /// <summary>
    /// Read-only access to the real room's surfaces detected by AR Foundation.
    /// Gameplay asks this component for positions on real surfaces instead of
    /// talking to <see cref="ARPlaneManager"/> directly.
    /// </summary>
    public sealed class RoomSurfaces : MonoBehaviour
    {
        [SerializeField]
        ARPlaneManager m_PlaneManager;

        [SerializeField, Tooltip("Planes smaller than this (m²) are ignored.")]
        float m_MinPlaneArea = 0.25f;

        [SerializeField, Tooltip("Distance kept from the plane's edges when sampling points (m).")]
        float m_EdgeMargin = 0.15f;

        readonly List<ARPlane> m_Candidates = new List<ARPlane>();
        readonly List<Vector2> m_Boundary = new List<Vector2>();
        readonly System.Random m_Random = new System.Random();

        public ARPlaneManager PlaneManager
        {
            get => m_PlaneManager;
            set => m_PlaneManager = value;
        }

        /// <summary>Number of planes currently tracked (0 before scanning/permission).</summary>
        public int PlaneCount => m_PlaneManager != null && m_PlaneManager.enabled ? m_PlaneManager.trackables.count : 0;

        /// <summary>
        /// Picks a random point on a tracked plane whose classification intersects
        /// <paramref name="classifications"/>. The returned pose's up axis is the surface
        /// normal, flipped if needed so that it faces <paramref name="viewer"/>.
        /// </summary>
        public bool TryGetRandomPose(PlaneClassifications classifications, Vector3 viewer, float minDistance,
            float maxDistance, out Pose pose)
        {
            pose = default;
            if (m_PlaneManager == null || !m_PlaneManager.enabled)
                return false;

            m_Candidates.Clear();
            foreach (var plane in m_PlaneManager.trackables)
            {
                if (plane.subsumedBy != null)
                    continue;
                if ((plane.classifications & classifications) == 0)
                    continue;
                if (plane.size.x * plane.size.y < m_MinPlaneArea)
                    continue;
                m_Candidates.Add(plane);
            }

            if (m_Candidates.Count == 0)
                return false;

            const int attemptsPerPlane = 8;
            for (var attempt = 0; attempt < m_Candidates.Count * 2; attempt++)
            {
                var plane = m_Candidates[m_Random.Next(m_Candidates.Count)];
                CopyBoundary(plane);
                if (!Polygon2D.TrySamplePoint(m_Boundary, m_EdgeMargin, m_Random, attemptsPerPlane, out var local))
                    continue;

                var position = plane.transform.TransformPoint(new Vector3(local.x, 0f, local.y));
                var distance = Vector3.Distance(position, viewer);
                if (distance < minDistance || distance > maxDistance)
                    continue;

                var normal = plane.normal;
                if (Vector3.Dot(normal, viewer - position) < 0f)
                    normal = -normal;

                pose = new Pose(position, Quaternion.FromToRotation(Vector3.up, normal));
                return true;
            }

            return false;
        }

        void CopyBoundary(ARPlane plane)
        {
            m_Boundary.Clear();
            var boundary = plane.boundary;
            if (!boundary.IsCreated)
                return;
            for (var i = 0; i < boundary.Length; i++)
                m_Boundary.Add(boundary[i]);
        }
    }
}
