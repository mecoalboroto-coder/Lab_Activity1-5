using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;

    public ObservableCollection<Equipment> EquipmentItems { get; } = new();
    public ObservableCollection<Student> Students { get; } = new();

    [ObservableProperty]
    private Equipment? selectedEquipment;

    [ObservableProperty]
    private Student? selectedStudent;

    [ObservableProperty]
    private DateTimeOffset? expectedReturnDate = DateTimeOffset.Now.AddDays(7);

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string? loadError;

    public event EventHandler? BorrowingCompleted;

    public EquipmentViewModel(CampusApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        var equipment = await _api.GetEquipmentAsync();
        var students = await _api.GetStudentsAsync();
        IsLoading = false;

        if (!equipment.Success || !students.Success)
        {
            var message = equipment.Success ? students.Message : equipment.Message;
            LoadError = LoadFailure(message, EquipmentItems.Count > 0);
            return;
        }

        LoadError = null;

        var keptEquipmentId = SelectedEquipment?.Id;
        var keptStudentId = SelectedStudent?.Id;

        EquipmentItems.Clear();
        foreach (var item in equipment.Value!)
            EquipmentItems.Add(item);

        Students.Clear();
        foreach (var student in students.Value!)
            Students.Add(student);

        SelectedEquipment = EquipmentItems.FirstOrDefault(e => e.Id == keptEquipmentId);
        SelectedStudent = Students.FirstOrDefault(s => s.Id == keptStudentId);
    }

    [RelayCommand]
    private async Task BorrowAsync()
    {
        var student = SelectedStudent;
        var item = SelectedEquipment;

        if (student is null)
        {
            SetStatus("Please select a student.", isError: true);
            return;
        }

        if (item is null)
        {
            SetStatus("Please select a piece of equipment.", isError: true);
            return;
        }

        if (ExpectedReturnDate is null)
        {
            SetStatus("Please choose an expected return date.", isError: true);
            return;
        }

        // The server decides today's date and validates the return date.
        var returnDate = DateOnly.FromDateTime(ExpectedReturnDate.Value.DateTime);
        SetStatus(null, isError: false);

        var result = await _api.BorrowAsync(student.Id, item.Id, returnDate);

        await LoadAsync();

        if (result.Success)
        {
            SelectedEquipment = null;
            SetStatus($"Borrowed '{item.Name}' for {student.Name}.", isError: false);
        }
        else
        {
            SetStatus(ChangeFailure(result.Error, result.Message, LoadError is null), isError: true);
        }

        if (ShouldRefreshOthers(result.Error))
            BorrowingCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
