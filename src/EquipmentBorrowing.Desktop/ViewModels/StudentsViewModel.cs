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

public partial class StudentsViewModel : ViewModelBase
{
    private readonly CampusApiClient _api;
    private List<Student> _all = new();
    private bool _suppressFill;

    public ObservableCollection<Student> Students { get; } = new();

    [ObservableProperty]
    private Student? selectedStudent;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string studentNumber = string.Empty;

    [ObservableProperty]
    private string fullName = string.Empty;

    [ObservableProperty]
    private string contact = string.Empty;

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

    public event EventHandler? StudentsChanged;

    public StudentsViewModel(CampusApiClient api)
    {
        _api = api;
    }

    partial void OnSelectedStudentChanged(Student? value)
    {
        if (!_suppressFill && value is not null)
            FillForm(value);
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        var result = await _api.GetStudentsAsync();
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
        var result = await _api.CreateStudentAsync(StudentNumber, FullName, OptionalContact());
        await CompleteAsync(result, $"Registered student '{result.Value?.Name}'.");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (SelectedStudent is null)
        {
            SetStatus("Select a student from the list before saving changes.", true);
            return;
        }

        SetStatus(null, false);
        var result = await _api.UpdateStudentAsync(SelectedStudent.Id, StudentNumber, FullName, OptionalContact());
        await CompleteAsync(result, $"Updated student '{result.Value?.Name}'.");
    }

    [RelayCommand]
    private Task PermitAsync() => ChangeEligibilityAsync(true);

    [RelayCommand]
    private Task RestrictAsync() => ChangeEligibilityAsync(false);

    [RelayCommand]
    private void Clear()
    {
        SelectedStudent = null;
        StudentNumber = string.Empty;
        FullName = string.Empty;
        Contact = string.Empty;
        SetStatus(null, false);
    }

    private async Task ChangeEligibilityAsync(bool allowed)
    {
        if (SelectedStudent is null)
        {
            SetStatus("Select a student from the list first.", true);
            return;
        }

        var alreadySet = SelectedStudent.IsAllowedToBorrow == allowed;
        SetStatus(null, false);

        var result = await _api.SetEligibilityAsync(SelectedStudent.Id, allowed);

        var state = allowed ? "permitted to borrow" : "restricted from borrowing";
        var verb = alreadySet ? "is already" : "is now";
        await CompleteAsync(result, $"'{result.Value?.Name}' {verb} {state}.");
    }

    private async Task CompleteAsync(ApiResult<Student> result, string successMessage)
    {
        await LoadAsync();

        if (result.Success)
        {
            var match = Students.FirstOrDefault(s => s.Id == result.Value!.Id);
            SelectedStudent = match;
            if (match is not null)
                FillForm(match);

            SetStatus(successMessage, false);
        }
        else
        {
            SetStatus(ChangeFailure(result.Error, result.Message, LoadError is null), true);
        }

        if (ShouldRefreshOthers(result.Error))
            StudentsChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? OptionalContact() => string.IsNullOrWhiteSpace(Contact) ? null : Contact;

    private void ApplyFilter()
    {
        var selectedId = SelectedStudent?.Id;
        var term = SearchText.Trim();

        IEnumerable<Student> query = _all;
        if (term.Length > 0)
        {
            query = query.Where(s =>
                s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.StudentNumber.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.ToList();

        _suppressFill = true;
        try
        {
            Students.Clear();
            foreach (var student in list)
                Students.Add(student);

            SelectedStudent = selectedId is null ? null : Students.FirstOrDefault(s => s.Id == selectedId);
        }
        finally
        {
            _suppressFill = false;
        }

        EmptyMessage = Students.Count > 0
            ? string.Empty
            : _all.Count == 0 ? "No students are registered yet." : "No students match your search.";
    }

    private void FillForm(Student student)
    {
        StudentNumber = student.StudentNumber;
        FullName = student.Name;
        Contact = student.Contact ?? string.Empty;
    }

    private void SetStatus(string? message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }
}
