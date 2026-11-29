using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentHistoryViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;
    private int _loadVersion;

    public ObservableCollection<Equipment> Items { get; } = new();
    public ObservableCollection<HistoryRow> Rows { get; } = new();

    [ObservableProperty]
    private Equipment? selectedItem;

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string emptyMessage = "Select an item to view its borrowing history.";

    public EquipmentHistoryViewModel(CampusApiClient api)
    {
        _api = api;
    }

    partial void OnSelectedItemChanged(Equipment? value) => _ = LoadHistoryAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        var result = await _api.GetEquipmentAsync();

        if (!result.Success)
        {
            SetStatus(LoadFailure(result.Message, Items.Count > 0), true);
            return;
        }

        var keptId = SelectedItem?.Id;
        SetStatus(null, false);

        Items.Clear();
        foreach (var entry in result.Value!)
            Items.Add(entry);

        SelectedItem = Items.FirstOrDefault(x => x.Id == keptId);

        if (keptId is not null && SelectedItem is null)
            SetStatus("The selected item no longer exists. Please select another item.", true);
    }

    private async Task LoadHistoryAsync()
    {
        var version = ++_loadVersion;

        Rows.Clear();
        SetStatus(null, false);

        var item = SelectedItem;
        if (item is null)
        {
            IsLoading = false;
            EmptyMessage = "Select an item to view its borrowing history.";
            return;
        }

        IsLoading = true;
        EmptyMessage = string.Empty;

        var result = await _api.GetEquipmentBorrowingsAsync(item.Id);

        if (version != _loadVersion)
            return;

        IsLoading = false;

        if (!result.Success)
        {
            SetStatus(result.Message, true);
            return;
        }

        foreach (var borrowing in result.Value!)
            Rows.Add(HistoryRow.From(borrowing));

        EmptyMessage = Rows.Count == 0 ? $"{item.Name} has no borrowing history." : string.Empty;
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
