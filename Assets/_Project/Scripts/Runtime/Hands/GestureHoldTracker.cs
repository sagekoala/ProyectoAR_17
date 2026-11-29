namespace ProyectoAR.Hands
{
    /// <summary>What happened to a gesture on a given update.</summary>
    public enum GestureTransition
    {
        None,
        Performed,
        Ended,
    }

    /// <summary>
    /// Debounces a raw per-frame "shape detected" signal: the gesture is performed only
    /// after it has been held continuously for <see cref="MinimumHoldTime"/> seconds,
    /// and ends as soon as it is no longer detected. Pure logic, no Unity dependencies.
    /// </summary>
    public sealed class GestureHoldTracker
    {
        bool m_WasDetected;
        float m_HoldStartTime;

        public GestureHoldTracker(float minimumHoldTime)
        {
            MinimumHoldTime = minimumHoldTime < 0f ? 0f : minimumHoldTime;
        }

        public float MinimumHoldTime { get; }

        /// <summary>True between the Performed and the Ended transitions.</summary>
        public bool IsPerformed { get; private set; }

        public GestureTransition Update(bool detected, float time)
        {
            if (!detected)
            {
                m_WasDetected = false;
                if (!IsPerformed)
                    return GestureTransition.None;
                IsPerformed = false;
                return GestureTransition.Ended;
            }

            if (!m_WasDetected)
            {
                m_WasDetected = true;
                m_HoldStartTime = time;
            }

            if (IsPerformed || time - m_HoldStartTime < MinimumHoldTime)
                return GestureTransition.None;

            IsPerformed = true;
            return GestureTransition.Performed;
        }

        public void Reset()
        {
            m_WasDetected = false;
            IsPerformed = false;
        }
    }
}
