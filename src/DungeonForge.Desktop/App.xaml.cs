using System.IO;
using System.Windows;
using DungeonForge.AI.Contracts;
using DungeonForge.AI.Http;
using DungeonForge.AI.Plugins;
using DungeonForge.Core;
using DungeonForge.Orchestration;
using DungeonForge.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DungeonForge.Desktop;

public partial class App : Application
{
    internal static string DatabasePath { get; } = Path.GetFullPath(
        Environment.GetEnvironmentVariable("DUNGEONFORGE_DB") is { Length: > 0 } path ? path :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DungeonForgeAI", "adventures.db"));

    private ServiceProvider? services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            IAiProviderFactory[] factories = [new HttpProviderFactory("ollama"), new HttpProviderFactory("compatible"),
                .. ApprovedPluginLoader.LoadConfigured()];
            services = new ServiceCollection()
                .AddSingleton<IAdventureStore>(_ => new SqliteAdventureStore(DatabasePath))
                .AddSingleton<IAiProviderRegistry>(_ => new ProviderRegistry(factories))
                .AddSingleton<IAiResourceManager, SequentialResourceManager>()
                .AddSingleton(container => new AdventureRunner(container.GetRequiredService<IAdventureStore>(),
                    container.GetRequiredService<IAiProviderRegistry>(), container.GetRequiredService<IAiResourceManager>(),
                    NullLogger<AdventureRunner>.Instance, Path.Combine(AppContext.BaseDirectory, "prompts")))
                .AddSingleton(container => new StudioViewModel(container.GetRequiredService<IAdventureStore>(),
                    container.GetRequiredService<IAiProviderRegistry>(), container.GetRequiredService<AdventureRunner>(),
                    factories.Select(factory => factory.Kind).ToArray()))
                .BuildServiceProvider();
            MainWindow = new MainWindow { DataContext = services.GetRequiredService<StudioViewModel>() };
            MainWindow.Show();
        }
        catch (Exception error)
        {
            MessageBox.Show($"DungeonForge could not start.\n\n{error.Message}", "DungeonForge AI", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        services?.Dispose();
        base.OnExit(e);
    }
}
