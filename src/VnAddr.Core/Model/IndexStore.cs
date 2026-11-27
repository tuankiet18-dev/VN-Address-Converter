using System.IO.Compression;
using System.Text.Json;

namespace VnAddr.Core.Model;

/// <summary>Đọc/ghi <see cref="AddressIndex"/> dạng JSON nén gzip.</summary>
public static class IndexStore
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static void Save(AddressIndex index, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        JsonSerializer.Serialize(gzip, index, Options);
    }

    public static AddressIndex Load(string path)
    {
        using var file = File.OpenRead(path);
        return Load(file);
    }

    public static AddressIndex Load(Stream gzipJson)
    {
        using var gzip = new GZipStream(gzipJson, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<AddressIndex>(gzip, Options)
               ?? throw new InvalidDataException("Index rỗng.");
    }
}
