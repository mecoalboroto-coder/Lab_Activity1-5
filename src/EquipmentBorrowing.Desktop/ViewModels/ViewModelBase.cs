using CommunityToolkit.Mvvm.ComponentModel;
using EquipmentBorrowing.Desktop.Http;

namespace EquipmentBorrowing.Desktop.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    // Adds a warning when old data is still on screen after a failed load.
    protected static string LoadFailure(string message, bool hasOldData) =>
        hasOldData ? message + " The data shown may be out of date." : message;

    // After a failed change, says that the list was reloaded only if the reload really worked.
    protected static string ChangeFailure(ApiErrorKind kind, string message, bool refreshed) =>
        refreshed && kind is ApiErrorKind.NotFound or ApiErrorKind.Conflict
            ? message + " The list has been refreshed."
            : message;

    // True when other screens should reload because server data differs or might differ.
    protected static bool ShouldRefreshOthers(ApiErrorKind kind) =>
        kind is not (ApiErrorKind.Invalid or ApiErrorKind.Unreachable);
}
