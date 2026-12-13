using HCSL.Core;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Deployment;

public sealed partial class RuntimeDeploymentService
{
    // The client installation supplies the baseline. Library overlays may have been
    // generated from a different server build, so known loader paths are rebased here.
    private static bool BuildClientGameInfo(string destination, LocalPluginStore.Package[] packages)
    {
        var loaders = packages.Where(p => p.FrameworkPayload).Select(p => p.Framework switch
        {
            "metamod" => "csgo/addons/metamod",
            "swiftlys2" => "csgo/addons/swiftlys2",
            "modsharp" => "sharp",
            _ => null
        }).OfType<string>().ToArray();
        if (loaders.Length == 0) return false;
        if (packages.Any(p => p.Files.Any(f => IsGameInfo(f.RelativePath)) &&
            (!p.FrameworkPayload || p.Framework is not ("metamod" or "swiftlys2" or "modsharp"))))
            throw new DeploymentException("HCSL-DEPLOY-GAMEINFO", "客户端部署不能合并自定义 gameinfo.gi，请移除该覆盖后重试。");
        var baseline = File.ReadAllLines(destination);
        var merged = LocalPluginImporter.BuildGameInfoOverlay(baseline, loaders);
        if (merged.SequenceEqual(baseline) && loaders.Any(path => !baseline.Any(line => line.Contains(path, StringComparison.OrdinalIgnoreCase))))
            throw new DeploymentException("HCSL-DEPLOY-GAMEINFO", "客户端 gameinfo.gi 缺少可识别的 Game 搜索路径。");
        File.WriteAllLines(destination, merged);
        return true;
    }

    internal static DeploymentMapping[] ClientPluginMappings(string preset, string instance, string? framework)
    {
        var mappings = new List<DeploymentMapping>
        {
            new("game/csgo/addons", InRoot(preset, "addons"), DeploymentMappingKind.Materialized)
        };
        foreach (var path in FrameworkRules.PersistentPathsFor(framework))
            mappings.Add(new("game/" + path.RuntimePath,
                InRoot(path.Scope == FrameworkPersistentScope.Preset ? preset : instance, path.PersistentRelativePath),
                SeedDefaults: path.SeedPackageDefaults));
        return mappings.ToArray();
    }

    internal static void ValidateClientPluginMappings(string runtime, string preset, string instance,
        string? framework, DeploymentMapping[] mappings)
    {
        var expected = ClientPluginMappings(preset, instance, framework);
        var legacy = expected.Select(mapping => mapping.RuntimePath == "game/csgo/addons"
            ? mapping with { Kind = DeploymentMappingKind.Link } : mapping).ToArray();
        if (framework is not null && FrameworkRules.Find(framework)?.Kind != FrameworkKind.ScriptFramework ||
            !mappings.SequenceEqual(expected) && !mappings.SequenceEqual(legacy))
            throw new DeploymentException("HCSL-DEPLOY-PATH", "客户端框架持久目录归属不匹配。");
        void Walk(string directory)
        {
            LocalPaths.RejectLink(directory);
            foreach (var item in Directory.EnumerateFileSystemEntries(directory))
            {
                var relative = Path.GetRelativePath(runtime, item).Replace(Path.DirectorySeparatorChar, '/');
                var mapping = mappings.SingleOrDefault(m => m.RuntimePath == relative);
                var link = new DirectoryInfo(item).LinkTarget;
                if (mapping is { Kind: DeploymentMappingKind.Materialized })
                {
                    if (!Directory.Exists(item) || link is not null)
                        throw new DeploymentException("HCSL-DEPLOY-PATH", "客户端框架物化目录已被替换。");
                }
                else if (mapping is not null)
                {
                    if (link is null || !Path.IsPathFullyQualified(link) ||
                        !string.Equals(Path.GetFullPath(link), mapping.PersistentPath, LocalPaths.Comparison))
                        throw new DeploymentException("HCSL-DEPLOY-PATH", "客户端框架持久链接已被替换。");
                    continue;
                }
                else if (link is not null && ManagedPluginRoute(framework) is { } route &&
                    Path.GetDirectoryName(relative)?.Replace('\\', '/') == "game/" + route.PluginRoot)
                {
                    var expected = InRoot(preset, route.DataRoot + "/" + Path.GetFileName(item));
                    if (!Path.IsPathFullyQualified(link) || !string.Equals(Path.GetFullPath(link), expected, LocalPaths.Comparison))
                        throw new DeploymentException("HCSL-DEPLOY-PATH", "客户端模块持久链接已被替换。");
                    continue;
                }
                LocalPaths.RejectLink(item);
                if (Directory.Exists(item)) Walk(item);
            }
        }
        Walk(runtime);
        foreach (var mapping in mappings)
            if (!Directory.Exists(Path.Combine(runtime, mapping.RuntimePath.Replace('/', Path.DirectorySeparatorChar))))
                throw new DeploymentException("HCSL-DEPLOY-PATH", "客户端框架持久目录缺失。");
    }

    internal static void PreserveClientPluginData(string runtime, string preset, string library,
        string? framework, DeploymentMapping[] mappings)
    {
        if (string.IsNullOrEmpty(runtime)) return;
        MigratePersistentFromRuntime(runtime, mappings);
        MigrateModuleDataFromRuntime(runtime, preset, framework, FrameworkPackages(preset, library, framework));
    }

    internal sealed class ClientPluginDeployment : IDisposable
    {
        private readonly PluginPlan plugins;
        private readonly FrameworkDataPlan data;
        internal string? Hash { get; }
        internal string? Framework { get; }
        internal DeploymentMapping[] Mappings { get; }
        internal ClientPluginDeployment(string stage, string runtime, string preset, string library,
            string instance, string? previousFramework)
        {
            var selection = PluginSet(preset, library);
            Hash = selection.Hash;
            Framework = FrameworkOf(selection.Packages);
            Mappings = ClientPluginMappings(preset, instance, Framework);
            data = PlanFrameworkData(preset, previousFramework, Framework);
            PluginPlan? pending = null;
            try
            {
                data.Apply();
                PreserveClientPluginData(runtime, preset, library, previousFramework, Mappings);
                SeedPersistentDefaults(Mappings, selection.Packages);
                foreach (var mapping in Mappings)
                {
                    Directory.CreateDirectory(mapping.PersistentPath);
                    var destination = InRoot(stage, mapping.RuntimePath);
                    if (Directory.Exists(destination)) Directory.Delete(destination, true);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    if (mapping.Kind == DeploymentMappingKind.Link)
                        Directory.CreateSymbolicLink(destination, mapping.PersistentPath);
                    else Directory.CreateDirectory(destination);
                }
                pending = PlanPlugins(stage, preset, selection.Packages,
                    Mappings.Where(m => m.SeedDefaults).Select(m => GameRelative(m.RuntimePath)).ToArray(), Framework, clientSource: true);
                pending.Apply();
                MaterializeMappings(stage, Mappings, DeploymentCopyMode.FullCopy);
                plugins = pending;
            }
            catch { pending?.Rollback(); data.Rollback(); throw; }
        }
        internal void Commit() { plugins.Commit(); data.Commit(); committed = true; }
        private bool committed;
        public void Dispose()
        {
            if (committed) return;
            plugins.Rollback();
            data.Rollback();
        }
    }
}
