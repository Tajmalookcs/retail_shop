using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shop.Data.Sync;

/// <summary>One changed record: its type, id (or setting key), Upsert/Delete and the record itself as JSON.</summary>
public sealed class Change
{
    public string T { get; set; } = "";
    public string Id { get; set; } = "";
    public string Op { get; set; } = "Upsert";
    public JsonElement P { get; set; }

    /// <summary>When the record was last changed (taken from the record).</summary>
    public DateTime UpdatedAt() =>
        P.ValueKind == JsonValueKind.Object && P.TryGetProperty("UpdatedAt", out var u) && u.TryGetDateTime(out var d) ? d : DateTime.MinValue;
}

/// <summary>A change file (c_…) or a full copy of the shop (snapshot_…): gzip-compressed JSON.</summary>
public sealed class ChangeSet
{
    public int V { get; set; } = 1;
    public string Device { get; set; } = "";
    public string ShopId { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public List<Change> Changes { get; set; } = new();
}

/// <summary>shop.json: which shop the Drive folder holds and where its latest full copy is.</summary>
public sealed class ShopInfo
{
    public string ShopId { get; set; } = "";
    public string ShopName { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public string CreatedByDevice { get; set; } = "";
    public string SnapshotFileId { get; set; } = "";
    public DateTime SnapshotUtc { get; set; }
    /// <summary>The snapshot before the latest one (kept as a spare; deleted when the next one is made).</summary>
    public string PreviousSnapshotFileId { get; set; } = "";
}

/// <summary>One device of the shop (devices.json).</summary>
public sealed class SyncDevice
{
    public string DeviceId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "";
    /// <summary>Invoice prefix of this device (C1, A1…).</summary>
    public string Prefix { get; set; } = "";
    public DateTime LastSeenUtc { get; set; }
}

public static class SyncFiles
{
    public const string ShopFile = "shop.json";
    public const string DevicesFile = "devices.json";
    public const string ChangePrefix = "c_";
    public const string SnapshotPrefix = "snapshot_";

    public static readonly JsonSerializerOptions Json = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    public static string ChangeFileName(string deviceId, DateTime utc, long lastOutboxId) =>
        $"{ChangePrefix}{deviceId}_{utc:yyyyMMddHHmmssfff}_{lastOutboxId}.json.gz";

    public static string SnapshotFileName(string deviceId, DateTime utc) =>
        $"{SnapshotPrefix}{deviceId}_{utc:yyyyMMddHHmmss}.json.gz";

    public static bool IsChangeFile(string name) => name.StartsWith(ChangePrefix, StringComparison.Ordinal);

    public static bool IsFromDevice(string name, string deviceId) =>
        name.StartsWith($"{ChangePrefix}{deviceId}_", StringComparison.Ordinal);

    public static byte[] Pack(ChangeSet set)
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            JsonSerializer.Serialize(gz, set, Json);
        return ms.ToArray();
    }

    public static ChangeSet Unpack(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var gz = new GZipStream(ms, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<ChangeSet>(gz, Json) ?? new ChangeSet();
    }

    public static byte[] ToJson<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Json);

    public static T? FromJson<T>(byte[] data) => JsonSerializer.Deserialize<T>(data, Json);
}
