namespace Sentils.Gameplay
{
    /// <summary>
    /// State-machine alur utama (Figma Flow 2 + Flow 3).
    /// LevelSetup -> PlayerTurn -> PhysicsResolution -> ShotScoring -> EndOfTurnCheck
    /// lalu ke LevelClear / GameOver / PostLevelShop / Victory.
    /// </summary>
    public enum GameFlowState
    {
        LevelSetup,
        PlayerTurn,
        PhysicsResolution,
        ShotScoring,
        EndOfTurnCheck,
        LevelClear,
        GameOver,
        PostLevelShop,
        Victory,
        Paused
    }
}
