using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

public static class TestEnvironment
{
    public const string VariableName = "LAB6_TEST_DB";
    public const string RequiredDatabase = "equipment_borrowing_test";
    public const string FixedDate = "2026-11-10"; // D

    public static string ConnectionString
    {
        get
        {
            var value = Environment.GetEnvironmentVariable(VariableName);
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Set the {VariableName} environment variable (see README).");
            var db = new NpgsqlConnectionStringBuilder(value).Database;
            if (db != RequiredDatabase)
                throw new InvalidOperationException($"Refusing to run: database must be '{RequiredDatabase}', not '{db}'.");
            return value;
        }
    }
}
