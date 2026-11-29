using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class BorrowingsViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;

    public ObservableCollection<BorrowingDisplayItem> ActiveBorrowings { get; } = new();

    [ObservableProperty]
    private BorrowingDisplayItem? selectedBorrowing;

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string? loadError;

    public event EventHandler? ReturnCompleted;

    public BorrowingsViewModel(CampusApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        var result = await _api.GetActiveBorrowingsAsync();
        IsLoading = false;

        if (!result.Success)
        {
            LoadError = LoadFailure(result.Message, ActiveBorrowings.Count > 0);
            return;
        }

        LoadError = null;
        var keptId = SelectedBorrowing?.BorrowingId;

        ActiveBorrowings.Clear();
        foreach (var borrowing in result.Value!)
        {
            ActiveBorrowings.Add(new BorrowingDisplayItem
            {
                BorrowingId = borrowing.Id,
                StudentName = borrowing.StudentName ?? $"Student {borrowing.StudentId}",
                EquipmentName = borrowing.EquipmentName ?? $"Equipment {borrowing.EquipmentId}",
                DateBorrowed = borrowing.BorrowedDate,
                ExpectedReturnDate = borrowing.ExpectedReturnDate
            });
        }

        SelectedBorrowing = ActiveBorrowings.FirstOrDefault(b => b.BorrowingId == keptId);
    }

    [RelayCommand]
    private async Task ReturnAsync()
    {
        var selected = SelectedBorrowing;
        if (selected is null)
        {
            SetStatus("Please select a borrowing to return.", isError: true);
            return;
        }

        SetStatus(null, isError: false);

        var result = await _api.ReturnAsync(selected.BorrowingId);

        await LoadAsync();

        if (result.Success)
        {
            SelectedBorrowing = null;
            SetStatus($"Returned '{selected.EquipmentName}'.", isError: false);
        }
        else
        {
            SetStatus(ChangeFailure(result.Error, result.Message, LoadError is null), isError: true);
        }

        if (ShouldRefreshOthers(result.Error))
            ReturnCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
