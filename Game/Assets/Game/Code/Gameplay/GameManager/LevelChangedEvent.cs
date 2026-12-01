using Game.General;

namespace Game.Gameplay
{
    public sealed class LevelChangedEvent : IGameEvent
    {
        public readonly GameContext GameContext;

        public LevelChangedEvent(GameContext gameContext)
        {
            GameContext = gameContext;
        }
    }
}
