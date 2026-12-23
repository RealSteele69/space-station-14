// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._ClawCommand.ReferenceImages;
using Content.Shared._ClawCommand.ReferenceImages;
using NUnit.Framework;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Tests.Server.ReferenceImages;

/// <summary>
/// Claw Command - the reference image sanitizer must only ever output a clean, freshly encoded image,
/// and must refuse anything malformed, oversized or unsupported without throwing.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public sealed class ReferenceImageProcessorTest
{
    private const int MaxDimension = 1024;
    private const int MaxOutput = 2 * 1024 * 1024;

    private static Task<ReferenceImageProcessor.Result> Process(byte[] data)
    {
        return ReferenceImageProcessor.ProcessAsync(data, MaxDimension, MaxOutput, CancellationToken.None);
    }

    private static byte[] MakePng(int width, int height, byte alpha = 255)
    {
        using var image = new Image<Rgba32>(width, height, new Rgba32(200, 80, 40, alpha));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static bool IsWebp(byte[] data) => data.Length > 12
        && Encoding.ASCII.GetString(data, 0, 4) == "RIFF"
        && Encoding.ASCII.GetString(data, 8, 4) == "WEBP";

    [Test]
    public async Task OutputIsWebp()
    {
        var result = await Process(MakePng(64, 48));

        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.None));
        Assert.That(IsWebp(result.Data), Is.True);
        Assert.That((result.Width, result.Height), Is.EqualTo((64, 48)));
        Assert.That(CharacterReferenceImages.IsValidHash(result.Hash), Is.True);
    }

    [Test]
    public async Task TransparencyIsKept()
    {
        var result = await Process(MakePng(64, 64, alpha: 100));

        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.None));
        Assert.That(IsWebp(result.Data), Is.True);

        using var decoded = Image.Load<Rgba32>(result.Data);
        Assert.That(decoded[10, 10].A, Is.EqualTo(100));
    }

    [Test]
    public async Task NoisyImageStaysWellUnderBudget()
    {
        // Worst case for compression: pure noise at full storage size.
        byte[] input;
        using (var image = new Image<Rgba32>(1024, 1024))
        {
            var random = new Random(7);
            image.ProcessPixelRows(accessor =>
            {
                for (var y = 0; y < accessor.Height; y++)
                {
                    foreach (ref var pixel in accessor.GetRowSpan(y))
                    {
                        pixel = new Rgba32((byte) random.Next(256), (byte) random.Next(256), (byte) random.Next(256), 255);
                    }
                }
            });
            using var stream = new MemoryStream();
            image.SaveAsPng(stream);
            input = stream.ToArray();
        }

        var result = await Process(input);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.None));
        Assert.That(result.Data.Length, Is.LessThan(MaxOutput));
    }

    [Test]
    public async Task WebpUploadIsRejected()
    {
        // Clients only ever upload PNG/JPEG, so the server does not even carry a WebP decoder for uploads.
        byte[] webp;
        using (var image = new Image<Rgba32>(32, 32, new Rgba32(1, 2, 3, 255)))
        using (var stream = new MemoryStream())
        {
            image.SaveAsWebp(stream);
            webp = stream.ToArray();
        }

        var result = await Process(webp);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.UnsupportedFormat));
    }

    [Test]
    public async Task LargeImageIsScaledDownKeepingAspect()
    {
        var result = await Process(MakePng(3000, 1500));

        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.None));
        Assert.That((result.Width, result.Height), Is.EqualTo((1024, 512)));
    }

    [Test]
    public async Task MetadataIsStripped()
    {
        const string marker = "SECRET-METADATA-MARKER";
        byte[] input;
        using (var image = new Image<Rgba32>(64, 64, new Rgba32(10, 20, 30, 255)))
        {
            image.Metadata.ExifProfile = new ExifProfile();
            image.Metadata.ExifProfile.SetValue(ExifTag.Software, marker);
            using var stream = new MemoryStream();
            image.SaveAsJpeg(stream);
            input = stream.ToArray();
        }

        Assert.That(Encoding.ASCII.GetString(input), Does.Contain(marker), "test setup: marker should be in the input");

        var result = await Process(input);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.None));
        Assert.That(Encoding.ASCII.GetString(result.Data), Does.Not.Contain(marker));
    }

    [Test]
    public async Task GarbageIsRejected()
    {
        var garbage = new byte[4096];
        new Random(1).NextBytes(garbage);

        var result = await Process(garbage);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.UnsupportedFormat));
        Assert.That(result.Data, Is.Empty);
    }

    [Test]
    public async Task TruncatedImageIsRejected()
    {
        var png = MakePng(256, 256);
        var truncated = png.AsSpan(0, png.Length / 3).ToArray();

        var result = await Process(truncated);
        Assert.That(result.Error, Is.Not.EqualTo(ReferenceImageError.None));
    }

    [Test]
    public async Task UnsupportedFormatIsRejected()
    {
        byte[] gif;
        using (var image = new Image<Rgba32>(32, 32))
        using (var stream = new MemoryStream())
        {
            image.SaveAsGif(stream);
            gif = stream.ToArray();
        }

        var result = await Process(gif);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.UnsupportedFormat));
    }

    [Test]
    [TestCase(8, 8)]
    [TestCase(1200, 100)] // 12:1 strip
    public async Task BadDimensionsAreRejected(int width, int height)
    {
        var result = await Process(MakePng(width, height));
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.BadDimensions));
    }

    /// <summary>
    /// A tiny file whose header claims 60000x60000 pixels must be refused from the header alone,
    /// before anything tries to allocate the pixels.
    /// </summary>
    [Test]
    public async Task DecompressionBombHeaderIsRejected()
    {
        var png = MakePng(16, 16);

        // IHDR data starts at byte 16 (8 signature + 4 length + 4 type); width and height are big-endian.
        WriteBigEndian(png, 16, 60000);
        WriteBigEndian(png, 20, 60000);
        // Fix the IHDR CRC (covers type + data: 4 + 13 bytes starting at 12).
        WriteBigEndian(png, 29, (int) Crc32(png.AsSpan(12, 17)));

        var result = await Process(png);
        Assert.That(result.Error, Is.EqualTo(ReferenceImageError.BadDimensions));
    }

    private static void WriteBigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte) (value >> 24);
        buffer[offset + 1] = (byte) (value >> 16);
        buffer[offset + 2] = (byte) (value >> 8);
        buffer[offset + 3] = (byte) value;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
