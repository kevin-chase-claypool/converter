namespace ConverterV2.Domain.Primitives;

public static class PlotterMachineGeometry
{
    public const double MillimetersPerInch = 25.4;
    public const double BedBoundaryDiameterInches = 18.1;
    public const double DrawAreaDiameterInches = 14.0;
    public const double BedBoundaryDiameterMm =
        BedBoundaryDiameterInches *
        MillimetersPerInch;
    public const double DrawAreaDiameterMm =
        DrawAreaDiameterInches *
        MillimetersPerInch;
    public const double BedBoundaryRadiusMm =
        BedBoundaryDiameterMm / 2.0;
    public const double DrawAreaRadiusMm =
        DrawAreaDiameterMm / 2.0;
}
