using UnityEngine;

namespace ProyectoAR.Settings
{
    /// <summary>Applies <see cref="GameSettings.GravityScale"/> to the global physics gravity.</summary>
    public sealed class GravityApplier : MonoBehaviour
    {
        static readonly Vector3 k_EarthGravity = new Vector3(0f, -9.81f, 0f);

        [SerializeField]
        SettingsHub m_SettingsHub;

        public SettingsHub SettingsHub
        {
            get => m_SettingsHub;
            set => m_SettingsHub = value;
        }

        void OnEnable()
        {
            if (m_SettingsHub == null)
            {
                Debug.LogError($"{nameof(GravityApplier)} needs a {nameof(SettingsHub)} reference.", this);
                enabled = false;
                return;
            }

            m_SettingsHub.Settings.Changed += Apply;
        }

        void OnDisable()
        {
            if (m_SettingsHub != null)
                m_SettingsHub.Settings.Changed -= Apply;
            Physics.gravity = k_EarthGravity;
        }

        static void Apply(GameSettings settings) => Physics.gravity = k_EarthGravity * settings.GravityScale;
    }
}
