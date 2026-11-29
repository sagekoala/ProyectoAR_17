using ProyectoAR.Targets;
using UnityEngine;

namespace ProyectoAR.Spells
{
    /// <summary>
    /// A spell projectile. While held it follows the hand with physics disabled; once
    /// launched it is a regular rigidbody that bounces on the room mesh colliders and
    /// destroys itself on hitting a <see cref="Target"/> or when its lifetime ends.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public sealed class Projectile : MonoBehaviour
    {
        Rigidbody m_Rigidbody;
        Collider m_Collider;
        float m_Lifetime;
        float m_LaunchTime = -1f;

        public bool IsLaunched => m_LaunchTime >= 0f;

        /// <summary>Number of collisions with non-target surfaces since launch.</summary>
        public int BounceCount { get; private set; }

        void Awake()
        {
            m_Rigidbody = GetComponent<Rigidbody>();
            m_Collider = GetComponent<Collider>();
            m_Rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        /// <summary>Configures bounciness and lifetime. Call right after instantiating.</summary>
        public void Initialize(float bounciness, float lifetime)
        {
            // Accessing Collider.material creates a per-instance copy, so the prefab asset is untouched.
            var material = m_Collider.material;
            material.bounciness = Mathf.Clamp01(bounciness);
            material.bounceCombine = PhysicsMaterialCombine.Maximum;
            m_Lifetime = lifetime;
        }

        /// <summary>Keeps the projectile attached to a hand pose without physics.</summary>
        public void Hold(Vector3 position)
        {
            if (IsLaunched)
                return;
            m_Rigidbody.isKinematic = true;
            m_Collider.enabled = false;
            transform.position = position;
        }

        public void Launch(Vector3 velocity)
        {
            if (IsLaunched)
                return;
            m_Collider.enabled = true;
            m_Rigidbody.isKinematic = false;
            m_Rigidbody.linearVelocity = velocity;
            m_LaunchTime = Time.time;
        }

        void Update()
        {
            if (IsLaunched && Time.time - m_LaunchTime >= m_Lifetime)
                Destroy(gameObject);
        }

        void OnCollisionEnter(Collision collision)
        {
            var target = collision.collider.GetComponentInParent<Target>();
            if (target == null)
            {
                BounceCount++;
                return;
            }

            target.Hit();
            Destroy(gameObject);
        }
    }
}
