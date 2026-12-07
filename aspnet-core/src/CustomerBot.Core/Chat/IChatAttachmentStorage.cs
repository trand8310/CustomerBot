using System.IO;
using System.Threading.Tasks;

namespace CustomerBot.Chat;

public interface IChatAttachmentStorage
{
    Task WriteChunkAsync(string storageKey, int chunkIndex, byte[] content);
    Task<(long Length, string Sha256)> CompleteAsync(string storageKey, int totalChunks);
    Task<Stream> OpenReadAsync(string storageKey);
    Task DeleteAsync(string storageKey);
}
