using ProyectoAR.Hands;
using ProyectoAR.Settings;
using UnityEngine;

namespace ProyectoAR.Spells
{
    /// <summary>
    /// Binds one <see cref="HandGestureDetector"/> to one <see cref="SpellDefinition"/>:
    /// performing the gesture casts the spell from that hand.
    /// </summary>
    public sealed class SpellCaster : MonoBehaviour
    {
        const float k_TipOffset = 0.05f;

        [SerializeField]
        HandGestureDetector m_Gesture;

        [SerializeField]
        SpellDefinition m_Spell;

        [SerializeField]
        SettingsHub m_SettingsHub;

        Projectile m_Held;
        float m_LastCastTime = float.NegativeInfinity;

        public HandGestureDetector Gesture { get => m_Gesture; set => m_Gesture = value; }
        public SpellDefinition Spell { get => m_Spell; set => m_Spell = value; }
        public SettingsHub SettingsHub { get => m_SettingsHub; set => m_SettingsHub = value; }

        void OnEnable()
        {
            if (m_Gesture == null || m_Spell == null || m_Spell.ProjectilePrefab == null || m_SettingsHub == null)
            {
                Debug.LogError($"{nameof(SpellCaster)} on '{name}' is missing references.", this);
                enabled = false;
                return;
            }

            m_Gesture.Performed += OnPerformed;
            m_Gesture.Ended += OnEnded;
        }

        void OnDisable()
        {
            if (m_Gesture != null)
            {
                m_Gesture.Performed -= OnPerformed;
                m_Gesture.Ended -= OnEnded;
            }

            if (m_Held != null)
                Destroy(m_Held.gameObject);
            m_Held = null;
        }

        void Update()
        {
            if (m_Held != null)
                m_Held.Hold(m_Gesture.PalmPose.position);
        }

        void OnPerformed(HandGestureDetector gesture)
        {
            if (Time.time - m_LastCastTime < m_Spell.Cooldown || m_Held != null)
                return;
            m_LastCastTime = Time.time;

            switch (m_Spell.CastMode)
            {
                case CastMode.Shoot:
                    var direction = gesture.IndexDirection;
                    var projectile = Spawn(gesture.IndexTipPose.position + direction * k_TipOffset);
                    projectile.Launch(direction * m_Spell.ShootSpeed);
                    break;
                case CastMode.HoldAndThrow:
                    m_Held = Spawn(gesture.PalmPose.position);
                    m_Held.Hold(gesture.PalmPose.position);
                    break;
            }
        }

        void OnEnded(HandGestureDetector gesture)
        {
            if (m_Held == null)
                return;
            m_Held.Launch(gesture.PalmVelocity * m_Spell.ThrowVelocityScale);
            m_Held = null;
        }

        Projectile Spawn(Vector3 position)
        {
            var projectile = Instantiate(m_Spell.ProjectilePrefab, position, Quaternion.identity);
            var bounciness = m_Spell.UseSettingsBounciness ? m_SettingsHub.Settings.Bounciness : m_Spell.BaseBounciness;
            projectile.Initialize(bounciness, m_Spell.Lifetime);
            return projectile;
        }
    }
}
