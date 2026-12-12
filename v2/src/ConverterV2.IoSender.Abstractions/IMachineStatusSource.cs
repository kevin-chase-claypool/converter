namespace ConverterV2.IoSender.Abstractions;

public sealed record MachineStatusSnapshot(
    string State,
    double MachineX,
    double MachineY,
    double MachineA,
    DateTimeOffset Timestamp);

public interface IMachineStatusSource
{
    ValueTask<MachineStatusSnapshot?> ReadSnapshotAsync(CancellationToken cancellationToken);
}
