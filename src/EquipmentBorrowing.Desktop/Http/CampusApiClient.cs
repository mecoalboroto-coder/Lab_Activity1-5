using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using EquipmentBorrowing.Desktop.Models;

namespace EquipmentBorrowing.Desktop.Http;

// The only way the desktop reads or changes application data.
// Requests are never retried automatically.
public sealed class CampusApiClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly string _server;

    public CampusApiClient(HttpClient http)
    {
        _http = http;
        _server = http.BaseAddress!.GetLeftPart(UriPartial.Authority);
    }

    public Task<ApiResult<List<Student>>> GetStudentsAsync() =>
        SendAsync<List<Student>>(HttpMethod.Get, "students");

    public Task<ApiResult<Student>> CreateStudentAsync(string studentNumber, string fullName, string? contact) =>
        SendAsync<Student>(HttpMethod.Post, "students", new { studentNumber, fullName, contact });

    public Task<ApiResult<Student>> UpdateStudentAsync(int id, string studentNumber, string fullName, string? contact) =>
        SendAsync<Student>(HttpMethod.Put, $"students/{id}", new { studentNumber, fullName, contact });

    public Task<ApiResult<Student>> SetEligibilityAsync(int id, bool isEligible) =>
        SendAsync<Student>(HttpMethod.Patch, $"students/{id}/eligibility", new { isEligible });

    public Task<ApiResult<List<Equipment>>> GetEquipmentAsync() =>
        SendAsync<List<Equipment>>(HttpMethod.Get, "equipment");

    public Task<ApiResult<List<Equipment>>> GetAvailableEquipmentAsync() =>
        SendAsync<List<Equipment>>(HttpMethod.Get, "equipment?available=true");

    public Task<ApiResult<Equipment>> CreateEquipmentAsync(string equipmentCode, string name, string? description) =>
        SendAsync<Equipment>(HttpMethod.Post, "equipment", new { equipmentCode, name, description });

    public Task<ApiResult<Equipment>> UpdateEquipmentAsync(int id, string equipmentCode, string name, string? description) =>
        SendAsync<Equipment>(HttpMethod.Put, $"equipment/{id}", new { equipmentCode, name, description });

    public Task<ApiResult<List<Borrowing>>> GetActiveBorrowingsAsync() =>
        SendAsync<List<Borrowing>>(HttpMethod.Get, "borrowings?status=Active");

    public Task<ApiResult<List<Borrowing>>> SearchBorrowingsAsync(string search, string status, string sort, string direction) =>
        SendAsync<List<Borrowing>>(
            HttpMethod.Get,
            $"borrowings?search={Uri.EscapeDataString(search)}&status={status}&sort={sort}&direction={direction}");

    public Task<ApiResult<List<Borrowing>>> GetStudentBorrowingsAsync(int studentId) =>
        SendAsync<List<Borrowing>>(HttpMethod.Get, $"students/{studentId}/borrowings");

    public Task<ApiResult<List<Borrowing>>> GetEquipmentBorrowingsAsync(int equipmentId) =>
        SendAsync<List<Borrowing>>(HttpMethod.Get, $"equipment/{equipmentId}/borrowings");

    public Task<ApiResult<Borrowing>> BorrowAsync(int studentId, int equipmentId, DateOnly expectedReturnDate) =>
        SendAsync<Borrowing>(HttpMethod.Post, "borrowings", new { studentId, equipmentId, expectedReturnDate });

    public Task<ApiResult<CheckoutResponse>> CheckoutAsync(int studentId, IReadOnlyList<int> equipmentIds, DateOnly expectedReturnDate) =>
        SendAsync<CheckoutResponse>(HttpMethod.Post, "checkout-requests", new { studentId, equipmentIds, expectedReturnDate });

    public Task<ApiResult<Borrowing>> ReturnAsync(int borrowingId) =>
        SendAsync<Borrowing>(HttpMethod.Post, $"borrowings/{borrowingId}/return", new { });

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body = null) where T : class
    {
        var changesData = method != HttpMethod.Get;

        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null)
                request.Content = JsonContent.Create(body, body.GetType(), options: Json);

            using var response = await _http.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();

            return response.IsSuccessStatusCode
                ? ReadSuccess<T>(text, changesData)
                : ReadError<T>((int)response.StatusCode, text, changesData);
        }
        catch (HttpRequestException ex) when (
            ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            // The connection was never made, so the request did not reach the server.
            var message = $"Cannot reach the API at {_server}. No HTTP response was received. Check that the API is running, then try again.";
            if (changesData)
                message += " Nothing was changed.";

            return Fail<T>(ApiErrorKind.Unreachable, message);
        }
        catch (HttpRequestException)
        {
            return NoResponse<T>(changesData);
        }
        catch (TaskCanceledException)
        {
            return NoResponse<T>(changesData);
        }
    }

    private ApiResult<T> NoResponse<T>(bool changesData) where T : class =>
        changesData
            ? Fail<T>(ApiErrorKind.OutcomeUnknown,
                "No response was received from the API, so the result is unknown. The request was not retried. Check the current records before trying again.")
            : Fail<T>(ApiErrorKind.Unreachable,
                $"No response was received from the API at {_server}. Press Refresh to try again.");

    private static ApiResult<T> ReadSuccess<T>(string text, bool changesData) where T : class
    {
        try
        {
            var value = JsonSerializer.Deserialize<T>(text, Json);
            if (value is not null)
                return new ApiResult<T>(value, ApiErrorKind.None, string.Empty);
        }
        catch (JsonException)
        {
        }

        return changesData
            ? Fail<T>(ApiErrorKind.OutcomeUnknown,
                "The API answered but the reply could not be read. Check the current records before trying again.")
            : Fail<T>(ApiErrorKind.ServerError, "The API answered but the reply could not be read.");
    }

    private static ApiResult<T> ReadError<T>(int status, string text, bool changesData) where T : class
    {
        ErrorBody? error = null;
        try
        {
            error = JsonSerializer.Deserialize<ErrorBody>(text, Json);
        }
        catch (JsonException)
        {
        }

        var message = error?.Message ?? "The request could not be completed.";

        if (status >= 500)
        {
            if (error?.Code == "outcome_unknown")
                return Fail<T>(ApiErrorKind.OutcomeUnknown, $"Server error (HTTP {status}). {message}");

            var advice = changesData ? " Check the current records before trying again." : string.Empty;
            return Fail<T>(ApiErrorKind.ServerError, $"Server error (HTTP {status}). {message}{advice}");
        }

        return status switch
        {
            404 => Fail<T>(ApiErrorKind.NotFound, message),
            409 => Fail<T>(ApiErrorKind.Conflict, message),
            _ => Fail<T>(ApiErrorKind.Invalid, message)
        };
    }

    private static ApiResult<T> Fail<T>(ApiErrorKind kind, string message) where T : class =>
        new(null, kind, message);

    private sealed record ErrorBody(string? Code, string? Message);
}
