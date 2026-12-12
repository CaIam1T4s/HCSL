using System.ComponentModel;
using HCSL.Core;
using TKCode.Arc;

namespace HCSL.Host.ViewModels;

/// <summary>One catalog row: the map, its source, and which pool of the current instance holds it.</summary>
public sealed class MapRow : INotifyPropertyChanged
{
    private readonly List<PresenceStackViewer> pools = [];
    private bool inPool, isSelected;
    public IReadOnlyList<string> PoolNames { get; private set; } = [];
    private string? poolName;

    public MapRow(MapCatalogEntry entry, IReadOnlyList<string> poolNames)
    {
        Entry = entry;
        SetPools(poolNames);
    }

    public MapCatalogEntry Entry { get; }
    public string Name => Entry.Name;
    public string? WorkshopId => Entry.WorkshopId;
    public MapCatalogSource Source => Entry.Source;
    public bool Downloaded => !Entry.Incomplete && (Entry.Source == MapCatalogSource.Standard || Entry.SizeBytes > 0 || Entry.WorkshopId is not null && !Entry.Incomplete);
    public bool InPool => inPool;

    /// <summary>The page keeps at most one row selected; the radio column binds here.</summary>
    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (isSelected == value) return;
            isSelected = value;
            Raise(nameof(IsSelected));
        }
    }

    public string Key => Entry.Key;
    public ServerMapTarget Target => Entry.Source switch
    {
        MapCatalogSource.Workshop => new(ServerMapKind.Workshop, Entry.WorkshopId!),
        MapCatalogSource.Custom => new(ServerMapKind.Custom, Entry.Name),
        _ => new(ServerMapKind.Standard, Entry.Name)
    };
    public IReadOnlyList<PresenceStackViewer> Pools => pools;
    public string PoolText => poolName ?? "";

    /// <summary>Stable source key consumed by the source filter.</summary>
    public string FilterSource => Entry.Source switch
    {
        MapCatalogSource.Preview => "preview",
        MapCatalogSource.Workshop => "workshop",
        MapCatalogSource.Custom => "unknown",
        _ => "standard"
    };

    public string SourceFilterText => Entry.Source switch
    {
        MapCatalogSource.Preview => "预览",
        MapCatalogSource.Workshop => "工坊",
        MapCatalogSource.Custom => "未知",
        _ => "内置地图"
    };

    public string SourceText => Entry.Source switch
    {
        MapCatalogSource.Preview => "预览",
        MapCatalogSource.Workshop => Entry.Incomplete ? "未下载" : "工坊",
        MapCatalogSource.Custom => "未知",
        _ => "内置地图"
    };

    /// <summary>The source key and source option text accepted from FilterToolbar chips.</summary>
    public IReadOnlyList<string> SourceFilterValues => [FilterSource, SourceFilterText];

    public BadgeTone SourceTone => Entry.Source switch
    {
        MapCatalogSource.Preview => BadgeTone.Neutral,
        MapCatalogSource.Workshop => Entry.Incomplete ? BadgeTone.Neutral : BadgeTone.Info,
        MapCatalogSource.Custom => BadgeTone.Warning,
        _ => BadgeTone.Success
    };

    /// <summary>Every pool of the instance that holds this map; the presence stack shows their initials.</summary>
    public void SetPools(IReadOnlyList<string> names)
    {
        pools.Clear();
        PoolNames = names;
        foreach (var name in names) pools.Add(new PresenceStackViewer(name));
        poolName = names.Count == 0 ? null : string.Join("、", names);
        inPool = names.Count > 0;
        Raise(nameof(InPool));
        Raise(nameof(PoolText));
        Raise(nameof(Pools));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
