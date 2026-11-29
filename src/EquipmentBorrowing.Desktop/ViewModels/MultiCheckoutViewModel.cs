using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class MultiCheckoutViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;

    public ObservableCollection<Student> Students { get; } = new();
    public ObservableCollection<SelectableEquipment> Items { get; } = new();

    [ObservableProperty]
    private Student? selectedStudent;

    [ObservableProperty]
    private DateTimeOffset? expectedReturnDate = DateTimeOffset.Now.AddDays(7);

    [ObservableProperty]
    private int selectedCount;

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

    public event EventHandler? CheckoutCompleted;

    public MultiCheckoutViewModel(CampusApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        var students = await _api.GetStudentsAsync();
        var available = await _api.GetAvailableEquipmentAsync();
        IsLoading = false;

        if (!students.Success || !available.Success)
        {
            var message = students.Success ? available.Message : students.Message;
            LoadError = LoadFailure(message, Items.Count > 0);
            return;
        }

        LoadError = null;

        var keptStudentId = SelectedStudent?.Id;
        var keptItemIds = Items.Where(i => i.IsSelected).Select(i => i.Item.Id).ToHashSet();

        Students.Clear();
        foreach (var student in students.Value!)
            Students.Add(student);

        SelectedStudent = Students.FirstOrDefault(s => s.Id == keptStudentId);

        Items.Clear();
        foreach (var item in available.Value!)
        {
            Items.Add(new SelectableEquipment(item, UpdateCount)
            {
                IsSelected = keptItemIds.Contains(item.Id)
            });
        }

        UpdateCount();
        EmptyMessage = Items.Count == 0 ? "No equipment is currently available." : string.Empty;
    }

    [RelayCommand]
    private async Task CheckoutAsync()
    {
        if (SelectedStudent is null)
        {
            SetStatus("Please select a student.", true);
            return;
        }

        if (ExpectedReturnDate is null)
        {
            SetStatus("Please choose an expected return date.", true);
            return;
        }

        var ids = Items.Where(i => i.IsSelected).Select(i => i.Item.Id).ToList();
        var date = DateOnly.FromDateTime(ExpectedReturnDate.Value.DateTime);
        var studentName = SelectedStudent.Name;

        SetStatus(null, false);

        var result = await _api.CheckoutAsync(SelectedStudent.Id, ids, date);

        await LoadAsync();

        if (result.Success)
            SetStatus($"Checked out {result.Value!.Borrowings.Count} items for {studentName}.", false);
        else
            SetStatus(ChangeFailure(result.Error, result.Message, LoadError is null), true);

        if (ShouldRefreshOthers(result.Error))
            CheckoutCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateCount() => SelectedCount = Items.Count(i => i.IsSelected);

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
