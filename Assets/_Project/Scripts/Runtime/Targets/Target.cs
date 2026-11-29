using System;
using UnityEngine;

namespace ProyectoAR.Targets
{
    /// <summary>A target placed on a real surface. Shrinks and disappears when hit.</summary>
    public sealed class Target : MonoBehaviour
    {
        [SerializeField]
        int m_Points = 1;

        [SerializeField, Tooltip("Seconds the hit animation lasts before the target is destroyed.")]
        float m_DespawnTime = 0.25f;

        float m_HitTime = -1f;
        Vector3 m_InitialScale;

        /// <summary>Raised once, the first time the target is hit.</summary>
        public event Action<Target> WasHit;

        public int Points { get => m_Points; set => m_Points = Mathf.Max(0, value); }
        public bool IsHit => m_HitTime >= 0f;

        void Awake() => m_InitialScale = transform.localScale;

        public void Hit()
        {
            if (IsHit)
                return;
            m_HitTime = Time.time;
            foreach (var targetCollider in GetComponentsInChildren<Collider>())
                targetCollider.enabled = false;
            WasHit?.Invoke(this);
        }

        void Update()
        {
            if (!IsHit)
                return;
            var t = m_DespawnTime > 0f ? (Time.time - m_HitTime) / m_DespawnTime : 1f;
            transform.localScale = Vector3.Lerp(m_InitialScale, Vector3.zero, t);
            if (t >= 1f)
                Destroy(gameObject);
        }
    }
}
