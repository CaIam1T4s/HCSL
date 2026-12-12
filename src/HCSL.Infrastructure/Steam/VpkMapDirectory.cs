using System.Buffers.Binary;
using System.Text;

namespace HCSL.Infrastructure.Steam;

/// <summary>Reads bounded VPK directory metadata only; never extracts or loads map payloads.</summary>
internal static class VpkMapDirectory
{
    internal static string[] Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        if (reader.ReadUInt32() != 0x55aa1234) throw new InvalidDataException("Invalid VPK header.");
        var version = reader.ReadUInt32();
        var size = reader.ReadUInt32();
        if (version is not (1 or 2) || size > 16 * 1024 * 1024) throw new InvalidDataException("Unsupported VPK directory.");
        var start = version == 2 ? 28 : 12;
        if (start + (long)size > stream.Length) throw new InvalidDataException("Truncated VPK directory.");
        stream.Position = start;
        var data = reader.ReadBytes((int)size);
        var position = 0;
        string Text()
        {
            var end = Array.IndexOf(data, (byte)0, position);
            if (end < position || end - position > 4096) throw new InvalidDataException("Invalid VPK path.");
            var text = Encoding.UTF8.GetString(data, position, end - position);
            position = end + 1;
            return text;
        }
        var maps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (position < data.Length)
        {
            var extension = Text();
            if (extension.Length == 0) break;
            while (position < data.Length)
            {
                var directory = Text();
                if (directory.Length == 0) break;
                while (position < data.Length)
                {
                    var name = Text();
                    if (name.Length == 0) break;
                    if (position + 18 > data.Length || BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position + 16)) != ushort.MaxValue)
                        throw new InvalidDataException("Invalid VPK directory entry.");
                    var preload = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position + 4));
                    position += 18 + preload;
                    if (position > data.Length) throw new InvalidDataException("Truncated VPK preload data.");
                    if (directory.Equals("maps", StringComparison.OrdinalIgnoreCase) &&
                        extension.Equals("vpk", StringComparison.OrdinalIgnoreCase) && HCSL.Core.ServerMapRules.TryValidateStandard(name))
                        maps.Add(name);
                }
            }
        }
        return maps.ToArray();
    }
}
