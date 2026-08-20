namespace Game;

/// <summary>Uses the original door lifecycle and interaction code.</summary>
public sealed class SubsystemWatertightDoorBlockBehavior : SubsystemDoorBlockBehavior
{
    private static readonly int[] s_handledBlocks = { WatertightDoorBlock.Index };

    public override int[] HandledBlocks => s_handledBlocks;
}
