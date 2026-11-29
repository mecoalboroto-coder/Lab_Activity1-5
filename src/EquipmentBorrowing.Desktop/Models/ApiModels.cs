using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace EquipmentBorrowing.Desktop.Models;

// Client copies of the published API contract. The desktop does not use server domain or database types.
public sealed class Student
{
    public int Id { get; init; }
    public string StudentNumber { get; init; } = string.Empty;

    [JsonPropertyName("fullName")]
    public string Name { get; init; } = string.Empty;

    public string? Contact { get; init; }

    [JsonPropertyName("isEligible")]
    public bool IsAllowedToBorrow { get; init; }
}

public sealed class Equipment
{
    public int Id { get; init; }

    [JsonPropertyName("equipmentCode")]
    public string Identifier { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public bool IsAvailable { get; init; }
}

public sealed class Borrowing
{
    public int Id { get; init; }
    public int StudentId { get; init; }
    public int EquipmentId { get; init; }
    public DateOnly BorrowedDate { get; init; }
    public DateOnly ExpectedReturnDate { get; init; }
    public DateOnly? ReturnedDate { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? StudentNumber { get; init; }
    public string? StudentName { get; init; }
    public string? EquipmentCode { get; init; }
    public string? EquipmentName { get; init; }
}

public sealed class CheckoutResponse
{
    public List<Borrowing> Borrowings { get; init; } = new();
}
