using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

// From the SignalWatch root, run dotnet run --project verification/geodata -c Release
// to reproduce the embedded Natural Earth datasets. The application never downloads maps.
if (!File.Exists("SignalWatch.csproj")) throw new InvalidOperationException("Run in the SignalWatch root.");
var cache = Directory.CreateDirectory("artifacts/geo").FullName;
using var http = new HttpClient { MaxResponseContentBufferSize = 20_000_000 };

var land = Shapes(await Source("50m_physical/ne_50m_land", ".shp",
    "0B8E670CF80DCE9CBEBE2A193BC44BA5602758C22E1FA603980553646D7FF162"), polygon: true);
var borders = Shapes(await Source("50m_cultural/ne_50m_admin_0_boundary_lines_land", ".shp",
    "02F369AE10578C4CE33FC4A08F8CDD69EA11EB39B44D7923E88EB7199AAFF8EA"), polygon: false);
var relief = SampleRelief(await Source("50m_raster/SR_50M", ".tif",
    "FF810F5F2747463FD8FFA612B23E5F5E5D593A345218976872B6749610976AB7"));
var geometry = JsonSerializer.SerializeToUtf8Bytes(new { land, borders });
Console.WriteLine($"{land.Count} rings, {borders.Count} lines, {geometry.Length} geometry bytes, {relief.Length} relief bytes");
File.WriteAllBytes("Web/earth.json", geometry);
File.WriteAllBytes("Web/relief.bin", relief);

async Task<byte[]> Source(string key, string extension, string expected)
{
    var name = Path.GetFileName(key);
    var file = Path.Combine(cache, name + ".zip");
    var bytes = File.Exists(file) ? await File.ReadAllBytesAsync(file)
        : await http.GetByteArrayAsync($"https://naturalearth.s3.amazonaws.com/{key}.zip");
    if (Convert.ToHexString(SHA256.HashData(bytes)) != expected)
        throw new InvalidDataException($"Unexpected Natural Earth archive for {name}.");
    if (!File.Exists(file)) await File.WriteAllBytesAsync(file, bytes);
    using var archive = new ZipArchive(new MemoryStream(bytes));
    var entry = archive.GetEntry(name + extension) ?? throw new InvalidDataException(name);
    using var src = entry.Open();
    var data = new byte[entry.Length];
    src.ReadExactly(data);
    return data;
}

// Natural Earth shapefiles have big-endian record headers and little-endian shape coordinates.
static List<List<double[]>> Shapes(byte[] data, bool polygon)
{
    using var reader = new BinaryReader(new MemoryStream(data));
    var paths = new List<List<double[]>>();
    reader.BaseStream.Position = 100;
    while (reader.BaseStream.Position < data.Length)
    {
        reader.ReadInt32(); // Record number
        var length = 2 * BinaryPrimitives.ReverseEndianness(reader.ReadInt32());
        var end = reader.BaseStream.Position + length;
        if (reader.ReadInt32() != (polygon ? 5 : 3)) throw new InvalidDataException("Unexpected shape type.");
        reader.BaseStream.Position += 32; // Bounds
        var parts = reader.ReadInt32();
        var points = reader.ReadInt32();
        var starts = new int[parts + 1];
        for (int i = 0; i < parts; ++i) starts[i] = reader.ReadInt32();
        starts[^1] = points;
        for (int part = 0; part < parts; ++part)
        {
            var path = new List<double[]>();
            for (int i = starts[part]; i < starts[part + 1]; ++i)
            {
                double x = Math.Round(reader.ReadDouble(), 2), y = Math.Round(reader.ReadDouble(), 2);
                if (!(x >= -180 && x <= 180 && y >= -90 && y <= 90)) throw new InvalidDataException("Extent");
                if (path.Count == 0 || x != path[^1][0] || y != path[^1][1]) path.Add([x, y]);
            }
            if (path.Count < (polygon ? 4 : 2) || path.Max(p => p[1]) < -60) continue;
            if (polygon && !path[0].SequenceEqual(path[^1])) throw new InvalidDataException("Open ring");
            if (path.Zip(path.Skip(1)).Any(pair => Math.Abs(pair.First[0] - pair.Second[0]) > 180))
                throw new InvalidDataException("Unexpected antimeridian crossing.");
            paths.Add(path);
        }
        if (reader.BaseStream.Position != end) throw new InvalidDataException("Unexpected record length.");
    }
    return paths;
}

// SR_50M is an uncompressed little-endian TIFF with one 8-bit grayscale strip per scanline.
// Average 3 x 3 samples into one byte. Row zero is north, column zero is west, sea level tint 206.
static byte[] SampleRelief(byte[] tiff)
{
    using var reader = new BinaryReader(new MemoryStream(tiff));
    if (reader.ReadUInt16() != 0x4949 || reader.ReadUInt16() != 42) throw new InvalidDataException("TIFF");
    reader.BaseStream.Position = reader.ReadUInt32();
    var fields = new Dictionary<int,int>();
    var count = reader.ReadUInt16();
    for (int i = 0; i < count; ++i)
    {
        var tag = reader.ReadUInt16();
        reader.BaseStream.Position += 6;
        fields[tag] = reader.ReadInt32();
    }
    const int width = 3600, height = 1800;
    if (fields[256] != width * 3 || fields[257] != height * 3 || fields[258] != 8 ||
        fields[259] != 1 || fields[262] != 1 || fields[274] != 1 || fields[277] != 1 || fields[278] != 1)
        throw new InvalidDataException("Unsupported TIFF format.");
    var terrain = new byte[width * height];
    reader.BaseStream.Position = fields[273];
    for (int y = 0; y < height; ++y)
    {
        int a = reader.ReadInt32(), b = reader.ReadInt32(), c = reader.ReadInt32();
        for (int x = 0; x < width; ++x, a += 3, b += 3, c += 3)
        {
            int sum = tiff[a] + tiff[a + 1] + tiff[a + 2] +
                      tiff[b] + tiff[b + 1] + tiff[b + 2] +
                      tiff[c] + tiff[c + 1] + tiff[c + 2];
            terrain[y * width + x] = (byte)((sum + 4) / 9);
        }
    }
    return terrain;
}
