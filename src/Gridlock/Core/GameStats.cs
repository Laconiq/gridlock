namespace Gridlock.Core
{
    public sealed class GameStats
    {
        public static GameStats? Instance { get; private set; }

        public int TotalKills { get; private set; }

        public void Init()
        {
            Instance = this;
        }

        public void AddKill()
        {
            TotalKills++;
        }

        public void Reset()
        {
            TotalKills = 0;
        }

        public void Shutdown()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
