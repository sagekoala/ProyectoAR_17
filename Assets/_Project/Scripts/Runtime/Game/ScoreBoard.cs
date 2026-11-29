using ProyectoAR.Targets;
using TMPro;
using UnityEngine;

namespace ProyectoAR.Game
{
    /// <summary>
    /// Counts target hits and shows the score on a world-space text that lazily
    /// follows the player's view (stays put until the head turns away).
    /// </summary>
    public sealed class ScoreBoard : MonoBehaviour
    {
        [SerializeField]
        TargetSpawner m_Spawner;

        [SerializeField]
        TMP_Text m_Text;

        [SerializeField]
        Transform m_Head;

        [SerializeField, Tooltip("Position relative to the head: right, up, forward (m).")]
        Vector3 m_Offset = new Vector3(0f, 0.25f, 1.2f);

        [SerializeField, Tooltip("Degrees the head can turn before the board starts following.")]
        float m_FollowAngle = 35f;

        [SerializeField]
        float m_FollowSpeed = 3f;

        readonly Score m_Score = new Score();
        bool m_Following = true;

        public TargetSpawner Spawner { get => m_Spawner; set => m_Spawner = value; }
        public TMP_Text Text { get => m_Text; set => m_Text = value; }
        public Transform Head { get => m_Head; set => m_Head = value; }
        public Score Score => m_Score;

        void OnEnable()
        {
            if (m_Spawner == null || m_Text == null || m_Head == null)
            {
                Debug.LogError($"{nameof(ScoreBoard)} is missing references.", this);
                enabled = false;
                return;
            }

            m_Spawner.TargetHit += OnTargetHit;
            m_Score.Changed += Refresh;
            Refresh(m_Score);
        }

        void OnDisable()
        {
            if (m_Spawner != null)
                m_Spawner.TargetHit -= OnTargetHit;
            m_Score.Changed -= Refresh;
        }

        void LateUpdate()
        {
            var flatForward = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-4f)
                return;
            flatForward.Normalize();

            var desired = m_Head.position + Quaternion.LookRotation(flatForward) * m_Offset;
            var toBoard = Vector3.ProjectOnPlane(transform.position - m_Head.position, Vector3.up);
            if (Vector3.Angle(flatForward, toBoard) > m_FollowAngle)
                m_Following = true;

            if (m_Following)
            {
                transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-m_FollowSpeed * Time.deltaTime));
                if (Vector3.Distance(transform.position, desired) < 0.02f)
                    m_Following = false;
            }

            // Text faces the player (TMP text reads along +Z away from the viewer).
            var away = transform.position - m_Head.position;
            if (away.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        public void ResetScore() => m_Score.Reset();

        void OnTargetHit(Target target) => m_Score.AddHit(target.Points);

        void Refresh(Score score) => m_Text.text = $"Puntos: {score.Value}";
    }
}
