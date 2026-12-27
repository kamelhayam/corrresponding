using System.Security.Cryptography;

namespace Infrastructure.Services;

public sealed record DmsStoreResult(
    string Provider,
    string ExternalObjectId,
    string RelativeStoragePath,
    string Sha256Hex,
    long SizeBytes);

public interface IDocumentManagementConnector
{
    string ProviderName { get; }

    Task<DmsStoreResult> SaveAsync(
        Stream content,
        string fileName,
        string contentType,
        int correspondenceId,
        string subFolder,
        CancellationToken ct = default);

    Task<Stream?> OpenReadAsync(string relativeOrExternalId, CancellationToken ct = default);
    Task<bool> VerifySha256Async(string relativeOrExternalId, string expectedSha256Hex, CancellationToken ct = default);
    Task<bool> SetLegalHoldAsync(string externalObjectId, bool enabled, CancellationToken ct = default);
}

public sealed class LocalFileDmsConnector(string rootPath) : IDocumentManagementConnector
{
    private readonly string _rootFullPath = Path.GetFullPath(rootPath);

    public string ProviderName => "LocalFile";



    public async Task<DmsStoreResult> SaveAsync(
        Stream content,
        string fileName,
        string contentType,
        int correspondenceId,
        string subFolder,
        CancellationToken ct = default)
    {
        var safeSubFolder = string.IsNullOrWhiteSpace(subFolder) ? "Attachments" : subFolder.Trim();
        var targetDir = Path.Combine(_rootFullPath, safeSubFolder);
        Directory.CreateDirectory(targetDir);

        var ext = Path.GetExtension(fileName);
        var storedName = $"{correspondenceId}-{Guid.NewGuid():N}{ext}";
        var relativePath = Path.Combine(safeSubFolder, storedName);
        var fullPath = Path.Combine(_rootFullPath, relativePath);

        //await using var outStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        //await content.CopyToAsync(outStream, ct);
        //await outStream.FlushAsync(ct);

        //outStream.Position = 0;
        //var hashHex = Convert.ToHexString(await SHA256.HashDataAsync(outStream, ct));

        await using (var outStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            if (content.CanSeek)
                content.Position = 0;

            await content.CopyToAsync(outStream, ct);
            await outStream.FlushAsync(ct);
        }

        var fileInfo = new FileInfo(fullPath);
        await using var readStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hashHex = Convert.ToHexString(await SHA256.HashDataAsync(readStream, ct));

        return new DmsStoreResult(
            Provider: ProviderName,
            ExternalObjectId: relativePath.Replace('\\', '/'),
            RelativeStoragePath: relativePath,
            Sha256Hex: hashHex,
            SizeBytes: fileInfo.Length);





    }

    public Task<Stream?> OpenReadAsync(string relativeOrExternalId, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(relativeOrExternalId);
        if (fullPath is null || !File.Exists(fullPath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public async Task<bool> VerifySha256Async(string relativeOrExternalId, string expectedSha256Hex, CancellationToken ct = default)
    {
        await using var stream = await OpenReadAsync(relativeOrExternalId, ct);
        if (stream is null)
            return false;

        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
        return string.Equals(actual, expectedSha256Hex, StringComparison.OrdinalIgnoreCase);
    }

    public Task<bool> SetLegalHoldAsync(string externalObjectId, bool enabled, CancellationToken ct = default)
        => Task.FromResult(true);

    private string? ResolveSafePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;

        var candidate = Path.IsPathRooted(relativePath)
            ? Path.GetFullPath(relativePath)
            : Path.GetFullPath(Path.Combine(_rootFullPath, relativePath));

        return candidate.StartsWith(_rootFullPath, StringComparison.OrdinalIgnoreCase)
            ? candidate
            : null;
    }
}