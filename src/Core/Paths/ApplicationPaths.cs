// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Primitives;
using Core.Results;
namespace Core.Paths;

public sealed class ApplicationPaths
{
    private ApplicationPaths(
        string configDirectory,
        string stateDirectory,
        string dataDirectory,
        string cacheDirectory)
    {
        ConfigDirectory = configDirectory;
        StateDirectory = stateDirectory;
        DataDirectory = dataDirectory;
        CacheDirectory = cacheDirectory;
    }

    public string ConfigDirectory { get; }

    public string StateDirectory { get; }

    public string DataDirectory { get; }

    public string CacheDirectory { get; }

    public static Result<ApplicationPaths> Create(
        PathSet directories,
        string vendor,
        string application)
    {
        ArgumentNullException.ThrowIfNull(directories);

        if (ValidateComponent(vendor) is { } vendorError)
        {
            return Result<ApplicationPaths>.Failure(vendorError);
        }

        if (ValidateComponent(application) is { } applicationError)
        {
            return Result<ApplicationPaths>.Failure(applicationError);
        }

        return Result<ApplicationPaths>.Success(new ApplicationPaths(
            Path.Combine(directories.ConfigHome, vendor, application),
            Path.Combine(directories.StateHome, vendor, application),
            Path.Combine(directories.DataHome, vendor, application),
            Path.Combine(directories.CacheHome, vendor, application)));
    }

    public string ConfigFile(string name) => Combine(ConfigDirectory, name);

    public string StateFile(string name) => Combine(StateDirectory, name);

    public const string ApplicationLogName = "application.log";

    public const string OperationJournalName = "operations.log";

    public const string CrashLogName = "crash.log";

    public string ApplicationLogFile => StateFile(ApplicationLogName);

    public string OperationJournalFile => StateFile(OperationJournalName);

    public string CrashLogFile => StateFile(CrashLogName);

    public string DataFile(string name) => Combine(DataDirectory, name);

    public string CacheFile(string name) => Combine(CacheDirectory, name);

    private static string Combine(string directory, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var validated = PathComponent.Validate(name);
        if (validated.TryGetError(out var error))
        {
            throw new ArgumentException(error.Message, nameof(name));
        }

        return Path.Combine(directory, validated.Value);
    }

    private static CoreError? ValidateComponent(string value)
    {
        var validated = PathComponent.Validate(value);

        return validated.TryGetError(out var error) ? error : null;
    }
}
