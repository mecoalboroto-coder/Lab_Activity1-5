using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentManagementViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;
    private List<Equipment> _all = new();
    private bool _suppressFill;

    public ObservableCollection<Equipment> Items { get; } = new();

    [ObservableProperty]
    private Equipment? selectedItem;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string identifier = string.Empty;

    [ObservableProperty]
    private string itemName = string.Empty;

    [ObservableProperty]
    private string description = string.Empty;

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string emptyMessage = string.Empty;

    [ObservableProperty]
    private string? loadError;

    public event EventHandler? EquipmentChanged;

    public EquipmentManagementViewModel(CampusApiClient api)
    {
        _api = api;
    }

    partial void OnSelectedItemChanged(Equipment? value)
    {
        if (!_suppressFill && value is not null)
            FillForm(value);
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        var result = await _api.GetEquipmentAsync();
        IsLoading = false;

        if (!result.Success)
        {
            LoadError = LoadFailure(result.Message, _all.Count > 0);
            return;
        }

        LoadError = null;
        _all = result.Value!;
        ApplyFilter();
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        SetStatus(null, false);
        var result = await _api.CreateEquipmentAsync(Identifier, ItemName, OptionalDescription());
        await CompleteAsync(result, $"Registered equipment '{result.Value?.Name}' as available.");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (SelectedItem is null)
        {
            SetStatus("Select an item from the list before saving changes.", true);
            return;
        }

        SetStatus(null, false);
        var result = await _api.UpdateEquipmentAsync(SelectedItem.Id, Identifier, ItemName, OptionalDescription());
        await CompleteAsync(result, $"Updated equipment '{result.Value?.Name}'.");
    }

    [RelayCommand]
    private void Clear()
    {
        SelectedItem = null;
        Identifier = string.Empty;
        ItemName = string.Empty;
        Description = string.Empty;
        SetStatus(null, false);
    }

    private async Task CompleteAsync(ApiResult<Equipment> result, string successMessage)
    {
        await LoadAsync();

        if (result.Success)
        {
            var match = Items.FirstOrDefault(e => e.Id == result.Value!.Id);
            SelectedItem = match;
            if (match is not null)
                FillForm(match);

            SetStatus(successMessage, false);
        }
        else
        {
            SetStatus(ChangeFailure(result.Error, result.Message, LoadError is null), true);
        }

        if (ShouldRefreshOthers(result.Error))
            EquipmentChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? OptionalDescription() => string.IsNullOrWhiteSpace(Description) ? null : Description;

    private void ApplyFilter()
    {
        var selectedId = SelectedItem?.Id;
        var term = SearchText.Trim();

        IEnumerable<Equipment> query = _all;
        if (term.Length > 0)
        {
            query = query.Where(e =>
                e.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || e.Identifier.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.ToList();

        _suppressFill = true;
        try
        {
            Items.Clear();
            foreach (var item in list)
                Items.Add(item);

            SelectedItem = selectedId is null ? null : Items.FirstOrDefault(e => e.Id == selectedId);
        }
        finally
        {
            _suppressFill = false;
        }

        EmptyMessage = Items.Count > 0
            ? string.Empty
            : _all.Count == 0 ? "No equipment is registered yet." : "No equipment matches your search.";
    }

    private void FillForm(Equipment item)
    {
        Identifier = item.Identifier;
        ItemName = item.Name;
        Description = item.Description ?? string.Empty;
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
