using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CustomerBot.Chat;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace CustomerBot.Web.Chat;

public sealed class FileSystemChatAttachmentStorage : IChatAttachmentStorage
{
    private readonly string _root;

    public FileSystemChatAttachmentStorage(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["ChatAttachments:RootPath"];
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "ChatAttachments")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath));
    }

    private static string ValidateKey(string storageKey)
    {
        if (!Guid.TryParseExact(storageKey, "N", out var id))
            throw new ArgumentException("Invalid attachment storage key.", nameof(storageKey));
        return id.ToString("N");
    }

    private string TempDirectory(string key) => Path.Combine(_root, "temp", key);
    private string FinalPath(string key) => Path.Combine(_root, "files", key + ".bin");

    public async Task WriteChunkAsync(string storageKey, int chunkIndex, byte[] content)
    {
        var key = ValidateKey(storageKey);
        if (chunkIndex < 0 || content == null || content.Length == 0)
            throw new ArgumentException("Invalid attachment chunk.");

        var directory = TempDirectory(key);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, chunkIndex.ToString("D8") + ".part");
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None,
            81920, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content);
        await stream.FlushAsync();
    }

    public async Task<(long Length, string Sha256)> CompleteAsync(string storageKey, int totalChunks)
    {
        var key = ValidateKey(storageKey);
        if (totalChunks <= 0 || totalChunks > 100000)
            throw new ArgumentOutOfRangeException(nameof(totalChunks));

        var tempDirectory = TempDirectory(key);
        var finalPath = FinalPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

        // Completion is idempotent. If the file was assembled successfully but the
        // database transaction failed afterwards, a retry must reuse the final file.
        if (File.Exists(finalPath))
        {
            await using var existing = new FileStream(finalPath, FileMode.Open, FileAccess.Read,
                FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var existingLength = existing.Length;
            var existingHash = Convert.ToHexString(await SHA256.HashDataAsync(existing)).ToLowerInvariant();
            return (existingLength, existingHash);
        }

        var temporaryFinal = finalPath + ".assembling";
        long length = 0;

        try
        {
            await using (var output = new FileStream(temporaryFinal, FileMode.Create, FileAccess.Write,
                FileShare.None, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                for (var index = 0; index < totalChunks; index++)
                {
                    var chunkPath = Path.Combine(tempDirectory, index.ToString("D8") + ".part");
                    if (!File.Exists(chunkPath))
                        throw new InvalidOperationException($"Attachment chunk {index} is missing.");

                    await using var input = new FileStream(chunkPath, FileMode.Open, FileAccess.Read,
                        FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await input.CopyToAsync(output);
                    length += input.Length;
                }
                await output.FlushAsync();
            }

            string hash;
            await using (var input = new FileStream(temporaryFinal, FileMode.Open, FileAccess.Read,
                FileShare.Read, 1024 * 1024, FileOptions.SequentialScan))
            {
                var digest = await SHA256.HashDataAsync(input);
                hash = Convert.ToHexString(digest).ToLowerInvariant();
            }

            File.Move(temporaryFinal, finalPath, true);
            if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, true);
            return (length, hash);
        }
        catch
        {
            if (File.Exists(temporaryFinal)) File.Delete(temporaryFinal);
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string storageKey)
    {
        var path = FinalPath(ValidateKey(storageKey));
        if (!File.Exists(path)) throw new FileNotFoundException("Attachment content was not found.");
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey)
    {
        var key = ValidateKey(storageKey);
        var finalPath = FinalPath(key);
        var tempDirectory = TempDirectory(key);
        if (File.Exists(finalPath)) File.Delete(finalPath);
        if (File.Exists(finalPath + ".assembling")) File.Delete(finalPath + ".assembling");
        if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, true);
        return Task.CompletedTask;
    }
}
