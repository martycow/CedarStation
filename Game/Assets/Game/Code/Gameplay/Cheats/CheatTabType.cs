#if UNITY_EDITOR || DEV_BUILD
namespace Game.Gameplay
{
    public enum CheatTabType : byte
    {
        Teleport = 0,
        Player = 1,
        Time = 2,
        Events = 3,
        Saves = 4
    }
}
#endif
