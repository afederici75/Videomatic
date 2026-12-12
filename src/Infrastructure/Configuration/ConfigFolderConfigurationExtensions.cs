using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace Videomatic.Infrastructure.Configuration;

public static class ConfigFolderConfigurationExtensions
{
    /// <summary>
    /// Reads the Install's settings file beneath every other source, so that environment variables
    /// and the command line override it.
    /// </summary>
    public static ConfigFolder AddConfigFolder(this ConfigurationManager configuration)
    {
        var folder = ConfigFolder.Open(configuration[ConfigFolder.PathSetting]);
        var settings = new JsonConfigurationSource
        {
            Path = Path.Combine(folder.Path, ConfigFolder.SettingsFileName),
        };
        settings.ResolveFileProvider();
        ((IConfigurationBuilder)configuration).Sources.Insert(0, settings);
        return folder;
    }
}
