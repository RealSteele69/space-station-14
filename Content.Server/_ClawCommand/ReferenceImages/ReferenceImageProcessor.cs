// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared._ClawCommand.ReferenceImages;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Content.Server._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - turns an untrusted upload into a clean image we are willing to store and hand to other
/// players. Nothing of the original file survives: it is decoded with a minimal decoder set without reading
/// any metadata at all, checked, scaled down and encoded from scratch as PNG (if it has transparency) or JPEG.
/// </summary>
public static class ReferenceImageProcessor
{
    /// <summary>
    /// Largest image we will decode at all. Checked from the header before any pixels are decoded,
    /// so an image that claims to be enormous (a "decompression bomb") is refused up front.
    /// </summary>
    private const int MaxSourceDimension = 8192;
    private const long MaxSourcePixels = 40_000_000;

    private const int MinDimension = 16;

    /// <summary>
    /// Refuse absurd strips (e.g. 4000x10); anything up to 6:1 is a legitimate portrait/banner.
    /// </summary>
    private const float MaxAspectRatio = 6f;

    private const int JpegQuality = 88;

    /// <summary>
    /// Background used when an image with transparency has to be flattened to JPEG to fit the size budget.
    /// </summary>
    private static readonly Rgba32 FlattenBackground = new(27, 27, 30, 255);

    /// <summary>
    /// Only these decoders exist in this configuration: no GIF/BMP/TIFF/TGA/etc. code paths are reachable.
    /// </summary>
    private static readonly Configuration DecodeConfiguration = CreateConfiguration();

    private static Configuration CreateConfiguration()
    {
        var config = new Configuration(
            new PngConfigurationModule(),
            new JpegConfigurationModule(),
            new WebpConfigurationModule());

        // Hard cap on what a single decode may allocate, whatever the header claims.
        config.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = 256,
        });

        return config;
    }

    public readonly record struct Result(
        ReferenceImageError Error,
        byte[] Data,
        string Hash,
        int Width,
        int Height);

    /// <summary>
    /// Sanitizes an uploaded image. Never throws for bad input; returns an error instead.
    /// </summary>
    /// <param name="input">The raw bytes the client sent.</param>
    /// <param name="maxDimension">Longest side of the stored image.</param>
    /// <param name="maxOutputBytes">Largest stored image.</param>
    public static async Task<Result> ProcessAsync(byte[] input, int maxDimension, int maxOutputBytes, CancellationToken cancel)
    {
        maxDimension = Math.Clamp(maxDimension, 64, 4096);

        var decoderOptions = new DecoderOptions
        {
            Configuration = DecodeConfiguration,
            MaxFrames = 1, // animated images: first frame only

            // Never parse EXIF / ICC / XMP / IPTC: metadata parsing is the riskiest part of an image decoder (and
            // where ImageSharp's past advisories were). Costs us EXIF auto-rotation of phone photos; worth it.
            SkipMetadata = true,
        };

        try
        {
            // 1. Look at the header only.
            ImageInfo info;
            using (var stream = new MemoryStream(input, writable: false))
            {
                info = await Image.IdentifyAsync(decoderOptions, stream, cancel);
            }

            if (info.Width < MinDimension || info.Height < MinDimension
                || info.Width > MaxSourceDimension || info.Height > MaxSourceDimension
                || (long) info.Width * info.Height > MaxSourcePixels)
            {
                return Fail(ReferenceImageError.BadDimensions);
            }

            var ratio = Math.Max(info.Width, info.Height) / (float) Math.Min(info.Width, info.Height);
            if (ratio > MaxAspectRatio)
                return Fail(ReferenceImageError.BadDimensions);

            // 2. Decode.
            using var image = await LoadAsync(input, decoderOptions, cancel);

            // 3. Belt and braces: nothing was read, but make sure nothing can be written back out either.
            StripMetadata(image);

            // 4. Scale down to the storage size, keeping the aspect ratio.
            if (image.Width > maxDimension || image.Height > maxDimension)
            {
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new Size(maxDimension, maxDimension),
                    Sampler = KnownResamplers.Lanczos3,
                }));
            }

            cancel.ThrowIfCancellationRequested();

            // 5. Encode from scratch.
            var output = HasTransparency(image)
                ? EncodePng(image)
                : EncodeJpeg(image);

            if (output.Length > maxOutputBytes)
            {
                // Big transparent PNG: flatten it and try JPEG instead.
                image.Mutate(x => x.BackgroundColor(FlattenBackground));
                output = EncodeJpeg(image);
            }

            if (output.Length > maxOutputBytes)
                return Fail(ReferenceImageError.TooLarge);

            var hash = Convert.ToHexString(SHA256.HashData(output)).ToLowerInvariant();
            return new Result(ReferenceImageError.None, output, hash, image.Width, image.Height);
        }
        catch (OperationCanceledException)
        {
            return Fail(ReferenceImageError.ServerError);
        }
        catch (UnknownImageFormatException)
        {
            return Fail(ReferenceImageError.UnsupportedFormat);
        }
        catch (InvalidImageContentException)
        {
            return Fail(ReferenceImageError.UnsupportedFormat);
        }
        catch (NotSupportedException)
        {
            return Fail(ReferenceImageError.UnsupportedFormat);
        }
        catch (InvalidMemoryOperationException)
        {
            // Hit the allocation limit: the image is bigger than its header admitted.
            return Fail(ReferenceImageError.BadDimensions);
        }
        catch (ImageFormatException)
        {
            return Fail(ReferenceImageError.UnsupportedFormat);
        }
    }

    private static async Task<Image<Rgba32>> LoadAsync(byte[] input, DecoderOptions options, CancellationToken cancel)
    {
        using var stream = new MemoryStream(input, writable: false);
        return await Image.LoadAsync<Rgba32>(options, stream, cancel);
    }

    private static void StripMetadata(Image<Rgba32> image)
    {
        image.Metadata.ExifProfile = null;
        image.Metadata.IccProfile = null;
        image.Metadata.IptcProfile = null;
        image.Metadata.XmpProfile = null;

        foreach (var frame in image.Frames)
        {
            frame.Metadata.ExifProfile = null;
            frame.Metadata.IccProfile = null;
            frame.Metadata.IptcProfile = null;
            frame.Metadata.XmpProfile = null;
        }
    }

    private static bool HasTransparency(Image<Rgba32> image)
    {
        var transparent = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && !transparent; y++)
            {
                foreach (var pixel in accessor.GetRowSpan(y))
                {
                    if (pixel.A == 255)
                        continue;

                    transparent = true;
                    break;
                }
            }
        });

        return transparent;
    }

    private static byte[] EncodePng(Image<Rgba32> image)
    {
        using var stream = new MemoryStream();
        image.SaveAsPng(stream, new PngEncoder
        {
            ColorType = PngColorType.RgbWithAlpha,
            BitDepth = PngBitDepth.Bit8,
            CompressionLevel = PngCompressionLevel.BestCompression,
            SkipMetadata = true,
        });
        return stream.ToArray();
    }

    private static byte[] EncodeJpeg(Image<Rgba32> image)
    {
        using var stream = new MemoryStream();
        image.SaveAsJpeg(stream, new JpegEncoder
        {
            Quality = JpegQuality,
            SkipMetadata = true,
        });
        return stream.ToArray();
    }

    private static Result Fail(ReferenceImageError error)
    {
        return new Result(error, Array.Empty<byte>(), string.Empty, 0, 0);
    }
}
