using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Contracts;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Storage;
namespace HCSL.ServerTests;
public static class MapPoolTests
{
    public static void Run()
    {
        void Check(bool value, string message) { if (!value) throw new Exception(message); }
        void Reject(Action action, string code)
        {
            try { action(); throw new Exception("Expected " + code); }
            catch (InstanceException e) when (e.Code == code) { }
            catch (WorkspaceException e) when (e.Code == code) { }
        }
        static void Varint(Stream stream, ulong value)
        {
            while (value >= 128) { stream.WriteByte((byte)(value | 128)); value >>= 7; }
            stream.WriteByte((byte)value);
        }
        static void BytesField(Stream stream, int field, byte[] bytes)
        {
            Varint(stream, (ulong)((field << 3) | 2)); Varint(stream, (ulong)bytes.Length); stream.Write(bytes);
        }
        static void NumberField(Stream stream, int field, ulong value)
        { Varint(stream, (ulong)(field << 3)); Varint(stream, value); }
        static byte[] FileRecord(string name, ulong size)
        {
            using var record = new MemoryStream();
            BytesField(record, 1, Encoding.UTF8.GetBytes(name)); NumberField(record, 2, size);
            using var wrapper = new MemoryStream(); BytesField(wrapper, 1, record.ToArray()); return wrapper.ToArray();
        }
        static void WriteSection(BinaryWriter writer, uint magic, byte[] body)
        { writer.Write(magic); writer.Write((uint)body.Length); writer.Write(body); }
        static void WriteWorkshopIndex(string path, string mapName)
        {
            using var tree = new MemoryStream();
            tree.Write(Encoding.UTF8.GetBytes("vpk\0maps\0" + mapName + "\0"));
            Span<byte> entry = stackalloc byte[18]; BinaryPrimitives.WriteUInt16LittleEndian(entry[16..], ushort.MaxValue); tree.Write(entry);
            tree.WriteByte(0); tree.WriteByte(0); tree.WriteByte(0);
            using var output = File.Create(path); using var writer = new BinaryWriter(output);
            writer.Write(0x55aa1234u); writer.Write(2u); writer.Write((uint)tree.Length);
            writer.Write(0u); writer.Write(0u); writer.Write(0u); writer.Write(0u); writer.Write(tree.ToArray());
        }
        static void WriteInstalledMapManifest(string apps, string cache, params (string Name, int Size)[] records)
        {
            Directory.CreateDirectory(apps); Directory.CreateDirectory(cache);
            File.WriteAllText(Path.Combine(apps, "appmanifest_730.acf"), "\"InstalledDepots\" { \"123\" { \"manifest\" \"456\" } }");
            using var file = new MemoryStream();
            foreach (var item in records) file.Write(FileRecord(item.Name, (ulong)item.Size));
            using var metadata = new MemoryStream(); NumberField(metadata, 1, 123); NumberField(metadata, 2, 456); NumberField(metadata, 3, 1); NumberField(metadata, 4, 0);
            using var output = File.Create(Path.Combine(cache, "123_456.manifest")); using var writer = new BinaryWriter(output);
            WriteSection(writer, 0x71f617d0, file.ToArray()); WriteSection(writer, 0x1f4812be, metadata.ToArray());
        }
        var root = Path.Combine(Path.GetTempPath(), "hcsl-map-pool-" + Guid.NewGuid());
        try
        {
            var workspace = new WorkspaceRequest(Path.Combine(root, "settings"), Path.Combine(root, "data"), Path.Combine(root, "library"));
            var instances = new LocalInstanceStore(); var store = new LocalPresetMapPoolStore();
            var entry = instances.Execute(workspace, new(InstanceAction.Create, Name: "Pool")).Instances.Single();
            var d = entry.Definition!; var p = entry.Presets.Single();
            MapPoolCommand Read() => new(MapPoolAction.Read, d.Id, p.Id);
            var first = store.Execute(workspace, Read()); Check(first.Pool.Revision == 0 && first.Hash is null && first.Pool.Maps.Length == 0, "Old preset default.");
            var draft = new MapPoolDraft(); draft.Load(first);
            draft.Add(MapPoolRules.Parse("standard de_dust2")); draft.Add(MapPoolRules.Parse("workshop 12345"));
            Reject(() => draft.Add(MapPoolRules.Parse("standard DE_DUST2")), "HCSL-MAPPOOL-DUPLICATE");
            Reject(() => draft.Add(new(ServerMapKind.Standard, "de_dust2;quit")), "HCSL-MAP-INVALID");
            Reject(() => draft.Add(MapPoolRules.Parse("https://example.com/12345")), "HCSL-MAPPOOL-INPUT");
            Check(draft.Maps.Count == 2 && draft.Dirty && draft.Move(0, -1) == 0, "Invalid edit changed draft/bounds.");
            Check(draft.Move(1, -1) == 0 && draft.Maps[0].Kind == ServerMapKind.Workshop, "Reorder failed.");
            var command = draft.SaveCommand(d.Id, p.Id, d.Revision);
            var saved = store.Execute(workspace, command); draft.Load(saved);
            Check(!draft.Dirty && saved.Pool.Revision == 1 && store.Execute(workspace, Read()).Pool.Maps.SequenceEqual(saved.Pool.Maps), "Roundtrip.");
            Reject(() => store.Execute(workspace, command), "HCSL-MAPPOOL-CONFLICT");
            Reject(() => store.Execute(workspace, draft.SaveCommand(d.Id, p.Id, d.Revision + 1)), "HCSL-INSTANCE-STALE");
            var unchanged = instances.Execute(workspace, new(InstanceAction.List)).Instances.Single();
            Check(unchanged.Presets.Single().Map == p.Map && unchanged.Definition!.Revision == d.Revision, "Pool changed startup/preset revision.");
            using (new LocalWorkspaceManager().Acquire(workspace))
            {
                Check(store.Execute(workspace, Read()).Pool.Revision == 1, "Read took management lock.");
                Reject(() => store.Execute(workspace, draft.SaveCommand(d.Id, p.Id, d.Revision)), "HCSL-LOCK");
            }
            var copied = instances.Execute(workspace, new(InstanceAction.CopyPreset, d.Id, p.Id, d.Revision, "Copy")).Instances.Single();
            var other = copied.Presets.Single(x => x.Id != p.Id);
            Check(store.Execute(workspace, new(MapPoolAction.Read, d.Id, other.Id)).Pool.Maps.SequenceEqual(saved.Pool.Maps), "Copy lost maps.");
            var next = store.Execute(workspace, draft.SaveCommand(d.Id, p.Id, copied.Definition!.Revision) with { Maps = [] });
            Check(next.Pool.Maps.Length == 0 && store.Execute(workspace, new(MapPoolAction.Read, d.Id, other.Id)).Pool.Maps.Length == 2, "Copies share mutable storage.");
            var path = Path.Combine(LocalInstanceStore.ResolvePresetDirectory(
                LocalInstanceStore.ResolveInstanceDirectory(Path.Combine(workspace.DataRoot, "instances"), d.Id), p.Id), "maps.json");
            var baseline = File.ReadAllBytes(path);
            File.WriteAllText(path, "{\"formatVersion\":1,\"revision\":2,\"maps\":[{\"kind\":\"standard\",\"value\":\"de_nuke\"}]}");
            Reject(() => store.Execute(workspace, new(MapPoolAction.Save, d.Id, p.Id, copied.Definition.Revision, next.Pool.Revision, next.Hash, [])), "HCSL-MAPPOOL-CONFLICT");
            File.WriteAllText(path, new string('x', MapPoolRules.MaxBytes + 1)); Reject(() => store.Execute(workspace, Read()), "HCSL-MAPPOOL-LIMIT");
            File.WriteAllText(path, "{}"); Reject(() => store.Execute(workspace, Read()), "HCSL-MAPPOOL-INVALID");
            File.WriteAllBytes(path, baseline);
            if (OperatingSystem.IsLinux())
            {
                var target = path + ".outside"; File.Move(path, target); File.CreateSymbolicLink(path, target);
                try { store.Execute(workspace, Read()); throw new Exception("Linked maps accepted."); }
                catch (WorkspaceException) { }
                File.Delete(path); File.Move(target, path);
                var parent = Path.GetDirectoryName(path)!; var moved = parent + ".real";
                Directory.Move(parent, moved); Directory.CreateSymbolicLink(parent, moved);
                try { Reject(() => store.Execute(workspace, Read()), "HCSL-INSTANCE-PATH"); }
                finally { Directory.Delete(parent); Directory.Move(moved, parent); }
            }
            var many = Enumerable.Range(0, MapPoolRules.MaxMaps).Select(i => new ServerMapTarget(ServerMapKind.Standard, "de_" + new string('a', 90) + i.ToString("D3"))).ToArray();
            MapPoolRules.Validate(new(1, 0, many));
            var frame = new LocalResponse(LocalProtocol.Version, Guid.NewGuid(), true, MapPoolResultJson: JsonSerializer.Serialize(new MapPoolResult(new(1, 1, many), "hash")));
            Check(JsonSerializer.SerializeToUtf8Bytes(frame).Length < LocalProtocol.MaxFrameBytes - 1024, "Worst-case response frame too large.");
            Reject(() => MapPoolRules.Validate(new(1, 0, many.Append(new(ServerMapKind.Standard, "de_extra")).ToArray())), "HCSL-MAPPOOL-INVALID");
            Reject(NativeMapRotation.RequireVerified, "HCSL-ROTATION-UNVERIFIED");
            draft.Remove(0); Check(draft.Maps.Count == 1 && draft.Dirty, "Remove failed.");
            // Rotation support is part of the catalog's promise: only built-in pools and a single collection rotate.
            Check(MapPoolRules.Rotation(new(1, 0, [new(ServerMapKind.Standard, "de_dust2"), new(ServerMapKind.Standard, "de_mirage")])) == MapPoolRotation.MapGroup,
                "An all built-in pool must rotate through the launcher's map group.");
            Check(MapPoolRules.Rotation(new(1, 0, [new(ServerMapKind.WorkshopCollection, "123")])) == MapPoolRotation.Collection,
                "A single collection must rotate natively.");
            Check(MapPoolRules.Rotation(new(1, 0, [new(ServerMapKind.Standard, "de_dust2"), new(ServerMapKind.Workshop, "123")])) == MapPoolRotation.Manual,
                "A pool holding a single Workshop map must be manual.");
            Check(MapPoolRules.Rotation(new(1, 0, [new(ServerMapKind.Standard, "de_dust2")])) == MapPoolRotation.MapGroup,
                "A single built-in map can use a map group.");
            Reject(() => InstanceRules.Preset(p with { MapKind = ServerMapKind.Custom, Map = "third_party" }), "HCSL-PRESET-INVALID");
            Check(MapPoolRules.Parse("custom third_party").Kind == ServerMapKind.Custom &&
                MapPoolRules.Rotation(new(1, 0, [new(ServerMapKind.Custom, "third_party")])) == MapPoolRotation.Manual,
                "An unconfirmed third-party map must stay out of native map-group rotation.");
            Check(MapCatalogRules.KeyOf(new(ServerMapKind.Custom, "third_party")) == "custom:third_party",
                "A third-party map key must remain distinct from the standard-map key.");
            try { ServerMapRules.ChangeCommand(new(ServerMapKind.Custom, "third_party")); throw new Exception("An unconfirmed third-party map was switchable without a Workshop ID."); }
            catch (InstanceException e) when (e.Code == "HCSL-MAP-CUSTOM-SOURCE") { }
            Check(MapPoolRules.Rotation(new(1, 0, [])) == MapPoolRotation.Manual,
                "An empty pool cannot rotate.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        // Catalog: built-in files, downloaded Workshop items, and folders that exist without a map.
        var catalog = MapCatalogScanner.Build(
        [
            new MapFile("maps/de_dust2.vpk", 100, DateTimeOffset.UnixEpoch),
            new MapFile("maps/de_mirage.bsp", 90, null),
            new MapFile("maps/notes.txt", 10, null),
            new MapFile("maps/de_dust2.vpk.sig", 1, null),
            new MapFile("maps/workshop/3070244462/de_akizuki.vpk", 200, null),
            new MapFile("maps/workshop/3070244462/de_second.bsp", 200, null),
            new MapFile("maps/workshop/3120456789/", 0, null)
        ]);
        MapCatalogRules.Validate(catalog);
        Check(catalog.Entries.Length == 4, "Catalog must list both built-in packs, one downloaded Workshop item and one incomplete download.");
        Check(catalog.Entries.Count(e => e.Source == MapCatalogSource.Standard) == 2, "CS2 ships .vpk packs; loose .bsp maps count too, sidecars do not.");
        // Valve's bundled "workshop_preview_*" packs are previews, not downloaded Workshop items.
        var preview = MapCatalogScanner.Build([new MapFile("maps/workshop_preview_ancient.vpk", 10, null)]);
        Check(preview.Entries.Single().Source == MapCatalogSource.Preview && preview.Entries.Single().Key == "standard:workshop_preview_ancient",
            "A workshop_preview pack must be catalogued as a preview switched like a built-in map.");
        Check(MapCatalogScanner.Build([new MapFile("maps/de_dust2_vanity.vpk", 10, null)]).Entries.Length == 0,
            "A _vanity pack is menu artwork and must not be offered as a map.");
        var downloaded = catalog.Entries.Single(e => e.WorkshopId == "3070244462");
        Check(downloaded.Incomplete == false && downloaded.SizeBytes == 200, "A Workshop item with a map must count as downloaded once.");
        Check(catalog.Entries.Single(e => e.WorkshopId == "3120456789").Incomplete, "A Workshop folder without a .bsp must be marked incomplete.");
        Check(catalog.Entries[0].Key == "standard:de_dust2" && MapCatalogRules.KeyOf(new(ServerMapKind.Workshop, "7")) == "workshop:7",
            "Catalog keys must match map targets so membership can be compared.");
        Check(MapCatalogRules.MembershipCount("standard:de_dust2", [("A", [new ServerMapTarget(ServerMapKind.Standard, "de_dust2")]), ("B", [])]) == 1,
            "Pool membership must count the pools holding a map.");
        Check(MapCatalogScanner.Build([new MapFile("maps/workshop/01/bad.bsp", 1, null)]).Entries.Length == 0,
            "An invalid Workshop folder name must not become a catalog entry.");
        Check(MapCatalogScanner.Scan(Path.Combine(root, "missing-game")).Entries.Length == 0, "A missing game directory is an empty catalog.");
        var diskRoot = Path.Combine(Path.GetTempPath(), "hcsl-map-catalog-" + Guid.NewGuid());
        try
        {
            var mapsRoot = Path.Combine(diskRoot, "csgo", "maps");
            var workshopRoot = Path.Combine(mapsRoot, "workshop", "3070244462");
            Directory.CreateDirectory(workshopRoot);
            File.WriteAllText(Path.Combine(mapsRoot, "de_dust2.vpk"), "builtin");
            File.WriteAllText(Path.Combine(workshopRoot, "de_akizuki.vpk"), "workshop");
            var scanned = MapCatalogScanner.Scan(diskRoot);
            MapCatalogRules.Validate(scanned);
            Check(scanned.Entries.Single(e => e.Name == "de_dust2").Source == MapCatalogSource.Standard,
                "A built-in map was not identified from the game directory.");
            var scannedWorkshop = scanned.Entries.Single(e => e.WorkshopId == "3070244462");
            Check(scannedWorkshop.Source == MapCatalogSource.Workshop && !scannedWorkshop.Incomplete,
                "A Workshop map on disk was misclassified as a local map.");
        }
        finally { if (Directory.Exists(diskRoot)) Directory.Delete(diskRoot, true); }
        var fixtureRoot = Path.Combine(Path.GetTempPath(), "hcsl-map-client-" + Guid.NewGuid());
        var steamRoot = Path.Combine(fixtureRoot, "Steam");
        var libraryRoot = Path.Combine(fixtureRoot, "SteamLibrary");
        try
        {
            var apps = Path.Combine(libraryRoot, "steamapps");
            var gameRoot = Path.Combine(apps, "common", "CSGO", "game");
            var mapsRoot = Path.Combine(gameRoot, "csgo", "maps");
            var workshopItem = Path.Combine(apps, "workshop", "content", "730", "12345");
            Directory.CreateDirectory(mapsRoot); Directory.CreateDirectory(workshopItem);
            File.WriteAllBytes(Path.Combine(mapsRoot, "de_dust2.vpk"), new byte[7]);
            File.WriteAllBytes(Path.Combine(mapsRoot, "de_workshop.vpk"), new byte[8]);
            File.WriteAllBytes(Path.Combine(mapsRoot, "third_party.vpk"), new byte[9]);
            File.WriteAllBytes(Path.Combine(mapsRoot, "workshop_preview_ancient.vpk"), new byte[10]);
            WriteInstalledMapManifest(apps, Path.Combine(steamRoot, "depotcache"),
                ("game\\csgo\\maps\\de_dust2.vpk", 7), ("game\\csgo\\maps\\workshop_preview_ancient.vpk", 10));
            WriteWorkshopIndex(Path.Combine(workshopItem, "12345_dir.vpk"), "de_workshop");
            var runtimeWorkshopRoot = Path.Combine(fixtureRoot, "runtime", "game", "bin", "win64", "steamapps", "workshop", "content", "730");
            var runtimeWorkshopItem = Path.Combine(runtimeWorkshopRoot, "67890");
            Directory.CreateDirectory(runtimeWorkshopItem);
            WriteWorkshopIndex(Path.Combine(runtimeWorkshopItem, "67890_dir.vpk"), "de_runtime_workshop");
            File.WriteAllText(Path.Combine(runtimeWorkshopItem, "publish_data.txt"), "\"publish_data\" { \"title\" \"Training \\\"Arena\\\"\" }");
            var clientCatalog = MapCatalogScanner.ScanClient(gameRoot, steamRoot, [runtimeWorkshopRoot]);
            Check(clientCatalog.Entries.Single(e => e.Name == "de_dust2").Source == MapCatalogSource.Standard,
                "Steam's installed depot manifest must classify a built-in map.");
            Check(clientCatalog.Entries.Single(e => e.Name == "workshop_preview_ancient").Source == MapCatalogSource.Preview,
                "An installed official Workshop preview must retain its preview classification.");
            Check(clientCatalog.Entries.Single(e => e.WorkshopId == "12345").Name == "Workshop #12345",
                "A Workshop package index must map its installed map name back to the Workshop ID.");
            Check(clientCatalog.Entries.Single(e => e.WorkshopId == "67890") is
                { Name: "Training \"Arena\"", Incomplete: false, InternalName: "de_runtime_workshop" },
                "A downloaded runtime Workshop map must use its publish-data title and keep its internal map name.");
            Check(clientCatalog.Entries.Single(e => e.Name == "third_party").Source == MapCatalogSource.Custom,
                "A map absent from installed depots and Workshop indexes must remain an unconfirmed third-party map.");
            File.WriteAllBytes(Path.Combine(steamRoot, "depotcache", "123_456.manifest"), [1, 2]);
            File.WriteAllBytes(Path.Combine(workshopItem, "12345_dir.vpk"), [1, 2]);
            var unreadableCatalog = MapCatalogScanner.ScanClient(gameRoot, steamRoot);
            Check(unreadableCatalog.Entries.Single(e => e.Name == "de_dust2").Source == MapCatalogSource.Custom &&
                  unreadableCatalog.Entries.Single(e => e.Name == "de_workshop").Source == MapCatalogSource.Custom,
                "Unreadable Steam metadata or Workshop indexes must fail closed as unconfirmed maps.");
        }
        finally { if (Directory.Exists(fixtureRoot)) Directory.Delete(fixtureRoot, true); }
        // Instance-level pool library: shared by presets, delete unbinds, names must be unique.
        var a = new MapPoolRecord(Guid.NewGuid(), "比赛池", [new ServerMapTarget(ServerMapKind.Standard, "de_dust2")]);
        var b = new MapPoolRecord(Guid.NewGuid(), "练习池", [new ServerMapTarget(ServerMapKind.Workshop, "3070244462")]);
        var presetA = Guid.NewGuid(); var presetB = Guid.NewGuid();
        var library = new MapPoolLibrary(1, 0, [a, b], new() { [presetA] = a.Id, [presetB] = b.Id });
        MapPoolLibraryRules.Validate(library);
        Check(library.PoolOf(presetA)?.Name == "比赛池" && library.PoolOf(presetB)?.Name == "练习池", "Presets must resolve their assigned pool.");
        Check(library.PoolOf(Guid.NewGuid()) is null, "An unassigned preset has no pool.");
        var afterDelete = MapPoolLibraryRules.Delete(library, a.Id, out var unbound);
        Check(afterDelete.Pools.Length == 1 && unbound.SequenceEqual([presetA]) && afterDelete.PoolOf(presetA) is null,
            "Deleting a pool must unbind every preset that used it.");
        Reject(() => MapPoolLibraryRules.Validate(new(1, 0, [a, a with { Name = "另一个" }], new())), "HCSL-MAPPOOL-LIBRARY");
        Reject(() => MapPoolLibraryRules.Validate(new(1, 0, [a, a with { Id = Guid.NewGuid() }], new())), "HCSL-MAPPOOL-NAME");
        Reject(() => MapPoolLibraryRules.Validate(new(1, 0, [a], new() { [presetA] = Guid.NewGuid() })), "HCSL-MAPPOOL-LIBRARY");
        Reject(() => MapPoolLibraryRules.Validate(new(1, 0, [a with { Name = " " }], new())), "HCSL-MAPPOOL-NAME");
        Check(!MapPoolLibraryRules.Names.Valid(new string('x', 41)) && MapPoolLibraryRules.Names.Valid("比赛池"), "Pool name bounds changed.");
        // Deployment prefers the instance library over the legacy per-preset file.
        var depInstance = Guid.NewGuid(); var depPreset = Guid.NewGuid();
        var storeJson = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
        var libRoot = Path.Combine(root, "lib");
        var instanceDir = Path.Combine(libRoot, "instances", depInstance.ToString("D"));
        Directory.CreateDirectory(Path.Combine(instanceDir, "presets", depPreset.ToString("D")));
        var legacyFile = Path.Combine(instanceDir, "presets", depPreset.ToString("D"), "maps.json");
        File.WriteAllText(legacyFile, JsonSerializer.Serialize(new PresetMapPool(1, 3, [new ServerMapTarget(ServerMapKind.Standard, "de_dust2")]), storeJson));
        Check(LocalPresetMapPoolStore.ReadForDeployment(legacyFile).Maps.Single().Value == "de_dust2", "Legacy fallback changed.");
        var assigned = new MapPoolRecord(Guid.NewGuid(), "库池", [new ServerMapTarget(ServerMapKind.Standard, "de_mirage")]);
        var libraryFile = Path.Combine(instanceDir, "map-pools.json");
        File.WriteAllText(libraryFile, JsonSerializer.Serialize(new MapPoolLibrary(1, 7, [assigned], new() { [depPreset] = assigned.Id }), storeJson));
        Check(LocalPresetMapPoolStore.ReadForDeployment(legacyFile).Maps.Single().Value == "de_mirage",
            "Deployment must use the pool assigned in the instance library.");
        File.WriteAllText(libraryFile, "{ not json");
        Check(LocalPresetMapPoolStore.ReadForDeployment(legacyFile).Maps.Single().Value == "de_dust2",
            "A broken library must fall back to the preset's own pool, not fail the start.");
        Console.WriteLine("PASS maps.pool-legacy-crud-order-dedup-revisions-hash-copy-isolation-size-link-lock-frame-and-unverified-rotation-gate");
    }
}
