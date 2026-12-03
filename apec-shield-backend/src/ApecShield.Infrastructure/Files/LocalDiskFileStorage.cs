using System.Globalization;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Files;

/// <summary>
/// Stores files under <c>FileStorage:RootPath/{yyyy}/{MM}/{guid}.{ext}</c>, outside the web root.
/// Every resolved path is checked to stay inside the root (no traversal).
/// </summary>
internal sealed class LocalDiskFileStorage : IFileStorage
{
    private readonly string _root;
    private readonly TimeProvider _time;

    public LocalDiskFileStorage(IOptions<FileStorageOptions> options, IHostEnvironment environment, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        _time = time;
        _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.RootPath));
        var webRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "wwwroot"));
        if (_root.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("FileStorage:RootPath must not be inside wwwroot.");
        }
    }

    public async Task<string> SaveAsync(ReadOnlyMemory<byte> content, string extension, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        var now = _time.GetUtcNow();
        var storedName = string.Create(CultureInfo.InvariantCulture,
            $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}.{extension.TrimStart('.').ToLowerInvariant()}");
        var path = Resolve(storedName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var temporary = path + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920,
                         FileOptions.Asynchronous))
        {
            await stream.WriteAsync(content, cancellationToken);
        }

        File.Move(temporary, path);
        return storedName;
    }

    public Stream OpenRead(string storedName) =>
        new FileStream(Resolve(storedName), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);

    public Task DeleteAsync(string storedName, CancellationToken cancellationToken)
    {
        File.Delete(Resolve(storedName));
        return Task.CompletedTask;
    }

    private string Resolve(string storedName)
    {
        var path = Path.GetFullPath(Path.Combine(_root, storedName));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Stored file name resolves outside the storage root.");
        }

        return path;
    }
}
