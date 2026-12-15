using System.Reflection;
using Core.Configuration;
using Microsoft.Extensions.Configuration;

namespace Cli.Configuration;

/// <summary>Результат збирання конфігурації: усе, що потрібно Composition Root.</summary>
public sealed record AppSettings(
    IConfigurationRoot Config,
    AppOptions Options,
    StorageOptions Storage,
    string EnvironmentName,
    bool EnvironmentFileFound,
    string BaseDirectory,
    string DataFile,
    string? DataPathOverride,
    string? ApiKey)
{
    /// <summary>Сам секрет ніколи не друкується — лише факт наявності й довжина.</summary>
    public string ApiKeyStatus =>
        string.IsNullOrEmpty(ApiKey) ? "ApiKey: не заданий" : $"ApiKey: присутній, довжина {ApiKey.Length}";
}

public sealed class ConfigurationValidationException(IReadOnlyList<string> errors)
    : Exception("Некоректні налаштування: " + string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

public static class AppConfig
{
    public const string EnvironmentVariable = "CROSSAPP_ENVIRONMENT";
    public const string Prefix = "CROSSAPP_";
    public const string DataPathVariable = "CROSSAPP_DATA_PATH";
    public const string ApiKeyKey = "Integration:ApiKey";
    public const string Development = "Development";

    /// <summary>
    /// appsettings.json → appsettings.{Environment}.json → user-secrets (лише Development)
    /// → змінні CROSSAPP_* → аргументи --Ключ:Підключ=значення. Пізніше джерело перекриває раніше.
    /// Файли шукаються в AppContext.BaseDirectory, а не в поточному каталозі процесу.
    /// </summary>
    public static AppSettings Load(string[] args)
    {
        var envName = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrWhiteSpace(envName)) envName = Development;
        envName = envName.Trim();

        // у провайдер командного рядка — лише пари --Ключ=значення; прапорці (--file) і шляхи до файлів лишаються Cli
        string[] configArgs = Array.FindAll(args, a => a.StartsWith("--", StringComparison.Ordinal) && a.Contains('='));

        var builder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile($"appsettings.{envName}.json", optional: true, reloadOnChange: false);
        if (string.Equals(envName, Development, StringComparison.OrdinalIgnoreCase))
            builder.AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true);   // secrets.json поза репозиторієм
        var config = builder
            .AddEnvironmentVariables(prefix: Prefix)       // CROSSAPP_Storage__DataPath → Storage:DataPath
            .AddCommandLine(configArgs)                    // --Storage:DataPath=tmp
            .Build();

        var options = config.Get<AppOptions>() ?? new AppOptions();
        var errors = options.Validate();
        if (errors.Count > 0) throw new ConfigurationValidationException(errors);

        // проста змінна CROSSAPP_DATA_PATH перекриває розділ Storage (але не явний аргумент командного рядка)
        var legacy = Environment.GetEnvironmentVariable(DataPathVariable);
        bool cliDataPath = configArgs.Any(a => a.StartsWith("--Storage:DataPath=", StringComparison.OrdinalIgnoreCase));
        string? overridePath = !string.IsNullOrWhiteSpace(legacy) && !cliDataPath ? legacy.Trim() : null;

        var storage = new StorageOptions
        {
            DataPath = overridePath ?? options.Storage.DataPath,
            FileName = options.Storage.FileName,
            UseLocalAppData = options.Storage.UseLocalAppData
        };

        string baseDir = storage.UseLocalAppData
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrossApp")
            : AppContext.BaseDirectory;

        return new AppSettings(
            config, options, storage, envName,
            File.Exists(Path.Combine(AppContext.BaseDirectory, $"appsettings.{envName}.json")),
            baseDir,
            storage.ResolveFullPath(baseDir),
            overridePath,
            config[ApiKeyKey]);
    }

    /// <summary>Ключі, які друкує команда config, у порядку таблиці README.</summary>
    public static readonly string[] Keys =
    [
        "EnvironmentName",
        "Logging:MinimumLevel",
        "Storage:DataPath",
        "Storage:FileName",
        "Storage:UseLocalAppData",
        "Library:LoanDays",
        ApiKeyKey
    ];

    /// <summary>Яке джерело дало значення ключа: останній провайдер, що його містить.</summary>
    public static string SourceOf(IConfigurationRoot config, string key)
    {
        foreach (var provider in config.Providers.Reverse())
            if (provider.TryGet(key, out _))
                return Describe(provider);
        return "типове значення AppOptions";
    }

    private static string Describe(IConfigurationProvider provider) => provider switch
    {
        Microsoft.Extensions.Configuration.Json.JsonConfigurationProvider json =>
            json.Source.Path is { } p && p.EndsWith("secrets.json", StringComparison.OrdinalIgnoreCase)
                ? "user-secrets (secrets.json)"
                : json.Source.Path ?? "json",
        Microsoft.Extensions.Configuration.EnvironmentVariables.EnvironmentVariablesConfigurationProvider => $"змінна середовища {Prefix}…",
        Microsoft.Extensions.Configuration.CommandLine.CommandLineConfigurationProvider => "командний рядок",
        _ => provider.GetType().Name
    };
}
