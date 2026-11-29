using System;
using UnityEngine;

namespace ProyectoAR.Settings
{
    /// <summary>
    /// Runtime-adjustable game parameters. Every setter clamps to a valid range and
    /// raises <see cref="Changed"/> only when the stored value actually changes.
    /// This is the single source of truth that the palm menu writes and the
    /// gameplay systems read.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const float MinGravityScale = 0f;
        public const float MaxGravityScale = 2f;
        public const float MinBounciness = 0f;
        public const float MaxBounciness = 1f;
        public const float MinSpawnInterval = 0.5f;
        public const float MaxSpawnInterval = 10f;
        public const int MinMaxTargets = 1;
        public const int MaxMaxTargets = 10;

        [SerializeField, Range(MinGravityScale, MaxGravityScale)]
        float m_GravityScale = 1f;

        [SerializeField, Range(MinBounciness, MaxBounciness)]
        float m_Bounciness = 0.6f;

        [SerializeField, Range(MinSpawnInterval, MaxSpawnInterval)]
        float m_SpawnInterval = 3f;

        [SerializeField, Range(MinMaxTargets, MaxMaxTargets)]
        int m_MaxTargets = 3;

        [SerializeField]
        bool m_RoomMeshVisible;

        /// <summary>Raised after any setting changes.</summary>
        public event Action<GameSettings> Changed;

        /// <summary>Multiplier applied to Earth gravity (0 = no gravity).</summary>
        public float GravityScale
        {
            get => m_GravityScale;
            set => SetField(ref m_GravityScale, Mathf.Clamp(value, MinGravityScale, MaxGravityScale));
        }

        /// <summary>Bounciness of the bouncing spells, from 0 (none) to 1 (fully elastic).</summary>
        public float Bounciness
        {
            get => m_Bounciness;
            set => SetField(ref m_Bounciness, Mathf.Clamp(value, MinBounciness, MaxBounciness));
        }

        /// <summary>Seconds between target spawn attempts.</summary>
        public float SpawnInterval
        {
            get => m_SpawnInterval;
            set => SetField(ref m_SpawnInterval, Mathf.Clamp(value, MinSpawnInterval, MaxSpawnInterval));
        }

        /// <summary>Maximum number of targets alive at the same time.</summary>
        public int MaxTargets
        {
            get => m_MaxTargets;
            set
            {
                var clamped = Mathf.Clamp(value, MinMaxTargets, MaxMaxTargets);
                if (clamped == m_MaxTargets)
                    return;
                m_MaxTargets = clamped;
                Changed?.Invoke(this);
            }
        }

        /// <summary>Whether the scanned room mesh is drawn (debug view) or only used for occlusion.</summary>
        public bool RoomMeshVisible
        {
            get => m_RoomMeshVisible;
            set
            {
                if (value == m_RoomMeshVisible)
                    return;
                m_RoomMeshVisible = value;
                Changed?.Invoke(this);
            }
        }

        /// <summary>
        /// Re-clamps serialized values (they can be edited freely in the Inspector)
        /// and notifies listeners so they apply the initial state.
        /// </summary>
        public void Validate()
        {
            m_GravityScale = Mathf.Clamp(m_GravityScale, MinGravityScale, MaxGravityScale);
            m_Bounciness = Mathf.Clamp(m_Bounciness, MinBounciness, MaxBounciness);
            m_SpawnInterval = Mathf.Clamp(m_SpawnInterval, MinSpawnInterval, MaxSpawnInterval);
            m_MaxTargets = Mathf.Clamp(m_MaxTargets, MinMaxTargets, MaxMaxTargets);
            Changed?.Invoke(this);
        }

        void SetField(ref float field, float value)
        {
            if (Mathf.Approximately(field, value))
                return;
            field = value;
            Changed?.Invoke(this);
        }
    }
}
