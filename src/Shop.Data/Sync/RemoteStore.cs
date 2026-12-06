namespace Shop.Data.Sync;

/// <summary>A file in the shop's hidden Google Drive folder.</summary>
public sealed record RemoteFile(string Id, string Name, DateTime CreatedUtc, long Size);

/// <summary>
/// Where the shop's change files live. On devices this is Google Drive's hidden app folder
/// (<see cref="DriveStore"/>); the automatic test uses a folder in memory.
/// </summary>
public interface IRemoteStore
{
    /// <summary>Files created after the given time (all files when null), or only the file(s) with an exact name.</summary>
    Task<IReadOnlyList<RemoteFile>> ListAsync(DateTime? createdAfterUtc = null, string? exactName = null, CancellationToken ct = default);
    Task<RemoteFile> CreateAsync(string name, byte[] content, CancellationToken ct = default);
    Task UpdateAsync(string id, byte[] content, CancellationToken ct = default);
    Task<byte[]> DownloadAsync(string id, CancellationToken ct = default);
    /// <summary>Deletes a file; a file that is already gone is not an error.</summary>
    Task DeleteAsync(string id, CancellationToken ct = default);
}

/// <summary>The Google sign-in is missing or no longer accepted: the user must sign in again.</summary>
public class SyncSignInException(string message) : Exception(message);

/// <summary>Google Drive (or the internet) could not be reached or refused a request.</summary>
public class SyncRemoteException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The shop on Google Drive is not the one this device belongs to (deleted or replaced).</summary>
public class SyncShopChangedException(string message) : Exception(message);
