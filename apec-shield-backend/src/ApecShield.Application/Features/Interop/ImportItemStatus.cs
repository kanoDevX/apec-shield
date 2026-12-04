namespace ApecShield.Application.Features.Interop;

public enum ImportItemStatus
{
    /// <summary>Imported as it is.</summary>
    Ok = 0,

    /// <summary>Imported, but something the format carries has no equivalent (see the notes).</summary>
    ConvertedWithLoss = 1,

    /// <summary>Not imported (see the notes for the reason).</summary>
    Unsupported = 2,
}
