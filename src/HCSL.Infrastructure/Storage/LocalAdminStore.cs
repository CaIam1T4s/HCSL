using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Core;
namespace HCSL.Infrastructure.Storage;

/// <summary>
/// CounterStrikeSharp admin list (<c>addons/counterstrikesharp/configs/admins.json</c> + <c>admin_groups.json</c>).
/// Edits are minimal text splices so comments, ordering and formatting in a hand-maintained file survive.
/// </summary>
public sealed class LocalAdminStore : IAdminStore
{
    private const string FrameworkId = AdminRules.CounterStrikeSharp;
    private const string AdminsFile = "admins.json";
    private const string GroupsFile = "admin_groups.json";
    private static readonly JsonDocumentOptions Tolerant = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public AdminResult Execute(WorkspaceRequest workspace, AdminCommand command)
    {
        if (!Enum.IsDefined(command.Action) || command.InstanceId == Guid.Empty || command.PresetId == Guid.Empty)
            throw new InstanceException("HCSL-ADMIN-REQUEST", "An admin action with stable instance/preset IDs is required.");
        // Admin lists are edited while the server runs (that is how reload takes effect), so this store must not
        // take the exclusive management lease, and the "server session" marker must not block it either: the file
        // hash in the command is the concurrency guard, and an unrecovered session is reported by the daemon.
        var paths = LocalWorkspaceManager.ConfiguredOrDefault(workspace);
        return ExecuteRoot(Path.Combine(paths.DataRoot, "instances"), command);
    }

    private AdminResult ExecuteRoot(string instancesRoot, AdminCommand command)
    {
        var preset = PresetPath(instancesRoot, command.InstanceId, command.PresetId);
        var enabled = EnabledFrameworks(Path.Combine(preset, "plugins.json"));
        // Script frameworks are exclusive, so at most one admin source applies to a preset.
        if (enabled.Contains("counterstrikesharp"))
            return command.GroupMutations is null ? CounterStrikeSharp(preset, command) : CounterStrikeSharpGroups(preset, command);
        if (command.GroupMutations is not null)
            throw new InstanceException("HCSL-ADMIN-GROUP-UNSUPPORTED", "This framework's permission group format cannot be edited by HCSL yet.");
        if (enabled.Contains("source2mod")) return Source2Mod(preset, command);
        if (enabled.Contains("swiftlys2")) return SwiftlyS2(preset, command);
        throw new InstanceException("HCSL-ADMIN-SOURCE", "This preset enables no supported scripting framework; the panel has no admin source.");
    }

    private AdminResult SwiftlyS2(string preset, AdminCommand command)
    {
        // Deploy maps the framework's configs to a preset-owned directory, so edits survive redeployment.
        var configs = Path.Combine(preset, "framework-data", "swiftlys2", "configs");
        Safe(configs);
        var path = Path.Combine(configs, SwiftlyS2AdminFile.FileName);
        if (command.Action == AdminAction.List) return new(SwiftlyS2AdminFile.Read(path, command), "HCSL-ADMIN-OK", []);
        var hash = File.Exists(path) ? Hash(path) : "";
        if (!string.Equals(hash, command.ExpectedHash ?? "", StringComparison.OrdinalIgnoreCase))
            throw new InstanceException("HCSL-ADMIN-CONFLICT", "The admin file changed outside HCSL. Reload the list before saving; your draft was not written.");
        AdminRules.Validate(command.Mutations, command.InitGroups);
        var warnings = new List<string>();
        var before = File.Exists(path) ? File.ReadAllText(path) : "";
        if (command.InitGroups && before.Trim().Length == 0)
            warnings.Add("Created permissions.jsonc skeleton; define PermissionGroups, then grant with --groups.");
        var text = SwiftlyS2AdminFile.Apply(before, command, out var applied, warnings);
        if (text != before)
        {
            Directory.CreateDirectory(configs);
            Backup(preset, path, SwiftlyS2AdminFile.Capabilities.SourceId, SwiftlyS2AdminFile.FileName);
            WriteAtomic(path, text);
        }
        var snapshot = SwiftlyS2AdminFile.Read(path, command);
        foreach (var warning in warnings) snapshot = snapshot with { Warnings = [.. snapshot.Warnings, warning] };
        return new(snapshot, "HCSL-ADMIN-WRITTEN", applied, null);
    }

    private AdminResult Source2Mod(string preset, AdminCommand command)
    {
        var configs = Path.Combine(preset, "addons", "source2mod", "configs");
        Safe(configs);
        var path = Path.Combine(configs, Source2ModAdminFile.FileName);
        if (command.Action == AdminAction.List) return new(Source2ModAdminFile.Read(path, command), "HCSL-ADMIN-OK", []);
        var hash = File.Exists(path) ? Hash(path) : "";
        if (!string.Equals(hash, command.ExpectedHash ?? "", StringComparison.OrdinalIgnoreCase))
            throw new InstanceException("HCSL-ADMIN-CONFLICT", "The admin file changed outside HCSL. Reload the list before saving; your draft was not written.");
        AdminRules.Validate(command.Mutations, command.InitGroups);
        var warnings = new List<string>();
        var before = File.Exists(path) ? File.ReadAllText(path) : "";
        if (command.InitGroups && before.Trim().Length == 0)
            warnings.Add("Created permissions.json skeleton; define groups first, then grant with --groups or --flags.");
        var text = Source2ModAdminFile.Apply(path, command, out var applied, warnings);
        if (text != before)
        {
            Backup(preset, path, Source2ModAdminFile.Capabilities.SourceId, Source2ModAdminFile.FileName);
            WriteAtomic(path, text);
        }
        var snapshot = Source2ModAdminFile.Read(path, command with { Offset = 0, Limit = AdminRules.MaxPageSize });
        foreach (var warning in warnings) snapshot = snapshot with { Warnings = [.. snapshot.Warnings, warning] };
        return new(snapshot, "HCSL-ADMIN-WRITTEN", applied, null);
    }

    private static AdminResult CounterStrikeSharp(string preset, AdminCommand command)
    {
        var configs = Path.Combine(preset, "addons", "counterstrikesharp", "configs");
        Safe(configs);
        var adminsPath = Path.Combine(configs, AdminsFile);
        var groupsPath = Path.Combine(configs, GroupsFile);

        if (command.Action == AdminAction.List) return new(ReadSnapshot(adminsPath, groupsPath, command), "HCSL-ADMIN-OK", []);

        var before = File.Exists(adminsPath) ? File.ReadAllText(adminsPath) : "{\n}\n";
        var hash = Hash(adminsPath);
        if (!string.Equals(hash, command.ExpectedHash ?? "", StringComparison.OrdinalIgnoreCase))
            throw new InstanceException("HCSL-ADMIN-CONFLICT", "The admin file changed outside HCSL. Reload the list before saving; your draft was not written.");
        AdminRules.Validate(command.Mutations, command.InitGroups);
        var warnings = new List<string>();
        if (command.InitGroups && !File.Exists(groupsPath))
        {
            Directory.CreateDirectory(configs);
            WriteAtomic(groupsPath, AdminRules.DefaultGroupsJson());
            warnings.Add("Created " + GroupsFile + " with the conservative group " + AdminRules.DefaultGroupName + ".");
        }
        if (!File.Exists(groupsPath) && command.Mutations!.Any(m => m.Groups is { Length: > 0 }))
            warnings.Add(GroupsFile + " is missing: groups are not defined yet, use --init-groups.");

        var text = Apply(before, command, warnings);
        if (text != before)
        {
            Backup(preset, adminsPath, FrameworkId, AdminsFile);
            WriteAtomic(adminsPath, text);
        }
        var snapshot = ReadSnapshot(adminsPath, groupsPath, command);
        foreach (var warning in warnings) snapshot = snapshot with { Warnings = [.. snapshot.Warnings, warning] };
        return new(snapshot, "HCSL-ADMIN-WRITTEN", Applied(command), null);
    }

    private static AdminResult CounterStrikeSharpGroups(string preset, AdminCommand command)
    {
        if (command.Action != AdminAction.Apply)
            throw new InstanceException("HCSL-ADMIN-GROUP-REQUEST", "Permission groups can only be changed with an apply request.");
        if (command.Mutations is { Length: > 0 })
            throw new InstanceException("HCSL-ADMIN-GROUP-REQUEST", "Admin entries and permission groups must be changed in separate requests.");
        AdminRules.ValidateGroupMutations(command.GroupMutations);
        var configs = Path.Combine(preset, "addons", "counterstrikesharp", "configs");
        Safe(configs);
        var groupsPath = Path.Combine(configs, GroupsFile);
        var adminsPath = Path.Combine(configs, AdminsFile);
        var before = File.Exists(groupsPath) ? File.ReadAllText(groupsPath) : "{}\n";
        if (!string.Equals(Hash(groupsPath), command.ExpectedGroupsHash ?? "", StringComparison.OrdinalIgnoreCase))
            throw new InstanceException("HCSL-ADMIN-CONFLICT", "The permission group file changed outside HCSL. Refresh the groups before saving.");
        var text = before;
        string? adminsBefore = null;
        string? adminsAfter = null;
        foreach (var mutation in command.GroupMutations!)
        {
            var root = ParseOrThrow(text);
            var existingName = mutation.ExistingName is null ? null : AdminRules.Group(mutation.ExistingName);
            var name = AdminRules.Group(mutation.Name);
            if (mutation.Kind == AdminGroupMutationKind.Remove)
            {
                if (!string.Equals(Hash(adminsPath), command.ExpectedHash ?? "", StringComparison.OrdinalIgnoreCase))
                    throw new InstanceException("HCSL-ADMIN-CONFLICT", "The admin list changed. Refresh before deleting a permission group.");
                if (JsonSpanEditor.Find(root, name) is null)
                    throw new InstanceException("HCSL-ADMIN-GROUP-MISSING", "Permission group was not found: " + name);
                var adminsText = adminsAfter ?? (File.Exists(adminsPath) ? File.ReadAllText(adminsPath) : "{}");
                adminsBefore ??= File.Exists(adminsPath) ? adminsText : null;
                var adminsRoot = ParseOrThrow(adminsText);
                var referenced = BuildEntries(adminsText, adminsRoot, [])
                    .Where(entry => entry.Entry.Groups.Contains(name, StringComparer.Ordinal)).ToArray();
                if (referenced.Length > 0 && !mutation.RemoveReferencingAdmins)
                    throw new InstanceException("HCSL-ADMIN-GROUP-IN-USE", "Remove this group from every administrator before deleting it.");
                if (referenced.Length > 0)
                {
                    foreach (var entry in referenced)
                        adminsText = JsonSpanEditor.RemoveMember(adminsText, ParseOrThrow(adminsText), [], entry.Entry.DisplayName!);
                    adminsAfter = adminsText;
                }
                text = JsonSpanEditor.RemoveMember(text, root, [], name);
                continue;
            }
            if (existingName is not null && JsonSpanEditor.Find(root, existingName) is null)
                throw new InstanceException("HCSL-ADMIN-GROUP-MISSING", "Permission group was not found: " + existingName);
            if (existingName is not null && existingName != name)
                throw new InstanceException("HCSL-ADMIN-GROUP-RENAME", "Permission group names cannot be changed while admins may reference them.");
            if (existingName is null && JsonSpanEditor.Find(root, name) is not null)
                throw new InstanceException("HCSL-ADMIN-GROUP-EXISTS", "A permission group with this name already exists.");
            var current = existingName is null ? null : JsonSpanEditor.Find(root, existingName);
            var value = current is null ? "{}" : text[current.Value.Start..current.Value.End];
            var group = JsonSpanEditor.ParseObject(value);
            value = JsonSpanEditor.SetMember(value, group, [], "flags", JsonSerializer.Serialize(AdminRules.Flags(mutation.Flags)));
            group = JsonSpanEditor.ParseObject(value);
            if (mutation.Immunity is { } immunity)
                value = JsonSpanEditor.SetMember(value, group, [], "immunity", immunity.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else if (JsonSpanEditor.Find(group, "immunity") is not null)
                value = JsonSpanEditor.RemoveMember(value, group, [], "immunity");
            text = JsonSpanEditor.SetMember(text, JsonSpanEditor.ParseObject(text), [], name, value);
        }
        if (JsonSpanEditor.ParseObject(text).Members?.Count > AdminRules.MaxGroups)
            throw new InstanceException("HCSL-ADMIN-LIMIT", "At most " + AdminRules.MaxGroups + " permission groups are supported.");
        try { _ = JsonDocument.Parse(text, Tolerant); }
        catch (JsonException) { throw new InstanceException("HCSL-ADMIN-WRITE", "The edited permission groups would not parse; nothing was written."); }
        Directory.CreateDirectory(configs);
        if (adminsAfter is not null)
        {
            Backup(preset, adminsPath, FrameworkId, AdminsFile);
            WriteAtomic(adminsPath, adminsAfter);
        }
        try
        {
            Backup(preset, groupsPath, FrameworkId, GroupsFile);
            WriteAtomic(groupsPath, text);
        }
        catch
        {
            if (adminsAfter is not null)
            {
                if (adminsBefore is null) File.Delete(adminsPath);
                else WriteAtomic(adminsPath, adminsBefore);
            }
            throw;
        }
        var snapshot = ReadSnapshot(adminsPath, groupsPath,
            command with { GroupMutations = null, Mutations = [], Offset = 0, Limit = AdminRules.MaxPageSize });
        return new(snapshot, "HCSL-ADMIN-GROUPS-WRITTEN", [.. command.GroupMutations!.Select(m => m.Kind + " " + m.Name)]);
    }

    private static string Apply(string text, AdminCommand command, List<string> warnings)
    {
        JsonSpanEditor.Node root;
        try { root = JsonSpanEditor.ParseObject(text); }
        catch (FormatException) { throw new InstanceException("HCSL-ADMIN-PARSE", "The admin file is not parseable JSON/JSONC; nothing was written."); }
        var current = BuildEntries(text, root, []);
        foreach (var mutation in command.Mutations!)
        {
            // A key-only removal (unparsable identity) has no SteamID to resolve.
            var keyOnly = mutation.Kind == AdminMutationKind.Remove && string.IsNullOrWhiteSpace(mutation.SteamId64);
            var steamId = keyOnly ? "" : AdminRules.SteamId(mutation.SteamId64);
            var existing = current.Where(e => e.Entry.SteamId64.Length == 17 && e.Entry.SteamId64 == steamId)
                .Select(e => e.Entry).FirstOrDefault();
            switch (mutation.Kind)
            {
                case AdminMutationKind.Remove:
                {
                    // CSSharp entries without a usable identity (no "identity" field) are removable by their raw key.
                    var removalKey = existing?.DisplayName is { Length: > 0 } byIdentity ? byIdentity : mutation.Key;
                    if (removalKey is { Length: > 0 } && HasKey(text, removalKey))
                    {
                        text = JsonSpanEditor.RemoveMember(text, JsonSpanEditor.ParseObject(text), [], removalKey);
                    }
                    else warnings.Add("Entry for " + steamId + " was not found in the list.");
                    break;
                }
                case AdminMutationKind.Upsert:
                case AdminMutationKind.SetGroups:
                {
                    var groups = mutation.Groups is null ? existing?.Groups ?? [] : AdminRules.Groups(mutation.Groups);
                    var flags = mutation.Flags is null ? existing?.Flags ?? [] : AdminRules.Flags(mutation.Flags);
                    var immunity = mutation.Immunity ?? existing?.Immunity;
                    var value = Value(steamId, groups, flags, immunity);
                    root = JsonSpanEditor.ParseObject(text);
                    if (existing?.DisplayName is { } key)
                    {
                        // CSSharp keys entries by display name; a new name renames the entry instead of
                        // leaving a SteamID-shaped key behind (remove + insert keeps comments intact).
                        var wanted = AdminRules.DisplayName(mutation.DisplayName);
                        if (wanted.Length > 0 && wanted != key)
                        {
                            text = JsonSpanEditor.RemoveMember(text, ParseOrThrow(text), [], key);
                            root = JsonSpanEditor.ParseObject(text);
                            if (root.Members?.Any(m => m.Key == wanted) == true)
                                throw new InstanceException("HCSL-ADMIN-CONFLICT", "The display name '" + wanted + "' is already used by another entry.");
                        }
                        else wanted = key;
                        text = JsonSpanEditor.SetMember(text, root, [], wanted, value);
                        break;
                    }
                    var displayName = AdminRules.DisplayName(mutation.DisplayName);
                    var wantedNew = displayName.Length > 0 ? displayName : steamId;
                    if (root.Members?.Any(m => m.Key == wantedNew) == true)
                        throw new InstanceException("HCSL-ADMIN-CONFLICT", "The display name '" + wantedNew + "' is already used by another entry; pass --name.");
                    text = JsonSpanEditor.SetMember(text, root, [], wantedNew, value);
                    break;
                }
            }
            current = BuildEntries(text, JsonSpanEditor.ParseObject(text), []);
        }
        try { JsonSpanEditor.ParseObject(text); }
        catch (FormatException) { throw new InstanceException("HCSL-ADMIN-WRITE", "The edited admin file would not parse; nothing was written."); }
        return text;
    }

    private static string Value(string steamId, string[] groups, string[] flags, int? immunity)
    {
        var builder = new StringBuilder("{ \"identity\": \"").Append(steamId).Append("\", \"groups\": [");
        builder.Append(string.Join(", ", groups.Select(g => "\"" + Escape(g) + "\"")));
        builder.Append(']');
        if (flags.Length > 0) builder.Append(", \"flags\": [").Append(string.Join(", ", flags.Select(f => "\"" + Escape(f) + "\""))).Append(']');
        if (immunity is { } value) builder.Append(", \"immunity\": ").Append(value);
        return builder.Append(" }").ToString();
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string[] Applied(AdminCommand command) =>
        [.. command.Mutations!.Select(m =>
        {
            // Key-based removals have no identity to print.
            var target = string.IsNullOrWhiteSpace(m.SteamId64) && m.Key is { Length: > 0 } key
                ? key : AdminRules.SteamId(m.SteamId64);
            return m.Kind + " " + target + (m.Groups is { Length: > 0 } g ? " [" + string.Join(", ", g) + "]" : "");
        })];

    private static AdminListSnapshot ReadSnapshot(string adminsPath, string groupsPath, AdminCommand command)
    {
        var warnings = new List<string>();
        var files = new List<string> { AdminsFile, GroupsFile };
        var adminsText = File.Exists(adminsPath) ? File.ReadAllText(adminsPath) : "";
        if (adminsText.Length == 0) warnings.Add("admins.json does not exist yet; the list is empty until the first grant.");
        var groupsText = File.Exists(groupsPath) ? File.ReadAllText(groupsPath) : "";
        if (groupsText.Length == 0) warnings.Add("admin_groups.json is missing; grants need explicit groups (use --init-groups).");
        var groups = ReadGroups(groupsText, warnings);
        var all = adminsText.Length == 0
            ? []
            : BuildEntries(adminsText, ParseOrThrow(adminsText), warnings).Select(e => e.Entry).ToArray();
        foreach (var duplicate in all.Where(e => e.SteamId64.Length > 0).GroupBy(e => e.SteamId64).Where(g => g.Count() > 1))
            warnings.Add("Identity " + duplicate.Key + " appears in " + duplicate.Count() + " entries.");
        // Large servers are paged, never truncated: the total stays visible and the caller keeps a cursor.
        var filtered = Filter(all, command.Query);
        var (offset, limit) = AdminRules.Page(command.Offset, command.Limit);
        var page = filtered.Skip(offset).Take(limit).ToArray();
        if (offset > 0 && offset >= filtered.Length && filtered.Length > 0) warnings.Add("Offset is past the end of the filtered list.");
        var snapshot = new AdminListSnapshot(FrameworkId, "CounterStrikeSharp", true, [.. files], groups, page,
            Hash(adminsPath), [.. warnings], AdminRules.Capabilities(FrameworkId), filtered.Length, offset, limit, Hash(groupsPath));
        AdminRules.Verify(snapshot);
        return snapshot;
    }

    /// <summary>Stable order + case-insensitive substring search over SteamID64, display name and groups.</summary>
    private static AdminEntry[] Filter(AdminEntry[] entries, string? query)
    {
        var ordered = entries.OrderBy(e => e.DisplayName ?? e.SteamId64, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.SteamId64, StringComparer.Ordinal).ToArray();
        var text = (query ?? "").Trim();
        if (text.Length == 0) return ordered;
        return [.. ordered.Where(e =>
            e.SteamId64.Contains(text, StringComparison.OrdinalIgnoreCase)
            || (e.DisplayName?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
            || e.Groups.Any(g => g.Contains(text, StringComparison.OrdinalIgnoreCase)))];
    }

    private static JsonSpanEditor.Node ParseOrThrow(string text)
    {
        try { return JsonSpanEditor.ParseObject(text); }
        catch (FormatException) { throw new InstanceException("HCSL-ADMIN-PARSE", "The admin file is not parseable JSON/JSONC."); }
    }

    private static AdminGroupInfo[] ReadGroups(string text, List<string> warnings)
    {
        if (text.Length == 0) return [];
        JsonDocument document;
        try { document = JsonDocument.Parse(text, Tolerant); }
        catch (JsonException) { warnings.Add("admin_groups.json is not parseable; groups are shown empty."); return []; }
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object) { warnings.Add("admin_groups.json is not an object."); return []; }
            var groups = new List<AdminGroupInfo>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var flags = property.Value.ValueKind == JsonValueKind.Object
                    && property.Value.TryGetProperty("flags", out var list) && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().Where(f => f.ValueKind == JsonValueKind.String).Select(f => f.GetString()!).ToArray()
                    : [];
                var immunity = property.Value.ValueKind == JsonValueKind.Object
                    && property.Value.TryGetProperty("immunity", out var value) && value.TryGetInt32(out var parsed) ? parsed : (int?)null;
                groups.Add(new(property.Name, flags, immunity));
            }
            return [.. groups.OrderBy(g => g.Name, StringComparer.Ordinal)];
        }
    }

    private static List<(AdminEntry Entry, string Raw)> BuildEntries(string text, JsonSpanEditor.Node root, List<string> warnings)
    {
        var result = new List<(AdminEntry, string)>();
        foreach (var member in root.Members ?? [])
        {
            var raw = text[member.ValueStart..member.ValueEnd];
            var problems = new List<string>();
            string? identity = null;
            string[] groups = [], flags = [];
            int? immunity = null;
            try
            {
                using var document = JsonDocument.Parse(raw, Tolerant);
                var value = document.RootElement;
                if (value.ValueKind != JsonValueKind.Object) problems.Add("HCSL-ADMIN-PARSE");
                if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("identity", out var id) && id.ValueKind == JsonValueKind.String)
                    identity = id.GetString();
                if (identity is null) problems.Add("HCSL-ADMIN-ID");
                if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("groups", out var groupList) && groupList.ValueKind == JsonValueKind.Array)
                    groups = [.. groupList.EnumerateArray().Where(g => g.ValueKind == JsonValueKind.String).Select(g => g.GetString()!)];
                if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("flags", out var flagList) && flagList.ValueKind == JsonValueKind.Array)
                    flags = [.. flagList.EnumerateArray().Where(f => f.ValueKind == JsonValueKind.String).Select(f => f.GetString()!)];
                if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("immunity", out var immunityValue) && immunityValue.TryGetInt32(out var parsed))
                    immunity = parsed;
            }
            catch (JsonException) { problems.Add("HCSL-ADMIN-PARSE"); }
            var steamId = "";
            if (identity is not null)
            {
                try { steamId = AdminRules.SteamId(identity); }
                catch (InstanceException) { problems.Add("HCSL-ADMIN-ID"); }
            }
            result.Add((new(steamId, member.Key, groups, flags, immunity, [.. problems]), raw));
        }
        _ = warnings;
        return result;
    }

    private static void Backup(string preset, string adminsPath, string framework, string fileName)
    {
        if (!File.Exists(adminsPath)) return;
        var root = Path.Combine(preset, "framework-data", framework, "admin-backups");
        Safe(root);
        Directory.CreateDirectory(root);
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        File.Copy(adminsPath, Path.Combine(root, stamp + "-" + fileName), true);
        foreach (var old in Directory.EnumerateFiles(root, "*-" + fileName).OrderByDescending(f => f).Skip(10))
            try { File.Delete(old); } catch (IOException) { }
    }

    private static void WriteAtomic(string path, string text)
    {
        var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = LocalPaths.CreateFile(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes);
                stream.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) try { File.Delete(temp); } catch (IOException) { } }
    }

    private static string PresetPath(string instancesRoot, Guid instanceId, Guid presetId)
    {
        var preset = LocalInstanceStore.ResolvePresetDirectory(LocalInstanceStore.ResolveInstanceDirectory(instancesRoot, instanceId), presetId);
        Safe(preset);
        if (!Directory.Exists(preset)) throw new InstanceException("HCSL-ADMIN-SOURCE", "The instance or preset no longer exists.");
        return preset;
    }

    private static HashSet<string> EnabledFrameworks(string pluginsPath)
    {
        var enabled = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(pluginsPath)) return enabled;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(pluginsPath));
            if (!document.RootElement.TryGetProperty("Plugins", out var list) || list.ValueKind != JsonValueKind.Array) return enabled;
            foreach (var plugin in list.EnumerateArray())
            {
                if (!plugin.TryGetProperty("Id", out var id) || id.ValueKind != JsonValueKind.String) continue;
                var on = !plugin.TryGetProperty("Enabled", out var flag) || flag.ValueKind != JsonValueKind.False;
                if (on) enabled.Add(id.GetString()!);
            }
        }
        catch (JsonException) { }
        return enabled;
    }

    /// <summary>True when the top-level object already contains this exact key.</summary>
    private static bool HasKey(string text, string key)
    {
        try { return JsonSpanEditor.ParseObject(text).Members?.Any(m => m.Key == key) == true; }
        catch (FormatException) { return false; }
    }

    private static string Hash(string path)
    {
        if (!File.Exists(path)) return "";
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void Safe(string path)
    {
        for (var item = new DirectoryInfo(Path.GetFullPath(path)); item is not null; item = item.Parent)
            LocalPaths.RejectLink(item.FullName);
    }
}
