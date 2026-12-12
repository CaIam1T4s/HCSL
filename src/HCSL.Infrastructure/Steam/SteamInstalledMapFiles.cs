using System.Text;
using System.Text.RegularExpressions;

namespace HCSL.Infrastructure.Steam;

/// <summary>Matches local files to the depot manifests recorded as installed in Steam's appmanifest.</summary>
internal static class SteamInstalledMapFiles
{
    internal static Dictionary<string, long> Read(string apps, IEnumerable<string> cacheDirectories)
    {
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var record = Path.Combine(apps, "appmanifest_730.acf");
        if (!File.Exists(record) || new FileInfo(record).Length > 1024 * 1024) return result;
        var text = File.ReadAllText(record);
        foreach (Match match in Regex.Matches(text, "\"([0-9]+)\"\\s*\\{\\s*\"manifest\"\\s*\"([0-9]+)\""))
        {
            if (!ulong.TryParse(match.Groups[1].Value, out var depot) || !ulong.TryParse(match.Groups[2].Value, out var manifest)) continue;
            foreach (var cache in cacheDirectories.Where(Directory.Exists))
            {
                var path = Path.Combine(cache, $"{depot}_{manifest}.manifest");
                if (!File.Exists(path)) continue;
                try
                {
                    foreach (var file in ReadManifest(path, depot, manifest)) result[file.Key] = file.Value;
                    break;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException or InvalidDataException)
                {
                    // An incomplete cache is not evidence that a map is part of the installed game.
                }
            }
        }
        return result;
    }

    private static Dictionary<string, long> ReadManifest(string path, ulong depot, ulong manifest)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        byte[] Section(uint magic, int maximum)
        {
            if (reader.ReadUInt32() != magic) throw new InvalidDataException("Invalid Steam manifest section.");
            var length = reader.ReadUInt32();
            if (length > maximum || length > stream.Length - stream.Position) throw new InvalidDataException("Invalid Steam manifest size.");
            return reader.ReadBytes((int)length);
        }
        var payload = Section(0x71f617d0, 64 * 1024 * 1024);
        var metadata = new Proto(Section(0x1f4812be, 4096));
        ulong depotId = 0, manifestId = 0, encrypted = 0;
        while (metadata.Next(out var field, out var wire))
        {
            if (field == 1 && wire == 0) depotId = metadata.Number();
            else if (field == 2 && wire == 0) manifestId = metadata.Number();
            else if (field == 4 && wire == 0) encrypted = metadata.Number();
            else metadata.Skip(wire);
        }
        if (depotId != depot || manifestId != manifest || encrypted != 0)
            throw new InvalidDataException("Steam manifest does not describe the installed depot.");
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var files = new Proto(payload);
        while (files.Next(out var field, out var wire))
        {
            if (field != 1 || wire != 2) { files.Skip(wire); continue; }
            var file = new Proto(files.Bytes());
            string? name = null;
            long size = -1;
            while (file.Next(out var member, out var kind))
            {
                if (member == 1 && kind == 2) name = Encoding.UTF8.GetString(file.Bytes()).Replace('\\', '/');
                else if (member == 2 && kind == 0) size = checked((long)file.Number());
                else file.Skip(kind);
            }
            if (name is not null && size >= 0 && name.StartsWith("game/csgo/maps/", StringComparison.OrdinalIgnoreCase))
                result[name] = size;
        }
        return result;
    }

    private ref struct Proto(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> remaining = data;
        internal bool Next(out int field, out int wire)
        {
            field = wire = 0;
            if (remaining.IsEmpty) return false;
            var key = Number();
            field = checked((int)(key >> 3)); wire = (int)(key & 7);
            if (field == 0) throw new InvalidDataException("Invalid protobuf field.");
            return true;
        }
        internal ulong Number()
        {
            ulong value = 0;
            for (var shift = 0; shift < 64; shift += 7)
            {
                if (remaining.IsEmpty) throw new InvalidDataException("Truncated protobuf number.");
                var item = remaining[0]; remaining = remaining[1..];
                if (shift == 63 && item > 1) throw new InvalidDataException("Oversized protobuf number.");
                value |= (ulong)(item & 127) << shift;
                if (item < 128) return value;
            }
            throw new InvalidDataException("Oversized protobuf number.");
        }
        internal ReadOnlySpan<byte> Bytes()
        {
            var size = checked((int)Number());
            if (size > remaining.Length) throw new InvalidDataException("Truncated protobuf bytes.");
            var bytes = remaining[..size]; remaining = remaining[size..]; return bytes;
        }
        internal void Skip(int wire)
        {
            if (wire == 0) { Number(); return; }
            if (wire == 2) { Bytes(); return; }
            var size = wire switch { 1 => 8, 5 => 4, _ => throw new InvalidDataException("Unsupported protobuf wire type.") };
            if (size > remaining.Length) throw new InvalidDataException("Truncated protobuf field.");
            remaining = remaining[size..];
        }
    }
}
