using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U09 Search and ordering (UC-09; BR-17,19; API-14)
// Fixture borrowings: B1 ST-100/EQ-001 Active (11-01, due 11-09); B2 ST-100/EQ-003 Returned (11-02, due 11-12);
// B3 ST-300/EQ-004 Active (11-03, due 11-12); B4 ST-300/EQ-005 Active (11-03, due 11-12).
// B3/B4 tie on borrowed date; B2/B3/B4 tie on expected date -> tie-break must be ascending borrowing ID.
public class TC6_U09_SearchAndOrdering : ApiTestBase
{
    private async Task<(int B1, int B2, int B3, int B4)> IdsAsync()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var rows = await DbRead.BorrowingsAsync(); // fresh PostgreSQL read, independent of the API under test
        int IdFor(string code) => rows.Single(r => r.EquipmentId == equipment[code].Id).Id;
        return (IdFor("EQ-001"), IdFor("EQ-003"), IdFor("EQ-004"), IdFor("EQ-005"));
    }

    private static int[] Asc(params int[] ids) => ids.OrderBy(i => i).ToArray();

    private async Task<int[]> QueryIdsAsync(string query)
    {
        var response = await Client.GetAsync("/api/v1/borrowings" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadAsync<List<ApiBorrowing>>(response)).Select(b => b.Id).ToArray();
    }

    [Fact]
    public async Task Search_by_student_name_is_case_insensitive_and_partial()
    {
        var (b1, b2, b3, b4) = await IdsAsync();
        Assert.Equal(new[] { b1, b2 }, await QueryIdsAsync("?search=ada"));
        Assert.Equal(new[] { b1, b2 }, await QueryIdsAsync("?search=CRUZ"));
        Assert.Equal(Asc(b3, b4), await QueryIdsAsync("?search=ara"));
        Assert.Equal(Asc(b3, b4), await QueryIdsAsync("?search=LiM"));
    }

    [Fact]
    public async Task Search_by_student_number_is_case_insensitive_and_partial()
    {
        var (b1, b2, b3, b4) = await IdsAsync();
        Assert.Equal(Asc(b3, b4), await QueryIdsAsync("?search=st-300"));
        Assert.Equal(new[] { b1, b2 }, await QueryIdsAsync("?search=100"));
    }

    [Fact]
    public async Task Search_by_equipment_name_is_case_insensitive_and_partial()
    {
        var (b1, b2, _, b4) = await IdsAsync();
        Assert.Equal(new[] { b1 }, await QueryIdsAsync("?search=CAME"));
        Assert.Equal(new[] { b4 }, await QueryIdsAsync("?search=phone"));
        Assert.Equal(new[] { b2 }, await QueryIdsAsync("?search=pro"));
    }

    [Fact]
    public async Task Search_with_no_match_returns_200_and_an_empty_array()
    {
        await IdsAsync();
        Assert.Empty(await QueryIdsAsync("?search=zzz-no-such-thing"));
    }

    [Fact]
    public async Task Wildcard_characters_in_the_search_text_are_matched_literally()
    {
        await IdsAsync();
        Assert.Empty(await QueryIdsAsync("?search=" + Uri.EscapeDataString("%")));
        Assert.Empty(await QueryIdsAsync("?search=" + Uri.EscapeDataString("_")));
    }

    [Fact]
    public async Task Status_filters_return_the_correct_sets()
    {
        var (b1, b2, b3, b4) = await IdsAsync();
        Assert.Equal(new[] { b1 }.Concat(Asc(b3, b4)).ToArray(), await QueryIdsAsync("?status=Active"));
        Assert.Equal(new[] { b2 }, await QueryIdsAsync("?status=Returned"));
        Assert.Equal(new[] { b1, b2 }.Concat(Asc(b3, b4)).ToArray(), await QueryIdsAsync("?status=All"));
    }

    [Fact]
    public async Task Both_sort_fields_and_directions_are_ordered_with_an_ascending_ID_tiebreak()
    {
        var (b1, b2, b3, b4) = await IdsAsync();

        // borrowedDate: 11-01, 11-02, 11-03 (B3, B4 tied)
        Assert.Equal(new[] { b1, b2 }.Concat(Asc(b3, b4)).ToArray(), await QueryIdsAsync("?sort=borrowedDate&direction=asc"));
        Assert.Equal(Asc(b3, b4).Concat(new[] { b2, b1 }).ToArray(), await QueryIdsAsync("?sort=borrowedDate&direction=desc"));

        // expectedReturnDate: 11-09 (B1), then 11-12 (B2, B3, B4 tied)
        Assert.Equal(new[] { b1 }.Concat(Asc(b2, b3, b4)).ToArray(), await QueryIdsAsync("?sort=expectedReturnDate&direction=asc"));
        Assert.Equal(Asc(b2, b3, b4).Concat(new[] { b1 }).ToArray(), await QueryIdsAsync("?sort=expectedReturnDate&direction=desc"));
    }

    [Fact]
    public async Task Combined_criteria_apply_together()
    {
        var (b1, b2, b3, b4) = await IdsAsync();
        Assert.Equal(new[] { b1 }, await QueryIdsAsync("?search=ada&status=Active"));
        Assert.Equal(new[] { b2 }, await QueryIdsAsync("?search=ada&status=Returned"));
        Assert.Equal(Asc(b3, b4),
            await QueryIdsAsync("?search=cara&status=Active&sort=expectedReturnDate&direction=desc"));
        Assert.Empty(await QueryIdsAsync("?search=cara&status=Returned"));
    }

    [Fact]
    public async Task Reset_with_no_criteria_restores_the_full_default_ordered_list()
    {
        var (b1, b2, b3, b4) = await IdsAsync();
        Assert.Equal(new[] { b1, b2 }, await QueryIdsAsync("?search=ada"));
        Assert.Equal(new[] { b1, b2 }.Concat(Asc(b3, b4)).ToArray(), await QueryIdsAsync(""));          // default: All, borrowedDate asc
        Assert.Equal(new[] { b1, b2 }.Concat(Asc(b3, b4)).ToArray(), await QueryIdsAsync("?search="));  // cleared search box
    }

    [Fact]
    public async Task Searching_filtering_and_sorting_never_change_any_data()
    {
        await IdsAsync();
        var before = await Db.SnapshotAsync();

        await QueryIdsAsync("?search=ada&status=Active&sort=expectedReturnDate&direction=desc");
        await QueryIdsAsync("?status=Returned");
        await QueryIdsAsync("?search=zzz");
        await QueryIdsAsync("");

        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
