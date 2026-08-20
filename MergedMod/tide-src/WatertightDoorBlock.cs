namespace Game;

/// <summary>
/// A wooden door reinforced with packed earth. Door cells remain fluid
/// blockers in both open and closed states, creating a stable underwater
/// airlock without custom water simulation.
/// </summary>
public sealed class WatertightDoorBlock : DoorBlock
{
    public const int Index = 826;

    public WatertightDoorBlock()
        : base("Models/WoodenDoor", 0.0625f)
    {
    }
}
