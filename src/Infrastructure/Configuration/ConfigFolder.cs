using System.Buffers.Text;
using System.Security.Cryptography;

namespace Videomatic.Infrastructure.Configuration;

/// <summary>The folder holding an Install's settings and Access token, so both outlive an upgrade.</summary>
public sealed class ConfigFolder
{
    /// <summary>The setting, usually an environment variable, that moves the folder elsewhere.</summary>
    public const string PathSetting = "VIDEOMATIC_CONFIG";

    public const string SettingsFileName = "appsettings.json";

    public const string AccessTokenFileName = "access-token";

    private const string DefaultSettingsResource = "Videomatic.Infrastructure.Configuration.default-appsettings.json";
    private const string ApplicationFolderName = "videomatic";
    private const string InstallFolderName = "install";
    private const string TemporarySuffix = ".tmp";
    private const int AccessTokenBytes = 32;
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private ConfigFolder(string path) => Path = path;

    public string Path { get; }

    /// <summary>Opens the folder, creating it and its default settings on first start.</summary>
    public static ConfigFolder Open(string? configuredPath)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? System.IO.Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData,
                    Environment.SpecialFolderOption.DoNotVerify),
                ApplicationFolderName,
                InstallFolderName)
            : System.IO.Path.GetFullPath(configuredPath);
        Directory.CreateDirectory(path);

        var folder = new ConfigFolder(path);
        folder.CreateDefaultSettings();
        return folder;
    }

    /// <summary>Reads the Access token, first generating one if the file is not there.</summary>
    public AccessToken ReadOrCreateAccessToken()
    {
        var file = System.IO.Path.Combine(Path, AccessTokenFileName);
        if (!File.Exists(file) || string.IsNullOrWhiteSpace(File.ReadAllText(file)))
        {
            var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(AccessTokenBytes));
            Write(file, stream =>
            {
                using var writer = new StreamWriter(stream);
                writer.WriteLine(token);
            }, OwnerOnly);
        }

        return new AccessToken(File.ReadAllText(file).Trim());
    }

    private void CreateDefaultSettings()
    {
        var file = System.IO.Path.Combine(Path, SettingsFileName);
        if (File.Exists(file))
        {
            return;
        }

        Write(file, stream =>
        {
            using var defaults = typeof(ConfigFolder).Assembly.GetManifestResourceStream(DefaultSettingsResource)!;
            defaults.CopyTo(stream);
        });
    }

    // Written under a temporary name and then renamed, so a crash cannot leave half a file.
    private static void Write(string file, Action<Stream> write, UnixFileMode? mode = null)
    {
        var temporary = file + TemporarySuffix;
        File.Delete(temporary);

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (mode is not null && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = mode;
        }

        using (var stream = new FileStream(temporary, options))
        {
            write(stream);
        }

        File.Move(temporary, file, overwrite: true);
    }
}
