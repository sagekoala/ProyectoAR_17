using UnityEngine;

namespace ProyectoAR.Settings
{
    /// <summary>
    /// Scene owner of the <see cref="GameSettings"/> instance. Other components get
    /// the settings through a serialized reference to this hub instead of a global.
    /// </summary>
    public sealed class SettingsHub : MonoBehaviour
    {
        [SerializeField]
        GameSettings m_Settings = new GameSettings();

        public GameSettings Settings => m_Settings;

        void Start()
        {
            // Start (not Awake) so that every listener has subscribed in OnEnable first.
            m_Settings.Validate();
        }
    }
}
