namespace Game;

/// <summary>Delegates placement, support checks and toggling to original code.</summary>
public sealed class SubsystemWatertightTrapdoorBlockBehavior : SubsystemTrapdoorBlockBehavior
{
    private static readonly int[] s_handledBlocks = { WatertightTrapdoorBlock.Index };

    public override int[] HandledBlocks => s_handledBlocks;
}
