using System.Text.Json;
using HCSL.Core;
using HCSL.Infrastructure.Server;

namespace HCSL.ServerTests;

public static class ServerMemoryTests
{
    public static void Run()
    {
        EnsureAllowed(512 * ServerMemoryPolicy.MiB, 512);
        EnsureAllowed(4096 * ServerMemoryPolicy.MiB, 4096);
        EnsureAllowed(4095 * ServerMemoryPolicy.MiB, 4096);
        EnsureAllowed(3072 * ServerMemoryPolicy.MiB, 4096);
        EnsureAllowed(8192 * ServerMemoryPolicy.MiB, 8192);
        var command = JsonSerializer.Deserialize<ServerCommand>("{\"Action\":0}")!;
        if (command.MemoryAllocationMiB != ServerMemoryPolicy.DefaultAllocationMiB)
            throw new Exception("New server commands must use the default allocation.");
        var explicitAllocation = new ServerCommand(ServerAction.Start, MemoryAllocationMiB: 8192);
        if (JsonSerializer.Deserialize<ServerCommand>(JsonSerializer.Serialize(explicitAllocation))!.MemoryAllocationMiB != 8192)
            throw new Exception("Memory allocation was lost across JSON.");
        Console.WriteLine("PASS memory.policy-allocation-floor-and-json-roundtrip");
    }
    private static void EnsureAllowed(long available, int allocation)
    {
        try { ServerPreparation.EnforceMemory(available, allocation); }
        catch (Exception error) { throw new Exception("Memory availability must not block server startup.", error); }
    }
}
