using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows.Input;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.Services;
using HCSL.UI.Shared.Services;
using Avalonia.Media;
using TKCode.Arc;

namespace HCSL.Host.ViewModels;

public sealed class NavigationItem(string id, string label, string description) : ObservableObject
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    public string Description { get; } = description;
    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set { _isSelected = value; Notify(); } }
}

/// <summary>One page of the instance scope. Entering 实例管理 swaps the whole sidebar for these sections.</summary>
public sealed class InstanceSection(string id, string label) : ObservableObject
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set { _isSelected = value; Notify(); } }
}

public sealed class ShellViewModel : ObservableObject
{
    public string DefaultContentLibraryRoot { get; init; } = "";
    private string contentLibraryRoot = "";
    public string ContentLibraryRoot
    {
        get => contentLibraryRoot;
        set
        {
            if (contentLibraryRoot == value) return;
            contentLibraryRoot = value;
            Notify(); Notify(nameof(IsContentLibraryRootDefault));
        }
    }
    public bool IsContentLibraryRootDefault => ContentLibraryRoot == DefaultContentLibraryRoot;

    public SteamCmdController SteamCmd { get; }
    public HostServerController Servers { get; }
    public BaselineController Baseline { get; }
    private string logFontFamily = MonospaceFont.PreferredFamilyName;
    public string LogFontFamily
    {
        get => logFontFamily;
        set
        {
            if (logFontFamily == value) return;
            logFontFamily = value;
            Notify(); Notify(nameof(IsLogFontFamilyDefault)); Notify(nameof(LogFontPreviewFontFamily));
        }
    }
    private int memoryAllocationMiB = ServerMemoryPolicy.DefaultAllocationMiB;
    public bool IsMemoryAllocationDefault => MemoryAllocationMiB == ServerMemoryPolicy.DefaultAllocationMiB;
    public int MemoryAllocationMiB
    {
        get => memoryAllocationMiB;
        set
        {
            var normalized = ServerMemoryPolicy.NormalizeAllocation(value);
            if (memoryAllocationMiB == normalized) return;
            memoryAllocationMiB = normalized;
            Servers.GlobalMemoryAllocationMiB = normalized;
            Notify(); Notify(nameof(IsMemoryAllocationDefault)); Notify(nameof(MemoryAllocationGiB)); Notify(nameof(MemoryAllocationMaximumGiB)); Notify(nameof(MemoryUsageWarnThreshold)); Notify(nameof(IsMemoryAllocationOverAvailable)); Notify(nameof(MemoryAllocationBadgeLabel));
        }
    }
    public double MemoryAllocationGiB
    {
        get => MemoryAllocationMiB / 1024d;
        set => MemoryAllocationMiB = (int)Math.Round(value * 1024 / 256, MidpointRounding.AwayFromZero) * 256;
    }
    private long systemMemoryTotalBytes = 8L * 1024 * 1024 * 1024;
    private long systemMemoryUsedBytes = 4L * 1024 * 1024 * 1024;
    public ObservableCollection<UsageSegment> SystemMemorySegments { get; } = [new("system-used", "系统已用", 4)];
    public double SystemMemoryTotalGiB => Math.Max(1, systemMemoryTotalBytes / (double)(1024L * 1024 * 1024));
    public double SystemMemoryUsedGiB => Math.Clamp(systemMemoryUsedBytes / (double)(1024L * 1024 * 1024), 0, SystemMemoryTotalGiB);
    public double SystemMemoryAvailableGiB => Math.Max(0, SystemMemoryTotalGiB - SystemMemoryUsedGiB);
    public double MemoryAllocationMaximumGiB => Math.Max(MemoryAllocationGiB, SystemMemoryTotalGiB);
    public double MemoryUsageWarnThreshold => SystemMemoryTotalGiB <= 0
        ? 0.9 : Math.Clamp((SystemMemoryTotalGiB - MemoryAllocationGiB) / SystemMemoryTotalGiB, 0.01, 0.99);
    public bool IsMemoryAllocationOverAvailable => MemoryAllocationGiB > SystemMemoryAvailableGiB;
    public string MemoryAllocationBadgeLabel => IsMemoryAllocationOverAvailable ? $"本机仅 {SystemMemoryAvailableGiB:0.##} GiB 可用" : "";
    public void RefreshSystemMemoryUsage()
    {
        if (TryReadSystemMemory(out var total, out var available))
        {
            systemMemoryTotalBytes = total;
            systemMemoryUsedBytes = Math.Max(0, total - available);
        }
        else
        {
            var info = GC.GetGCMemoryInfo();
            if (info.TotalAvailableMemoryBytes <= 0) return;
            systemMemoryTotalBytes = info.TotalAvailableMemoryBytes;
            systemMemoryUsedBytes = Math.Clamp(info.MemoryLoadBytes, 0, systemMemoryTotalBytes);
        }
        Notify(nameof(SystemMemoryTotalGiB)); Notify(nameof(SystemMemoryUsedGiB)); Notify(nameof(SystemMemoryAvailableGiB)); Notify(nameof(MemoryAllocationMaximumGiB)); Notify(nameof(MemoryUsageWarnThreshold)); Notify(nameof(IsMemoryAllocationOverAvailable)); Notify(nameof(MemoryAllocationBadgeLabel));
        SystemMemorySegments[0].Value = SystemMemoryUsedGiB;
    }
    private static bool TryReadSystemMemory(out long total, out long available)
    {
        total = available = 0;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
                if (!GlobalMemoryStatusEx(ref status)) return false;
                total = (long)status.TotalPhys; available = (long)status.AvailPhys;
                return total > 0;
            }
            if (!OperatingSystem.IsLinux()) return false;
            var values = File.ReadLines("/proc/meminfo").Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(parts => parts.Length > 1 && parts[0] is "MemTotal:" or "MemAvailable:")
                .ToDictionary(parts => parts[0], parts => long.Parse(parts[1]) * 1024);
            if (!values.TryGetValue("MemTotal:", out total) || !values.TryGetValue("MemAvailable:", out available)) return false;
            return total > 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or OverflowException) { return false; }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);
    public FontFamily LogFontPreviewFontFamily => MonospaceFont.Resolve(LogFontFamily);
    private int logCacheRetentionDays = 30;
    public int LogCacheRetentionDays
    {
        get => logCacheRetentionDays;
        set
        {
            var normalized = Math.Clamp(value, 1, 3650);
            if (logCacheRetentionDays == normalized) return;
            logCacheRetentionDays = normalized;
            Notify(); Notify(nameof(IsLogCacheRetentionDaysDefault));
        }
    }
    private int logCacheMaxMiB = 512;
    public int LogCacheMaxMiB
    {
        get => logCacheMaxMiB;
        set
        {
            var normalized = Math.Clamp(value, 16, 102400);
            if (logCacheMaxMiB == normalized) return;
            logCacheMaxMiB = normalized;
            Notify(); Notify(nameof(IsLogCacheMaxMiBDefault));
        }
    }
    public IReadOnlyList<SelectOption> LogFontOptions { get; }
    public bool IsLogFontFamilyDefault => string.IsNullOrWhiteSpace(LogFontFamily) ||
        string.Equals(LogFontFamily, "Cascadia Mono", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(LogFontFamily, MonospaceFont.PreferredFamilyName, StringComparison.OrdinalIgnoreCase);
    public bool IsLogFontSizeDefault => LogFontSize == 14;
    public bool IsLogCacheRetentionDaysDefault => LogCacheRetentionDays == 30;
    public bool IsLogCacheMaxMiBDefault => LogCacheMaxMiB == 512;
    public bool IsExitPromptActionDefault => ExitPromptAction == "prompt";
    public void RestoreDefaultLogFontFamily()
    {
        if (string.IsNullOrWhiteSpace(LogFontFamily)) LogFontFamily = MonospaceFont.PreferredFamilyName;
    }
    private int logFontSize = 14;
    public int LogFontSize
    {
        get => logFontSize;
        set
        {
            var normalized = Math.Clamp(value, 8, 32);
            if (logFontSize == normalized) return;
            logFontSize = normalized;
            Notify(); Notify(nameof(IsLogFontSizeDefault)); Notify(nameof(LogFontPreviewHeight)); Notify(nameof(LogFontPreviewLineHeight));
        }
    }
    public double LogFontPreviewHeight => LogFontSize * 2 + 12;
    public double LogFontPreviewLineHeight => LogFontSize * 1.5;
    public IReadOnlyList<NavigationItem> Pages { get; } =
    [
        new("home", "首页", "选择实例，准备启动服务器。"),
        new("instance", "实例管理", "管理当前实例的配置、插件、地图与玩家授权。"),
        new("instances", "实例列表", "实例只保存配置与插件，共用全局最新版 CS2 服务端。"),
        new("downloads", "下载中心", "统一管理 CS2 服务端更新与插件下载。"),
        new("settings", "设置", "调整外观与应用偏好。")
    ];    public IReadOnlyList<InstanceSection> InstanceSections { get; } =
    [
        new("overview", "概览"),
        new("presets", "预设"),
        new("pools", "地图池")
    ];

    /// <summary>Sections of the preset scope: everything that belongs to one preset rather than to the instance.</summary>
    public IReadOnlyList<InstanceSection> PresetSections { get; } =
    [
        new("overview", "基本信息"),
        new("cfg", "CFG"),
        new("content", "框架"),
        new("plugins", "插件"),
        new("admins", "管理员")
    ];

    private InstanceSection? _selectedInstanceSection;
    private InstanceSection? _selectedPresetSection;
    private string? returnPageId;
    private Guid? managedPresetId;

    /// <summary>The section shown while 实例管理 is open; the sidebar selects it.</summary>
    public InstanceSection SelectedInstanceSection
    {
        get => _selectedInstanceSection ??= InstanceSections[0];
        private set
        {
            if (ReferenceEquals(SelectedInstanceSection, value)) return;
            SelectedInstanceSection.IsSelected = false;
            _selectedInstanceSection = value;
            value.IsSelected = true;
            Notify(nameof(SelectedInstanceSection));
            Notify(nameof(IsInstanceOverview));
            Notify(nameof(IsInstancePresets));
            Notify(nameof(IsInstancePools));
            Notify(nameof(IsInstanceScopeVisible));
        }
    }

    /// <summary>The preset being managed inside the preset scope; null means the instance scope is showing.</summary>
    public Guid? ManagedPresetId => managedPresetId;
    public bool IsPresetScope => IsInstance && managedPresetId is { } id &&
        Servers.Selected?.Entry.Presets.Any(p => p.Id == id) == true;
    public bool IsInstanceScopeVisible => IsInstance && !IsPresetScope;
    public string ManagedPresetName => managedPresetId is { } id
        ? Servers.Selected?.Entry.Presets.FirstOrDefault(p => p.Id == id)?.Name ?? ""
        : "";

    public InstanceSection SelectedPresetSection
    {
        get => _selectedPresetSection ??= PresetSections[0];
        private set
        {
            if (ReferenceEquals(SelectedPresetSection, value)) return;
            SelectedPresetSection.IsSelected = false;
            _selectedPresetSection = value;
            presetFrameworkCatalogOpen = false;
            value.IsSelected = true;
            Notify(nameof(SelectedPresetSection));
            NotifyPresetSections();
        }
    }

    public bool IsPresetOverview => IsPresetScope && SelectedPresetSection.Id == "overview";
    public bool IsPresetCfg => IsPresetScope && SelectedPresetSection.Id == "cfg";
    public bool IsPresetContent => IsPresetScope && SelectedPresetSection.Id == "content" && !presetFrameworkCatalogOpen;
    public bool IsPresetFrameworkCatalog => IsPresetScope && SelectedPresetSection.Id == "content" && presetFrameworkCatalogOpen;
    public bool IsDownloadWorkspace => IsDownloads || IsPresetFrameworkCatalog;
    public bool IsPresetPlugins => IsPresetScope && SelectedPresetSection.Id == "plugins";
    public bool IsPresetAdmins => IsPresetScope && SelectedPresetSection.Id == "admins";

    public void SelectPresetSection(string id)
    {
        if (PresetSections.FirstOrDefault(section => section.Id == id) is { } section)
            SelectedPresetSection = section;
    }

    /// <summary>Opens one preset of the managed instance; the back arrow returns to the instance scope.</summary>
    public void OpenPresetScope(Guid presetId)
    {
        if (!IsInstance) return;
        managedPresetId = presetId;
        Notify(nameof(ManagedPresetId));
        Notify(nameof(IsPresetScope));
        Notify(nameof(IsInstanceScopeVisible));
        Notify(nameof(ManagedPresetName));
        SelectedPresetSection = PresetSections[0];
        NotifyPresetSections();
    }

    public void ExitPresetScope()
    {
        managedPresetId = null;
        Notify(nameof(ManagedPresetId));
        Notify(nameof(IsPresetScope));
        Notify(nameof(IsInstanceScopeVisible));
        Notify(nameof(ManagedPresetName));
        SelectedInstanceSection = InstanceSections.First(section => section.Id == "presets");
        NotifyPresetSections();
    }
    private void NotifyPresetSections()
    {
        Notify(nameof(IsPresetOverview));
        Notify(nameof(IsPresetCfg));
        Notify(nameof(IsPresetContent));
        Notify(nameof(IsPresetFrameworkCatalog));
        Notify(nameof(IsDownloadWorkspace));
        Notify(nameof(IsPresetPlugins));
        Notify(nameof(IsPresetAdmins));
    }

    public bool IsInstanceOverview => IsInstance && SelectedInstanceSection.Id == "overview";
    public bool IsInstancePresets => IsInstance && SelectedInstanceSection.Id == "presets";
    public bool IsInstancePools => IsInstance && SelectedInstanceSection.Id == "pools";

    public void SelectInstanceSection(string id)
    {
        if (InstanceSections.FirstOrDefault(section => section.Id == id) is { } section)
            SelectedInstanceSection = section;
    }

    /// <summary>
    /// 实例管理 is a scope, not a peer page: entering it records where the operator came from and manages the startup
    /// instance chosen in 实例列表, so the back button restores exactly that one page.
    /// </summary>
    /// <summary>Opens the scope; without an instance it manages the startup instance chosen in the list.</summary>
    private void EnterInstanceScope(HostInstanceItem? instance = null)
    {
        if (!IsInstance) returnPageId = SelectedPage.Id;
        if (Pages.FirstOrDefault(page => page.Id == "instance") is not { } page) return;
        if (instance is not null) Servers.Selected = instance;
        else if (StartupInstanceId is { } startup && Servers.Instances.FirstOrDefault(i => i.Entry.Id == startup) is { } item)
            Servers.Selected = item;
        SelectedPage = page;
        ClearPresetScope();
        SelectedInstanceSection = InstanceSections[0];
    }

    private void ClearPresetScope()
    {
        if (managedPresetId is null) return;
        managedPresetId = null;
        Notify(nameof(ManagedPresetId));
        Notify(nameof(IsPresetScope));
        Notify(nameof(IsInstanceScopeVisible));
        Notify(nameof(ManagedPresetName));
        NotifyPresetSections();
    }

    /// <summary>
    /// Manages one instance without making it the startup one: the row menu opens the row it was invoked on, while the
    /// list keeps its own startup choice.
    /// </summary>
    public void OpenInstanceScope(HostInstanceItem? instance = null) => EnterInstanceScope(instance);

    public void ExitInstanceScope()
    {
        ClearPresetScope();
        NavigateCommand.Execute(returnPageId ?? "instances");
    }

    /// <summary>Used by entry points that name one section, such as the home page's map-pool button.</summary>
    public void OpenInstanceSection(string section)
    {
        EnterInstanceScope();
        SelectInstanceSection(section);
    }

    private Guid? startupInstanceId;
    public Guid? StartupInstanceId => startupInstanceId is { } id && Servers.Instances.Any(i => i.Entry.Id == id)
        ? id : Servers.Selected?.Entry.Id;
    public void RememberStartupInstance()
    {
        startupInstanceId = StartupInstanceId;
        Notify(nameof(StartupInstanceId));
    }
    public void RestoreStartupInstance(Guid instanceId)
    {
        if (Servers.Instances.FirstOrDefault(item => item.Entry.Id == instanceId) is { } item)
            SelectStartupInstance(item);
    }
    public bool SelectStartupInstance(HostInstanceItem item)
    {
        if (item.Entry.Definition is null) return false;
        Servers.Selected = item;
        if (Servers.Selected?.Entry.Id != item.Entry.Id) return false;
        startupInstanceId = item.Entry.Id;
        Notify(nameof(StartupInstanceId));
        return true;
    }

    private NavigationItem _selectedPage;
    private string _selectedTheme = "跟随系统";
    private string _selectedAccent = "violet";
    private string exitPromptAction = "prompt";
    private double _backgroundOpacityPercent = 100;
    public bool IsBackgroundOpacityDefault => BackgroundOpacityPercent == 100;
    public bool IsSidebarTintDefault => SidebarTintPercent == 72;
    public bool IsSidebarBlurDefault => SidebarBlurRadius == 18;
    public double BackgroundOpacityPercent
    {
        get => _backgroundOpacityPercent;
        set
        {
            if (!double.IsFinite(value)) return;
            var clamped = Math.Clamp(value, 0, 100);
            if (_backgroundOpacityPercent == clamped) return;
            _backgroundOpacityPercent = clamped;
            Notify(); Notify(nameof(IsBackgroundOpacityDefault)); Notify(nameof(BackgroundOpacity)); Notify(nameof(BackgroundOpacityLabel));
        }
    }
    public double BackgroundOpacity => BackgroundOpacityPercent / 100;
    public string BackgroundOpacityLabel => $"{BackgroundOpacityPercent:0}%";
    private double _sidebarTintPercent = 72;
    public double SidebarTintPercent
    {
        get => _sidebarTintPercent;
        set
        {
            if (!double.IsFinite(value)) return;
            var clamped = Math.Clamp(value, 0, 100);
            if (_sidebarTintPercent == clamped) return;
            _sidebarTintPercent = clamped;
            Notify(); Notify(nameof(IsSidebarTintDefault)); Notify(nameof(SidebarTintOpacity)); Notify(nameof(SidebarTintLabel));
        }
    }
    public double SidebarTintOpacity => SidebarTintPercent / 100;
    public string SidebarTintLabel => $"{SidebarTintPercent:0}%";

    private double _sidebarBlurRadius = 18;
    public double SidebarBlurRadius
    {
        get => _sidebarBlurRadius;
        set
        {
            if (!double.IsFinite(value)) return;
            var clamped = Math.Clamp(value, 0, 32);
            if (_sidebarBlurRadius == clamped) return;
            _sidebarBlurRadius = clamped;
            Notify(); Notify(nameof(IsSidebarBlurDefault)); Notify(nameof(SidebarBlurLabel));
        }
    }
    public string SidebarBlurLabel => $"{SidebarBlurRadius:0} px";
    public string VersionLabel => ProductVersion.Display;
    public bool DownloadsBlocked { get; set; }
    public ICommand NavigateCommand { get; }

    private NavigationItem? settingsReturnPage;

    public void ExitSettings()
    {
        if (!IsSettings || DownloadsBlocked) return;
        SelectedPage = settingsReturnPage ?? Pages[0];
        settingsReturnPage = null;
    }

    public ShellViewModel(IThemeService themeService, SteamCmdController steamCmd, HostServerController servers, BaselineController baseline)
    {
        SteamCmd = steamCmd;
        Servers = servers;
        Baseline = baseline;
        LogFontOptions = MonospaceFont.AvailableFamilies
            .Select(name => new SelectOption(name, name)).ToArray();
        Servers.GlobalMemoryAllocationMiB = MemoryAllocationMiB;
        _selectedPage = Pages[0];
        _selectedPage.IsSelected = true;
        NavigateCommand = new RelayCommand(value =>
        {
            if (DownloadsBlocked || value is not string id || Pages.FirstOrDefault(page => page.Id == id) is not { } page) return;
            if (id == "settings")
            {
                if (!IsSettings) settingsReturnPage = SelectedPage;
                SelectedPage = page;
                return;
            }
            if (id == "instance") { EnterInstanceScope(); return; }
            returnPageId = null;
            if (id == "home" && StartupInstanceId is { } startup &&
                Servers.Instances.FirstOrDefault(i => i.Entry.Id == startup) is { } item)
                Servers.Selected = item;
            SelectedPage = page;
        });
        _themeService = themeService;
    }

    private readonly IThemeService _themeService;
    private bool presetFrameworkCatalogOpen;

    internal void OpenPresetFrameworkCatalog()
    {
        if (!IsPresetContent) return;
        presetFrameworkCatalogOpen = true;
        NotifyPresetSections();
    }

    internal void ReturnToPresetFrameworks()
    {
        presetFrameworkCatalogOpen = false;
        NotifyPresetSections();
    }

    public NavigationItem SelectedPage
    {
        get => _selectedPage;
        private set
        {
            if (_selectedPage == value) return;
            _selectedPage.IsSelected = false;
            _selectedPage = value;
            presetFrameworkCatalogOpen = false;
            _selectedPage.IsSelected = true;
            Notify(); Notify(nameof(IsHome)); Notify(nameof(IsSettings)); Notify(nameof(IsInstance)); Notify(nameof(IsInstances)); Notify(nameof(IsDownloads));
            Notify(nameof(IsInstanceOverview)); Notify(nameof(IsInstancePresets));
            Notify(nameof(IsInstancePools)); Notify(nameof(IsInstanceScopeVisible));
            Notify(nameof(IsPresetScope));
            NotifyPresetSections();
        }
    }
    public bool IsHome => SelectedPage.Id == "home";
    public bool IsSettings => SelectedPage.Id == "settings";
    public bool IsInstance => SelectedPage.Id == "instance";
    public bool IsInstances => SelectedPage.Id == "instances";
    public bool IsDownloads => SelectedPage.Id == "downloads";
    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (_selectedTheme == value) return;
            _selectedTheme = value;
            ApplyTheme();
            Notify(); Notify(nameof(IsThemeDefault));
        }
    }
    public bool IsThemeDefault => SelectedTheme == "跟随系统";
    public string SelectedAccent
    {
        get => _selectedAccent;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "violet" : value.Trim().ToLowerInvariant();
            if (_selectedAccent == normalized) return;
            _selectedAccent = normalized;
            ApplyTheme();
            Notify(); Notify(nameof(IsAccentDefault));
        }
    }
    public bool IsAccentDefault => SelectedAccent == "violet";
    public string ExitPromptAction
    {
        get => exitPromptAction;
        set
        {
            var normalized = value is "direct" or "stop" ? value : "prompt";
            if (exitPromptAction == normalized) return;
            exitPromptAction = normalized;
            Notify(); Notify(nameof(IsExitPromptActionDefault));
        }
    }

    private void ApplyTheme() => _themeService.Apply(SelectedTheme switch
    {
        "浅色" => ThemePreference.Light,
        "深色" => ThemePreference.Dark,
        _ => ThemePreference.System
    }, SelectedAccent);
}
