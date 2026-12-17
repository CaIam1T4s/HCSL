using System.Text.Json;
using HCSL.Core;
using HCSL.Infrastructure.Server;

namespace HCSL.ServerTests;

public static class ServerMemoryTests
{
    public static void Run()
    {
        Expect(512 * ServerMemoryPolicy.MiB, 512, null);
        Expect(4096 * ServerMemoryPolicy.MiB, 4096, null);
        Expect(4095 * ServerMemoryPolicy.MiB, 4096, "HCSL-SERVER-MEMORY");
        Expect(3072 * ServerMemoryPolicy.MiB, 4096, "HCSL-SERVER-MEMORY");
        Expect(8192 * ServerMemoryPolicy.MiB, 8192, null);
        var command = JsonSerializer.Deserialize<ServerCommand>("{\"Action\":0}")!;
        if (command.MemoryAllocationMiB != ServerMemoryPolicy.DefaultAllocationMiB)
            throw new Exception("New server commands must use the default allocation.");
        var explicitAllocation = new ServerCommand(ServerAction.Start, MemoryAllocationMiB: 8192);
        if (JsonSerializer.Deserialize<ServerCommand>(JsonSerializer.Serialize(explicitAllocation))!.MemoryAllocationMiB != 8192)
            throw new Exception("Memory allocation was lost across JSON.");
        Console.WriteLine("PASS memory.policy-allocation-floor-and-json-roundtrip");
    }
    private static void Expect(long available, int allocation, string? code)
    {
        try { ServerPreparation.EnforceMemory(available, allocation); }
        catch (ServerException error)
        {
            if (error.Code == code) return;
            throw;
        }
        if (code is not null) throw new Exception("Memory gate did not reject: " + code);
    }
}
