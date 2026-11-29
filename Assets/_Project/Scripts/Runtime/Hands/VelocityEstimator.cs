using UnityEngine;

namespace ProyectoAR.Hands
{
    /// <summary>
    /// Estimates linear velocity from timestamped position samples kept in a ring buffer.
    /// Uses the displacement between the oldest and newest sample, which smooths the
    /// jitter of hand tracking better than a single frame difference.
    /// </summary>
    public sealed class VelocityEstimator
    {
        readonly Vector3[] m_Positions;
        readonly float[] m_Times;
        int m_Count;
        int m_Next;

        public VelocityEstimator(int capacity)
        {
            if (capacity < 2)
                capacity = 2;
            m_Positions = new Vector3[capacity];
            m_Times = new float[capacity];
        }

        public int Count => m_Count;

        public void AddSample(Vector3 position, float time)
        {
            m_Positions[m_Next] = position;
            m_Times[m_Next] = time;
            m_Next = (m_Next + 1) % m_Positions.Length;
            if (m_Count < m_Positions.Length)
                m_Count++;
        }

        /// <summary>Zero until at least two samples with different timestamps exist.</summary>
        public Vector3 Velocity
        {
            get
            {
                if (m_Count < 2)
                    return Vector3.zero;

                var newest = (m_Next - 1 + m_Positions.Length) % m_Positions.Length;
                var oldest = (m_Next - m_Count + m_Positions.Length) % m_Positions.Length;
                var dt = m_Times[newest] - m_Times[oldest];
                return dt > Mathf.Epsilon ? (m_Positions[newest] - m_Positions[oldest]) / dt : Vector3.zero;
            }
        }

        public void Clear()
        {
            m_Count = 0;
            m_Next = 0;
        }
    }
}
