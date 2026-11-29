using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class StudentHistoryViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;
    private int _loadVersion;

    public ObservableCollection<Student> Students { get; } = new();
    public ObservableCollection<HistoryRow> Rows { get; } = new();

    [ObservableProperty]
    private Student? selectedStudent;

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string emptyMessage = "Select a student to view their borrowing history.";

    public StudentHistoryViewModel(CampusApiClient api)
    {
        _api = api;
    }

    partial void OnSelectedStudentChanged(Student? value) => _ = LoadHistoryAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        var result = await _api.GetStudentsAsync();

        if (!result.Success)
        {
            SetStatus(LoadFailure(result.Message, Students.Count > 0), true);
            return;
        }

        var keptId = SelectedStudent?.Id;
        SetStatus(null, false);

        Students.Clear();
        foreach (var entry in result.Value!)
            Students.Add(entry);

        SelectedStudent = Students.FirstOrDefault(x => x.Id == keptId);

        if (keptId is not null && SelectedStudent is null)
            SetStatus("The selected student no longer exists. Please select another student.", true);
    }

    private async Task LoadHistoryAsync()
    {
        var version = ++_loadVersion;

        Rows.Clear();
        SetStatus(null, false);

        var student = SelectedStudent;
        if (student is null)
        {
            IsLoading = false;
            EmptyMessage = "Select a student to view their borrowing history.";
            return;
        }

        IsLoading = true;
        EmptyMessage = string.Empty;

        var result = await _api.GetStudentBorrowingsAsync(student.Id);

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

        EmptyMessage = Rows.Count == 0 ? $"{student.Name} has no borrowing history." : string.Empty;
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
