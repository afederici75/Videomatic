using System.Text.Json;

namespace Videomatic.Cli.Login;

/// <summary>Remembers the sign-in on this machine, so it is asked for once.</summary>
public sealed class SignInStore(string path)
{
    private const string ApplicationFolderName = "videomatic";
    private const string FileName = "cli.json";
    private const string TemporarySuffix = ".tmp";
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly string _path = path ?? throw new ArgumentNullException(nameof(path));

    public static SignInStore Default() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        ApplicationFolderName,
        FileName));

    /// <summary>The remembered sign-in, or a failure telling the person how to make one.</summary>
    public async Task<SignIn> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            throw new CommandFailedException(Messages.NotSignedIn);
        }

        try
        {
            await using var stream = File.OpenRead(_path);
            var signIn = await JsonSerializer.DeserializeAsync<SignIn>(
                stream, JsonSerializerOptions.Web, cancellationToken);
            return signIn is { Address: not null, Token: not null }
                ? signIn
                : throw new CommandFailedException(Messages.NotSignedIn);
        }
        catch (JsonException)
        {
            throw new CommandFailedException(Messages.NotSignedIn);
        }
    }

    public async Task SaveAsync(SignIn signIn, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + TemporarySuffix;
        File.Delete(temporary);

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnerOnly;
        }

        await using (var stream = new FileStream(temporary, options))
        {
            await JsonSerializer.SerializeAsync(stream, signIn, JsonSerializerOptions.Web, cancellationToken);
        }

        File.Move(temporary, _path, overwrite: true);
    }
}
