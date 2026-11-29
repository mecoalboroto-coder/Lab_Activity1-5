namespace EquipmentBorrowing.IntegrationTests;

// Independent copies of the Lab 5 contract shapes (so a renamed API field is caught, not hidden).
public sealed record ApiEquipment(int Id, string EquipmentCode, string Name, string? Description, bool IsAvailable);

public sealed record ApiStudent(int Id, string StudentNumber, string FullName, string? Contact, bool IsEligible);

public sealed record ApiBorrowing(
    int Id, int StudentId, int EquipmentId,
    DateOnly BorrowedDate, DateOnly ExpectedReturnDate, DateOnly? ReturnedDate, string Status,
    string? StudentNumber, string? StudentName, string? EquipmentCode, string? EquipmentName);
