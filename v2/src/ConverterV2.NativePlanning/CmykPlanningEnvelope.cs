using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class CmykPlanningEnvelope
{
    public static double MachineRadiusMm(
        PlannerMachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        return Math.Min(
            (machine.BedDiameterMm / 2.0) -
            machine.BedMarginMm,
            machine.ReachRadiusMm);
    }

    public static double PlanningRadiusMm(
        PlannerSettings settings,
        double compensationReserveMm)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!double.IsFinite(compensationReserveMm) ||
            compensationReserveMm < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(compensationReserveMm),
                "Compensation reserve must be finite and non-negative.");
        }
        return MachineRadiusMm(settings.Machine) -
            compensationReserveMm -
            (settings.Pen.DiameterMm / 2.0);
    }

    public static double ResolvePlanningRadiusMm(
        PlannerSettings settings,
        BedCompensationProfile? compensation)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return PlanningRadiusMm(
            settings,
            compensation?.ReachReserveMm ?? 0.0);
    }
}
