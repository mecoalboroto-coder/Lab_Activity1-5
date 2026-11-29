using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using EquipmentBorrowing.Desktop.Http;
using EquipmentBorrowing.Desktop.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace EquipmentBorrowing.Desktop;

public partial class App : Avalonia.Application
{
    private const string DefaultApiUrl = "http://localhost:5171";

    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        ConfigureServices(services, ResolveApiBaseAddress());
        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindowViewModel = Services.GetRequiredService<MainWindowViewModel>();
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainWindowViewModel
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static Uri ResolveApiBaseAddress()
    {
        var url = Environment.GetEnvironmentVariable("EQUIPMENT_BORROWING_API_URL");
        if (string.IsNullOrWhiteSpace(url))
            url = DefaultApiUrl;

        return new Uri(url.TrimEnd('/') + "/api/v1/");
    }

    private static void ConfigureServices(IServiceCollection services, Uri apiBaseAddress)
    {
        services.AddSingleton(new HttpClient
        {
            BaseAddress = apiBaseAddress,
            Timeout = TimeSpan.FromSeconds(15)
        });
        services.AddSingleton<CampusApiClient>();

        services.AddTransient<EquipmentViewModel>();
        services.AddTransient<BorrowingsViewModel>();
        services.AddTransient<StudentsViewModel>();
        services.AddTransient<EquipmentManagementViewModel>();
        services.AddTransient<MultiCheckoutViewModel>();
        services.AddTransient<StudentHistoryViewModel>();
        services.AddTransient<EquipmentHistoryViewModel>();
        services.AddTransient<BorrowingSearchViewModel>();
        services.AddSingleton<MainWindowViewModel>();
    }
}
