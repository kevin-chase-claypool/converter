namespace ConverterV2.IoSender.Abstractions;

public interface IMachineJobBoundary
{
    bool CanOwnMotion { get; }
}
