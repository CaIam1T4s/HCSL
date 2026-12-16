using System.Text.Json.Nodes;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Storage;

internal static class UserSettingsTests
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Run(string root)
    {
        var app = Path.Combine(root, "app");
        var user = Path.Combine(root, "user");
        Directory.CreateDirectory(app);
        Directory.CreateDirectory(user);
        var appFile = Path.Combine(app, "settings.json");
        var userFile = Path.Combine(user, "settings.json");
        var previous = Environment.GetEnvironmentVariable("HCSL_SETTINGS_FILE");
        Environment.SetEnvironmentVariable("HCSL_SETTINGS_FILE", null);
        try
        {
            UserSettingsProfile Discover() => UserSettingsProfile.Discover(applicationDirectory: app, standardDirectory: user);
            var missing = Discover();
            Check(missing.Mode == UserSettingsMode.Standard && missing.SettingsFilePath == userFile && !File.Exists(userFile), "discovery must be read only and standard by default");
            var explicitFile = Path.Combine(root, "isolated", "settings.json");
            var isolated = UserSettingsProfile.Discover(explicitFile);
            Check(isolated.SettingsFilePath == explicitFile && isolated.DataRoot == Path.Combine(root, "isolated", "data"), "missing explicit settings must stay isolated");
            File.WriteAllText(appFile, "{}");
            Check(Discover().SettingsFilePath == userFile, "portable discovery requires an explicit marker");
            File.WriteAllText(appFile, "{\"storage.mode\":true}");
            Check(Discover().Mode == UserSettingsMode.Standard, "wrong marker type must not enable portable mode");
            File.WriteAllText(appFile, "{broken");
            try { Discover(); throw new Exception("corrupt configuration was silently ignored"); }
            catch (InvalidDataException) { }
            File.Delete(appFile);
            Console.WriteLine("PASS settings.discovery.explicit-isolation-and-corruption");

            File.WriteAllText(userFile, """
                {"appearance.theme":"dark", "appearance.backgroundOpacityPercent":"bad",
                 "appearance.sidebarTintPercent":999,"appearance.sidebarBlurRadius":{},
                 "steamcmd.installIfMissing":false,"steamcmd.loginTimeoutSeconds":[],
                 "future.option":{"enabled":true},"storage.externalLibraries":[null,{"path":12}]}
                """);
            var settings = Discover();
            Check(settings.Theme == "dark" && settings.BackgroundOpacityPercent == 100 && settings.SidebarTintPercent == 100 && settings.SidebarBlurRadius == 18,
                "bad field types must use defaults and numeric ranges must clamp");
            Check(!settings.SteamCmdInstallIfMissing && settings.SteamCmdLoginTimeoutSeconds == 600 && settings.ExternalLibraries.Count == 0, "SteamCMD and library defaults");
            settings.Save();
            Check(JsonNode.Parse(File.ReadAllText(userFile))!["future.option"]!["enabled"]!.GetValue<bool>(), "unknown keys must survive saving");
            Console.WriteLine("PASS settings.read-write.defaults-types-ranges-and-unknown-keys");

            var external = Path.Combine(root, "external");
            var startup = Guid.NewGuid().ToString("D");
            settings = settings with { ExternalLibraries = [new("Scrim", external)], SelectedExternalLibrary = external, StartupInstanceId = startup };
            settings.Save();
            var session = new UserSettingsSession(settings, app, user);
            session.RequestMode(UserSettingsMode.Portable);
            Check(Discover().Mode == UserSettingsMode.Portable && session.Current.Workspace == settings.Workspace && session.Pending?.DataRoot == Path.Combine(app, "data"),
                "enable must select portable on next discovery without redirecting the running workspace");
            session.Update(value => value with { Theme = "light" });
            var portable = Discover();
            Check(portable.Theme == "light" && portable.ExternalLibraries.Single().Path == external && portable.SelectedExternalLibrary == external && portable.StartupInstanceId == startup,
                "pending preferences, bookmarks and startup instance must persist");
            var text = JsonNode.Parse(File.ReadAllText(appFile))!;
            Check(text["storage.dataRoot"]!.GetValue<string>() == "data" && text["storage.externalLibraries"]![0]!["path"]!.GetValue<string>() == external,
                "portable defaults are relative while external paths remain absolute");
            var restarted = new UserSettingsSession(portable, app, user);
            restarted.RequestMode(UserSettingsMode.Standard);
            restarted.Update(value => value with { SidebarBlurRadius = 10 });
            Check(Discover().Mode == UserSettingsMode.Standard && Discover().SidebarBlurRadius == 10 && restarted.Current.Mode == UserSettingsMode.Portable,
                "disable and subsequent changes must not recreate the portable marker");
            Console.WriteLine("PASS settings.mode.enable-disable-restart-and-bookmarks");

            // A portable directory remains usable after moving it, including stable workspace identities.
            var portableFile = Path.Combine(root, "move-from", "settings.json");
            var movable = UserSettingsProfile.Defaults(UserSettingsMode.Portable, portableFile);
            movable.Save();
            WorkspaceIdentity identity;
            using (var lease = new LocalWorkspaceManager().Acquire(movable.Workspace)) identity = lease.Identity;
            var entry = new LocalInstanceStore().Execute(movable.Workspace, new(InstanceAction.Create, Name: "Portable")).Instances.Single();
            var movedRoot = Path.Combine(root, "move-to");
            Directory.Move(movable.SettingsFileDirectory, movedRoot);
            var moved = UserSettingsProfile.Load(Path.Combine(movedRoot, "settings.json"));
            using (var lease = new LocalWorkspaceManager().Acquire(moved.Workspace)) Check(lease.Identity == identity, "moving portable roots changed identity");
            Check(new LocalInstanceStore().Execute(moved.Workspace, new(InstanceAction.List)).Instances.Single().Id == entry.Id, "portable instance disappeared after moving");
            Check(!Directory.Exists(Path.Combine(movedRoot, "config")) && Directory.GetFiles(movedRoot, "settings.json", SearchOption.AllDirectories).Length == 1,
                "there must be one user settings file and no new config directory");
            Console.WriteLine("PASS settings.portable.move-retains-workspace-and-instance-identities");

            var legacyRoot = Path.Combine(root, "legacy");
            var oldRequest = new WorkspaceRequest(Path.Combine(legacyRoot, "config"), Path.Combine(legacyRoot, "custom-data"), Path.Combine(legacyRoot, "custom-library"));
            WorkspaceIdentity oldIdentity;
            using (var lease = new LocalWorkspaceManager().Acquire(oldRequest)) oldIdentity = lease.Identity;
            File.Move(Path.Combine(oldRequest.SettingsRoot, LocalWorkspaceManager.BindingsFileName), Path.Combine(oldRequest.SettingsRoot, "settings.json"));
            var migrated = UserSettingsProfile.Load(Path.Combine(legacyRoot, "settings.json")).PrepareStorage();
            using (var lease = new LocalWorkspaceManager().Acquire(migrated.Workspace)) Check(lease.Identity == oldIdentity, "legacy migration changed workspace identities");
            Check(!Directory.Exists(oldRequest.SettingsRoot) && UserSettingsProfile.Load(migrated.SettingsFilePath).DataRoot == oldRequest.DataRoot,
                "legacy config must migrate without losing custom roots");
            Console.WriteLine("PASS settings.migration.legacy-identities-and-custom-roots");

            var contentProfile = UserSettingsProfile.Defaults(UserSettingsMode.Portable, Path.Combine(root, "content", "settings.json"));
            contentProfile.Save();
            WorkspaceIdentity initialContentIdentity;
            using (var lease = new LocalWorkspaceManager().Acquire(contentProfile.Workspace)) initialContentIdentity = lease.Identity;
            File.WriteAllText(Path.Combine(contentProfile.LibraryRoot, "server", "keep.txt"), "old content");
            var contentSession = new UserSettingsSession(contentProfile);
            var newContent = Path.Combine(root, "other-content");
            contentSession.RequestLibraryRoot(newContent);
            Check(contentSession.Current.LibraryRoot == contentProfile.LibraryRoot && UserSettingsProfile.Load(contentProfile.SettingsFilePath).LibraryRoot == newContent,
                "content path must be staged for restart without redirecting active requests");
            var contentReloaded = UserSettingsProfile.Load(contentProfile.SettingsFilePath);
            using (new LocalWorkspaceManager().Acquire(contentProfile.Workspace))
            {
                try { contentReloaded.PrepareWorkspace(); throw new Exception("busy content library was rebound"); }
                catch (WorkspaceException error) when (error.Code == "HCSL-LOCK") { }
            }
            contentReloaded.PrepareWorkspace();
            using (var lease = new LocalWorkspaceManager().Acquire(contentReloaded.Workspace))
                Check(lease.Identity.DataId == initialContentIdentity.DataId && lease.Identity.LibraryId != initialContentIdentity.LibraryId,
                    "library rebinding must retain instance data identity and use the target library's identity");
            Check(File.ReadAllText(Path.Combine(contentProfile.LibraryRoot, "server", "keep.txt")) == "old content", "library rebinding deleted old content");
            Console.WriteLine("PASS settings.content-library.staged-rebind-preserves-data-and-refuses-busy-workspaces");

            var badTarget = Path.Combine(root, "blocked");
            Directory.CreateDirectory(badTarget);
            Directory.CreateDirectory(Path.Combine(badTarget, "settings.json"));
            var failed = new UserSettingsSession(Discover(), badTarget, user);
            try { failed.RequestMode(UserSettingsMode.Portable); throw new Exception("unwritable target accepted"); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            Check(failed.Pending is null && Discover().Mode == UserSettingsMode.Standard, "failed switch changed active state");
            Console.WriteLine("PASS settings.mode.failed-save-retains-active-state");
        }
        finally { Environment.SetEnvironmentVariable("HCSL_SETTINGS_FILE", previous); }
    }
}
