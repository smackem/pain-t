using PainT.Core;

namespace PainT.App.ViewModels;

public enum BackgroundKind
{
    Transparent,
    White,
    Black,
}

public sealed record NewDocumentOptions(int Width, int Height, BackgroundKind Background)
{
    public const int DefaultWidth = 1024;

    public const int DefaultHeight = 1024;

    public Rgba32 BackgroundColor => Background switch
    {
        BackgroundKind.White => Rgba32.White,
        BackgroundKind.Black => Rgba32.Black,
        _ => Rgba32.Transparent,
    };
}
