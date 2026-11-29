using UnityEngine;

namespace ProyectoAR.Spells
{
    public enum CastMode
    {
        /// <summary>Spawned in the palm while the gesture is held; thrown with the hand's velocity on release.</summary>
        HoldAndThrow,

        /// <summary>Fired immediately from the index finger tip in the pointing direction.</summary>
        Shoot,
    }

    /// <summary>Data describing one spell. Behaviour lives in <see cref="Projectile"/> and <see cref="SpellCaster"/>.</summary>
    [CreateAssetMenu(menuName = "ProyectoAR/Spell Definition", fileName = "Spell")]
    public sealed class SpellDefinition : ScriptableObject
    {
        [SerializeField]
        Projectile m_ProjectilePrefab;

        [SerializeField]
        CastMode m_CastMode = CastMode.Shoot;

        [SerializeField, Tooltip("Launch speed for Shoot mode (m/s).")]
        float m_ShootSpeed = 4f;

        [SerializeField, Tooltip("Multiplier applied to the hand velocity in HoldAndThrow mode.")]
        float m_ThrowVelocityScale = 1.5f;

        [SerializeField, Tooltip("Seconds the projectile lives after being launched.")]
        float m_Lifetime = 6f;

        [SerializeField, Tooltip("If true the projectile uses the bounciness from the game settings; otherwise Base Bounciness.")]
        bool m_UseSettingsBounciness = true;

        [SerializeField, Range(0f, 1f)]
        float m_BaseBounciness = 0.1f;

        [SerializeField, Tooltip("Minimum seconds between two casts of this spell by the same hand.")]
        float m_Cooldown = 0.3f;

        public Projectile ProjectilePrefab { get => m_ProjectilePrefab; set => m_ProjectilePrefab = value; }
        public CastMode CastMode { get => m_CastMode; set => m_CastMode = value; }
        public float ShootSpeed { get => m_ShootSpeed; set => m_ShootSpeed = Mathf.Max(0f, value); }
        public float ThrowVelocityScale { get => m_ThrowVelocityScale; set => m_ThrowVelocityScale = Mathf.Max(0f, value); }
        public float Lifetime { get => m_Lifetime; set => m_Lifetime = Mathf.Max(0.1f, value); }
        public bool UseSettingsBounciness { get => m_UseSettingsBounciness; set => m_UseSettingsBounciness = value; }
        public float BaseBounciness { get => m_BaseBounciness; set => m_BaseBounciness = Mathf.Clamp01(value); }
        public float Cooldown { get => m_Cooldown; set => m_Cooldown = Mathf.Max(0f, value); }
    }
}
