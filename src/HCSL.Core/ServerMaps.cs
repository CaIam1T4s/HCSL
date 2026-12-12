using System.Globalization;
namespace HCSL.Core;

public enum ServerMapKind { Standard, Workshop, WorkshopCollection, Custom }
public sealed record ServerMapTarget(ServerMapKind Kind, string Value);
public static class ServerMapRules
{
    /// <summary>
    /// CS2 cannot start on a Workshop collection alone: with no initial map it stays in Idle,
    /// never initialises the game server or Steam Workshop, and the launcher sees a startup timeout.
    /// A built-in map boots the game server; the collection command then downloads and takes over.
    /// </summary>
    public const string CollectionSeedMap = "de_dust2";

    public static void Validate(ServerMapTarget target)
    {
        var value = target.Value;
        var valid = target.Kind switch
        {
            ServerMapKind.Standard => TryValidateStandard(value),
            ServerMapKind.Custom => TryValidateStandard(value),
            ServerMapKind.Workshop => WorkshopId(value),
            ServerMapKind.WorkshopCollection => WorkshopId(value),
            _ => false
        };
        if (!valid) throw new InstanceException("HCSL-MAP-INVALID", "普通地图需填写名称（字母、数字、下划线）；工坊单图/合集需填写正整数 ID，不接受网址或命令。ID 是否可用由 Steam/CS2 验证。");
    }

    public static bool TryValidateStandard(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length <= 100 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') && !value.All(char.IsAsciiDigit);

    public static bool TryValidateWorkshopId(string? value) => value is not null && WorkshopId(value);

    /// <summary>
    /// Extracts a Workshop id from what people paste into a field: the bare id, or a community/workshop link that
    /// carries it in <c>?id=</c>. The rule stays "ids only": nothing is fetched and no URL is stored.
    /// </summary>
    public static ServerMapTarget ParseWorkshopInput(string? input, ServerMapKind kind = ServerMapKind.Workshop)
    {
        var text = input?.Trim() ?? "";
        if (text.Length == 0) throw new InstanceException("HCSL-MAP-INPUT", "请输入工坊 ID 或工坊链接。");
        var id = text;
        var marker = text.IndexOf("id=", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
        {
            id = new string(text[(marker + 3)..].TakeWhile(char.IsAsciiDigit).ToArray());
        }
        else if (!text.All(char.IsAsciiDigit))
        {
            // A link without ?id= (for example the plain file page) is not something we can resolve offline.
            throw new InstanceException("HCSL-MAP-INPUT", "无法从输入中识别工坊 ID；请粘贴包含 id= 的工坊链接或直接填写数字 ID。");
        }
        var target = new ServerMapTarget(kind, id);
        Validate(target);
        return target;
    }
    private static bool WorkshopId(string value) => !string.IsNullOrEmpty(value) && value.Length <= 20 && value[0] != '0' && value.All(char.IsAsciiDigit) && ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0;
    public static string Label(ServerMapTarget target) => target.Kind switch
    {
        ServerMapKind.Workshop => "Workshop #" + target.Value,
        ServerMapKind.WorkshopCollection => "Collection #" + target.Value,
        ServerMapKind.Custom => "Custom map: " + target.Value,
        _ => target.Value
    };
    public static string ChangeCommand(ServerMapTarget target)
    {
        Validate(target);
        return target.Kind switch
        {
            ServerMapKind.Workshop => "host_workshop_map " + target.Value,
            ServerMapKind.WorkshopCollection => "host_workshop_collection " + target.Value,
            ServerMapKind.Custom => throw new InstanceException("HCSL-MAP-CUSTOM-SOURCE", "该第三方地图没有可确认的 Workshop ID。请在 Steam Workshop 订阅或登记地图 ID 后再切换，避免其他玩家无法下载地图。"),
            _ => "changelevel " + target.Value
        };
    }
    public static string[] StartupArguments(ServerMapTarget target, string? mapGroup = null)
    {
        Validate(target);
        if (target.Kind == ServerMapKind.WorkshopCollection)
        {
            if (mapGroup is not null) throw new InstanceException("HCSL-MAPGROUP-NAME", "A workshop collection cannot be combined with a native map group.");
            return ["+map", CollectionSeedMap, "+host_workshop_collection", target.Value];
        }
        string[] direct = [target.Kind == ServerMapKind.Workshop ? "+host_workshop_map" : "+map", target.Value];
        if (mapGroup is null) return direct;
        if (target.Kind != ServerMapKind.Standard || !IsMapGroupName(mapGroup))
            throw new InstanceException("HCSL-MAPGROUP-NAME", "A native map group can only start a standard map and must use a launcher-generated name.");
        return ["+mapgroup", mapGroup, .. direct];
    }
    internal static bool IsMapGroupName(string name) => name.Length is > 6 and <= 38 && name.StartsWith("hcsl_", StringComparison.Ordinal) && name[5..].All(char.IsAsciiHexDigitLower);
}
/// <summary>
/// Builds the one explicit recovery command for a CS2 end-of-match transition that
/// requested an empty map. Only a bare standard map name or a workshop ID is accepted;
/// anything else is left to the operator instead of being interpreted as console input.
/// </summary>
public static class ServerMapRecovery
{
    public static string? Command(string? target, ServerMapKind presetKind)
    {
        if (string.IsNullOrWhiteSpace(target)) return null;
        target = target.Trim();
        var kind = target.All(char.IsAsciiDigit) ? ServerMapKind.Workshop : ServerMapKind.Standard;
        if (presetKind == ServerMapKind.WorkshopCollection)
        {
            if (kind != ServerMapKind.Standard) return null;
            try { ServerMapRules.Validate(new(ServerMapKind.Standard, target)); return "ds_workshop_changelevel " + target; }
            catch (InstanceException) { return null; }
        }
        if (kind == ServerMapKind.Workshop && presetKind != ServerMapKind.Workshop) return null;
        try { return ServerMapRules.ChangeCommand(new(kind, target)); }
        catch (InstanceException) { return null; }
    }
}
public enum ServerMapPhase { None, DownloadObserved, DownloadFailed, Loading, Ready, Unconfirmed }
public sealed record ServerMapProgress(ServerMapPhase Phase);
