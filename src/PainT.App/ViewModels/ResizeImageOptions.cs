using PainT.Core.Raster;

namespace PainT.App.ViewModels;

public sealed record ResizeImageOptions(int Width, int Height, ImageResamplingMode Interpolation);