using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EquipmentBorrowing.IntegrationTests;

/// <summary>Starts the real API pipeline against the disposable PostgreSQL database.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public ApiFactory()
    {
        // Environment variables beat user secrets, so the API can never reach the working database.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", TestEnvironment.ConnectionString);
        Environment.SetEnvironmentVariable("EQUIPMENT_BORROWING_FIXED_DATE", TestEnvironment.FixedDate);
        Environment.SetEnvironmentVariable("EQUIPMENT_BORROWING_FAIL_BEFORE_COMMIT", null);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}
