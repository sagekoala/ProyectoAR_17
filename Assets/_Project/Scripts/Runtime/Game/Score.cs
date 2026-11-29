using System;

namespace ProyectoAR.Game
{
    /// <summary>Score of the current round. Pure logic, no Unity dependencies.</summary>
    public sealed class Score
    {
        public int Value { get; private set; }
        public int TargetsHit { get; private set; }

        public event Action<Score> Changed;

        public void AddHit(int points)
        {
            if (points < 0)
                throw new ArgumentOutOfRangeException(nameof(points), points, "Points cannot be negative.");
            Value += points;
            TargetsHit++;
            Changed?.Invoke(this);
        }

        public void Reset()
        {
            Value = 0;
            TargetsHit = 0;
            Changed?.Invoke(this);
        }
    }
}
