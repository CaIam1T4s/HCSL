namespace HCSL.Core;

public enum ServerMemoryDecision { Normal, Insufficient }

/// <summary>User-selected process-tree memory allowance; 0 on an instance means inherit the global setting.</summary>
public static class ServerMemoryPolicy
{
    public const long MiB = 1024 * 1024;
    public const int DefaultAllocationMiB = 4096;
    public const int MinimumAllocationMiB = 512;
    public const int MaximumAllocationMiB = 131072;
    public static int NormalizeAllocation(int value) => Math.Clamp(value <= 0 ? DefaultAllocationMiB : value, MinimumAllocationMiB, MaximumAllocationMiB);
    public static ServerMemoryDecision Evaluate(long availableBytes, int allocationMiB) =>
        availableBytes < NormalizeAllocation(allocationMiB) * MiB ? ServerMemoryDecision.Insufficient : ServerMemoryDecision.Normal;
}
