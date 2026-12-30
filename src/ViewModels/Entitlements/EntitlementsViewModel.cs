using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ColekUI.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using PSNav.Infrastructure.Export;
using PSNav.Models.Consoles;
using PSNav.Models.Entitlements;
using PSNav.Models.Messages;
using PSNav.Repositories.Consoles;
using PSNav.Repositories.Entitlements;
using PSNav.Repositories.Settings;
using PSNav.Services.Consoles;

namespace PSNav.ViewModels.Entitlements;

public partial class FilterOption : ViewModelBase
{
    public string DisplayName { get; init; } = string.Empty;
    public object? Value { get; init; }

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        OnSelectionChanged?.Invoke();
        if (!value) OnHiddenAction?.Invoke();
    }

    public Action? OnSelectionChanged { get; init; }
    public Action? OnHiddenAction { get; init; }
}

public sealed partial class EntitlementsViewModel : ViewModelBase, IBusyState
{
    private const string HiddenColumnsSettingKey = "Entitlements:HiddenColumns";
    private const string AcquisitionDateColumn = "Acquisition date";

    private readonly IEntitlementsRepository _entitlementsRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IConsolesRepository _consolesRepository;
    private readonly IConsoleInstallService _consoleInstallService;
    private readonly IPackageManifestService _packageManifestService;

    public EntitlementsViewModel(IEntitlementsRepository entitlementsRepository,
        ISettingsRepository settingsRepository, IConsolesRepository consolesRepository,
        IConsoleInstallService consoleInstallService, IPackageManifestService packageManifestService)
    {
        _entitlementsRepository = entitlementsRepository;
        _settingsRepository = settingsRepository;
        _consolesRepository = consolesRepository;
        _consoleInstallService = consoleInstallService;
        _packageManifestService = packageManifestService;
        InitializeColumns();
        WeakReferenceMessenger.Default.Register<ConsolesChangedMessage>(this, (_, _) =>
        {
            RefreshAllEntitlements();
            RefreshDownloadTargets();
        });
        WeakReferenceMessenger.Default.Register<AccountsSynchronizedMessage>(this, (_, _) => RefreshAllEntitlements());
        WeakReferenceMessenger.Default.Register<AccountDeletedMessage>(this, (_, _) => RefreshAllEntitlements());
        WeakReferenceMessenger.Default.Register<AccountUpdatedMessage>(this, (_, _) => RefreshAllEntitlements());
    }

    public ObservableCollection<FilterOption> AvailableColumns { get; } = [];

    private bool _columnsInitialized;

    private void InitializeColumns()
    {
        if (_columnsInitialized) return;
        _columnsInitialized = true;
        var hidden = _settingsRepository.Get<List<string>>(HiddenColumnsSettingKey)?.ToHashSet() ?? [AcquisitionDateColumn];

        void AddColumn(string name, ObservableCollection<FilterOption>? filterToClear = null)
        {
            AvailableColumns.Add(new FilterOption
            {
                DisplayName = name,
                IsSelected = !hidden.Contains(name),
                OnSelectionChanged = SaveColumnSelection,
                OnHiddenAction = filterToClear is null ? null : () => ClearFilter(filterToClear)
            });
        }

        AddColumn("Icon");
        AddColumn("Name");
        AddColumn("Title ID");
        AddColumn("Owner", AvailableOwners);
        AddColumn("Platform", AvailablePlatforms);
        AddColumn("Type", AvailableTypes);
        AddColumn("Retention", AvailableRetentions);
        AddColumn("Feature", AvailableFeatures);
        AddColumn("Membership", AvailableMemberships);
        AddColumn(AcquisitionDateColumn);
    }

    private void SaveColumnSelection() =>
        _settingsRepository.Set(HiddenColumnsSettingKey,
            AvailableColumns.Where(c => !c.IsSelected).Select(c => c.DisplayName).ToList());

    private static readonly Dictionary<string, Func<Entitlement, string?>> ExportValueSelectors = new()
    {
        ["Name"] = e => e.Name,
        ["Title ID"] = e => e.TitleId,
        ["Owner"] = e => e.OwnerOnlineId,
        ["Platform"] = e => e.PlatformDisplayString,
        ["Type"] = e => e.TypeDisplayString,
        ["Retention"] = e => e.RetentionPolicyDisplayString,
        ["Feature"] = e => e.FeatureTypeDisplayString,
        ["Membership"] = e => e.MembershipDisplayString,
        [AcquisitionDateColumn] = e => e.AcquisitionDateDisplayString
    };

    public async Task ExportToCsvAsync(Stream stream, IEnumerable<Entitlement> rows)
    {
        var columns = AvailableColumns
            .Where(c => c.IsSelected && ExportValueSelectors.ContainsKey(c.DisplayName))
            .Select(c => (Header: c.DisplayName, Selector: ExportValueSelectors[c.DisplayName]))
            .ToList();

        await CsvWriter.WriteAsync(stream,
            columns.Select(c => c.Header).ToList(),
            rows.Select(e => (IReadOnlyList<string?>)columns.Select(c => c.Selector(e)).ToList()));
    }

    private void ClearFilter(ObservableCollection<FilterOption> options)
    {
        foreach (FilterOption option in options) option.IsSelected = false;
        ApplyFilters();
    }

    private IReadOnlyList<Entitlement>? _allEntitlements;
    public ObservableCollection<Entitlement> FilteredEntitlements { get; } = [];

    [ObservableProperty] private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        ApplyFilters();
    }

    public ObservableCollection<FilterOption> AvailableOwners { get; } = [];
    public ObservableCollection<FilterOption> AvailablePlatforms { get; } = [];
    public ObservableCollection<FilterOption> AvailableTypes { get; } = [];
    public ObservableCollection<FilterOption> AvailableRetentions { get; } = [];
    public ObservableCollection<FilterOption> AvailableFeatures { get; } = [];
    public ObservableCollection<FilterOption> AvailableMemberships { get; } = [];
    private ObservableCollection<FilterOption> AvailableIsActive { get; } = [];

    public bool IsOwnerFiltered => AvailableOwners.Any(x => x.IsSelected);
    public bool IsPlatformFiltered => AvailablePlatforms.Any(x => x.IsSelected);
    public bool IsTypeFiltered => AvailableTypes.Any(x => x.IsSelected);
    public bool IsRetentionsFiltered => AvailableRetentions.Any(x => x.IsSelected);
    public bool IsFeaturesFiltered => AvailableFeatures.Any(x => x.IsSelected);
    public bool IsMembershipsFiltered => AvailableMemberships.Any(x => x.IsSelected);
    public bool IsActiveFiltered => AvailableIsActive.Any(x => x.IsSelected);

    [ObservableProperty] private Entitlement? _selectedEntitlement;

    partial void OnSelectedEntitlementChanged(Entitlement? value)
    {
        RefreshDownloadTargets();
    }

    public ObservableCollection<ConsoleModel> DownloadTargetConsoles { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload))]
    private bool _isDownloadBusy;

    [ObservableProperty] private string? _downloadStatus;

    bool IBusyState.IsBusy => IsDownloadBusy;

    string? IBusyState.BusyText => DownloadStatus;

    double? IBusyState.BusyProgress => null;

    [ObservableProperty] private string? _downloadToolTip;

    [ObservableProperty] private string? _noDownloadTargetsText;

    public bool CanDownload => SelectedEntitlement?.HasReferencePackageUrl == true && !IsDownloadBusy &&
                               !ReferencePackage.IsLicenseOnly(SelectedEntitlement.Type);

    public void RefreshDownloadTargets()
    {
        Entitlement? entitlement = SelectedEntitlement;
        bool isPs5Entitlement = ConsolePlatform.IsPs5(entitlement?.Platform);

        DownloadTargetConsoles.Clear();
        if (entitlement?.HasReferencePackageUrl == true)
        {
            foreach (ConsoleModel console in _consolesRepository.GetAllConsoles())
            {
                if (string.IsNullOrWhiteSpace(console.IpAddress))
                    continue;

                if (isPs5Entitlement && ConsolePlatform.IsPs4(console.Platform))
                    continue;

                DownloadTargetConsoles.Add(console);
            }
        }

        NoDownloadTargetsText = DownloadTargetConsoles.Count > 0
            ? null
            : isPs5Entitlement
                ? "No PS5 consoles with an IP address"
                : "No consoles with an IP address";
        OnPropertyChanged(nameof(CanDownload));
    }

    public async Task SendToConsoleAsync(ConsoleModel console)
    {
        Entitlement? entitlement = SelectedEntitlement;
        if (IsDownloadBusy || entitlement?.HasReferencePackageUrl != true)
            return;

        DownloadStatus = $"Sending package to {console.Name}...";
        IsDownloadBusy = true;
        try
        {
            await _consoleInstallService.SendToConsoleAsync(entitlement, console);
        }
        finally
        {
            IsDownloadBusy = false;
            DownloadStatus = null;
        }
    }

    public async Task<IReadOnlyList<string>> GetPackageUrlsAsync()
    {
        Entitlement? entitlement = SelectedEntitlement;
        if (IsDownloadBusy || entitlement?.HasReferencePackageUrl != true)
            return [];

        DownloadStatus = "Resolving package URLs...";
        IsDownloadBusy = true;
        try
        {
            return await _packageManifestService.GetPackageUrlsAsync(entitlement);
        }
        finally
        {
            IsDownloadBusy = false;
            DownloadStatus = null;
        }
    }

    [ObservableProperty] private bool _isImageOverlayVisible;

    [ObservableProperty] private byte[]? _fullImageBytes;

    [RelayCommand]
    private void LoadAllEntitlements()
    {
        InitializeColumns();
        RefreshDownloadTargets();
        if (FilteredEntitlements.Count > 0) return;
        RefreshAllEntitlements();
    }

    private void RefreshAllEntitlements()
    {
        _allEntitlements = _entitlementsRepository.GetAllEntitlements();
        UpdateFilterOptions();
        ApplyFilters();
    }

    private void UpdateFilterOptions()
    {
        if (_allEntitlements is null) return;

        var owners = _allEntitlements.Select(e => e.OwnerOnlineId).Distinct().OrderBy(x => x).ToList();
        var platforms = _allEntitlements.Select(e => e.PlatformDisplayString).Distinct()
            .OrderBy(x => x == "N/A").ThenBy(x => x).ToList();
        var types = _allEntitlements.Select(e => e.TypeDisplayString).Distinct().OrderBy(x => x == "N/A").ThenBy(x => x)
            .ToList();
        var retentions = _allEntitlements.Select(e => e.RetentionPolicyDisplayString).Distinct()
            .OrderBy(x => x == "N/A").ThenBy(x => x).ToList();
        var features = _allEntitlements.Select(e => e.FeatureTypeDisplayString).Distinct().OrderBy(x => x == "N/A")
            .ThenBy(x => x).ToList();
        var memberships = _allEntitlements.Select(e => e.MembershipDisplayString).Distinct().OrderBy(x => x == "N/A")
            .ThenBy(x => x).ToList();

        UpdateFilterCollection(AvailableOwners, owners);
        UpdateFilterCollection(AvailablePlatforms, platforms);
        UpdateFilterCollection(AvailableTypes, types);
        UpdateFilterCollection(AvailableRetentions, retentions);
        UpdateFilterCollection(AvailableFeatures, features);
        UpdateFilterCollection(AvailableMemberships, memberships);

        UpdateIsActiveFilter();
    }

    private void UpdateFilterCollection(ObservableCollection<FilterOption> collection, IReadOnlyList<string?> newItems)
    {
        var currentSelected = collection.Where(x => x.IsSelected).Select(x => x.Value as string).ToHashSet();

        var toAdd = newItems.Where(x => x != null).Cast<string>().ToList();

        var currentItems = collection.Select(x => x.DisplayName).ToList();
        if (currentItems.SequenceEqual(toAdd)) return;

        collection.Clear();
        foreach (var item in toAdd)
        {
            collection.Add(new FilterOption
            {
                DisplayName = item,
                Value = item,
                IsSelected = currentSelected.Contains(item),
                OnSelectionChanged = ApplyFilters
            });
        }
    }

    private void UpdateIsActiveFilter()
    {
        if (AvailableIsActive.Count > 0) return;

        AvailableIsActive.Add(new FilterOption
            { DisplayName = "Active", Value = true, OnSelectionChanged = ApplyFilters });
        AvailableIsActive.Add(new FilterOption
            { DisplayName = "Inactive", Value = false, OnSelectionChanged = ApplyFilters });
    }

    private void ApplyFilters()
    {
        if (_allEntitlements is null) return;

        OnPropertyChanged(nameof(IsOwnerFiltered));
        OnPropertyChanged(nameof(IsPlatformFiltered));
        OnPropertyChanged(nameof(IsTypeFiltered));
        OnPropertyChanged(nameof(IsRetentionsFiltered));
        OnPropertyChanged(nameof(IsFeaturesFiltered));
        OnPropertyChanged(nameof(IsMembershipsFiltered));
        OnPropertyChanged(nameof(IsActiveFiltered));

        var filtered = _allEntitlements.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(e =>
                (e.Name != null && e.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) ||
                (e.TitleId != null && e.TitleId.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) ||
                (e.EntitlementId.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) ||
                (e.ProductId != null && e.ProductId.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            );
        }

        var selectedOwners = AvailableOwners.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedOwners.Count > 0)
        {
            filtered = filtered.Where(e => selectedOwners.Contains(e.OwnerOnlineId));
        }

        var selectedPlatforms = AvailablePlatforms.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedPlatforms.Count > 0)
        {
            filtered = filtered.Where(e => selectedPlatforms.Contains(e.PlatformDisplayString));
        }

        var selectedTypes = AvailableTypes.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedTypes.Count > 0)
        {
            filtered = filtered.Where(e => selectedTypes.Contains(e.TypeDisplayString));
        }

        var selectedRetentions = AvailableRetentions.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedRetentions.Count > 0)
        {
            filtered = filtered.Where(e => selectedRetentions.Contains(e.RetentionPolicyDisplayString));
        }

        var selectedFeatures = AvailableFeatures.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedFeatures.Count > 0)
        {
            filtered = filtered.Where(e => selectedFeatures.Contains(e.FeatureTypeDisplayString));
        }

        var selectedMemberships = AvailableMemberships.Where(x => x.IsSelected).Select(x => x.Value as string).ToList();
        if (selectedMemberships.Count > 0)
        {
            filtered = filtered.Where(e => selectedMemberships.Contains(e.MembershipDisplayString));
        }

        var selectedIsActive = AvailableIsActive.Where(x => x.IsSelected).Select(x => (bool)x.Value!).ToList();
        if (selectedIsActive.Count is > 0 and < 2)
        {
            var isActiveValue = selectedIsActive[0];
            filtered = filtered.Where(e => e.IsActive == isActiveValue);
        }

        var sorted = filtered.OrderBy(e => e.Name ?? string.Empty).ToList();

        FilteredEntitlements.Clear();
        foreach (Entitlement ent in sorted)
        {
            FilteredEntitlements.Add(ent);
        }
    }
}