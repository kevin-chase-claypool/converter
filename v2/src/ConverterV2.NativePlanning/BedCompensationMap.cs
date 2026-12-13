using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public interface IBedCompensationMap
{
    string Fingerprint { get; }

    double CoverageRadiusMm { get; }

    double MaxCorrectionMm { get; }

    double ReachReserveMm { get; }

    bool Identity { get; }

    BedCompensationInfo ToInfo();

    Point2 Correction(
        double angleDegrees,
        double xMm,
        double yMm);

    MachinePosition Map(
        Point2 bedPoint,
        double angleDegrees,
        bool rotateBedGeometry,
        double driveRatio);

    int SubdivisionSteps(
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        double toleranceMm);
}

internal static class BedCompensationMath
{
    private const double Epsilon = 1e-9;
    private const int FastProbeSamples = 4;
    private const int FullProbeSamples = 16;
    private const double FastProbeToleranceFraction = 0.25;

    public static int SubdivisionSteps(
        IBedCompensationMap map,
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        double toleranceMm)
    {
        if (map.Identity)
        {
            return 1;
        }
        var tolerance = Math.Max(toleranceMm, 1e-6);
        var startMachine = map.Map(
            startBed,
            startTheta,
            rotateBedGeometry,
            driveRatio);
        var endMachine = map.Map(
            endBed,
            endTheta,
            rotateBedGeometry,
            driveRatio);
        var chordX = endMachine.X - startMachine.X;
        var chordY = endMachine.Y - startMachine.Y;
        var chord = Math.Sqrt((chordX * chordX) + (chordY * chordY));
        if (chord <= Epsilon)
        {
            return 1;
        }

        var quickWorst = ProbeDeviation(
            map,
            startBed,
            endBed,
            startTheta,
            endTheta,
            rotateBedGeometry,
            driveRatio,
            startMachine,
            chordX,
            chordY,
            chord,
            FastProbeSamples);
        if (quickWorst <= tolerance * FastProbeToleranceFraction)
        {
            return 1;
        }
        var worst = ProbeDeviation(
            map,
            startBed,
            endBed,
            startTheta,
            endTheta,
            rotateBedGeometry,
            driveRatio,
            startMachine,
            chordX,
            chordY,
            chord,
            FullProbeSamples);
        return Math.Clamp(
            (int)Math.Ceiling(worst / tolerance),
            1,
            600);
    }

    private static double ProbeDeviation(
        IBedCompensationMap map,
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        MachinePosition startMachine,
        double chordX,
        double chordY,
        double chord,
        int samples)
    {
        var worst = 0.0;
        for (var index = 1; index < samples; index++)
        {
            var fraction = (double)index / samples;
            var bed = new Point2(
                startBed.X + ((endBed.X - startBed.X) * fraction),
                startBed.Y + ((endBed.Y - startBed.Y) * fraction));
            var angle =
                startTheta + ((endTheta - startTheta) * fraction);
            var actual = map.Map(
                bed,
                angle,
                rotateBedGeometry,
                driveRatio);
            var expectedX =
                startMachine.X + (chordX * fraction);
            var expectedY =
                startMachine.Y + (chordY * fraction);
            var deviation = Math.Abs(
                ((actual.X - expectedX) * chordY) -
                ((actual.Y - expectedY) * chordX)) /
                chord;
            worst = Math.Max(worst, deviation);
        }
        return worst;
    }
}
