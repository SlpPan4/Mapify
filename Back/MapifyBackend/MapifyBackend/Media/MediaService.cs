using MapifyBackend.database_files;
using MapifyBackend.Utility;
using SkiaSharp;

namespace MapifyBackend.Media;

public sealed record AssetContent(MediaAsset Asset, string AbsolutePath);

/// <summary>Validates, stores, and links administrator-uploaded raster images.</summary>
public class MediaService
{
    private readonly DatabaseService _db;
    private readonly MediaOptions _options;
    private readonly MediaStorage _storage;

    public MediaService(DatabaseService db, MediaOptions options, MediaStorage storage)
    {
        _db = db;
        _options = options;
        _storage = storage;
    }

    public async Task<UploadedLayout> UploadLayout(int mapId, IFormFile file)
    {
        if (await _db.GetMapById(mapId) is null)
            throw new ArgumentException($"Map by id {mapId} does not exist");

        DecodedImage image = await DecodeUpload(file, requireLayoutCanvas: true);
        MediaAsset asset = CreateAsset(image, MediaAssetKinds.MapLayout, "maps");
        await _storage.WriteNewFileAsync(asset.StorageKey, image.Bytes);
        try
        {
            return await _db.AddUploadedLayout(asset, mapId);
        }
        catch
        {
            _storage.DeleteIfExists(asset.StorageKey);
            throw;
        }
    }

    public async Task<MediaAsset> UploadOperatorIcon(int operatorId, IFormFile file, bool gadget)
    {
        if (await _db.GetOperatorById(operatorId) is null)
            throw new ArgumentException($"Operator by id {operatorId} does not exist");

        DecodedImage image = await DecodeUpload(file, requireLayoutCanvas: false);
        string kind = gadget ? MediaAssetKinds.GadgetIcon : MediaAssetKinds.OperatorIcon;
        MediaAsset asset = CreateAsset(image, kind, gadget ? "gadgets" : "operators");
        await _storage.WriteNewFileAsync(asset.StorageKey, image.Bytes);
        try
        {
            return await _db.AddOperatorMediaAsset(asset, operatorId, gadget);
        }
        catch
        {
            _storage.DeleteIfExists(asset.StorageKey);
            throw;
        }
    }

    public async Task<AssetContent?> GetAssetContent(int id)
    {
        MediaAsset? asset = await _db.GetMediaAssetById(id);
        if (asset is null) return null;
        string path = _storage.GetAbsolutePath(asset.StorageKey);
        return File.Exists(path) ? new AssetContent(asset, path) : null;
    }

    private async Task<DecodedImage> DecodeUpload(IFormFile file, bool requireLayoutCanvas)
    {
        if (file.Length <= 0)
            throw new ValidationException("An image file is required");
        if (file.Length > _options.MaxFileBytes)
            throw new ValidationException($"Image exceeds the {_options.MaxFileBytes}-byte limit");
        ValidateOriginalFilename(file.FileName);

        byte[] bytes;
        await using (Stream input = file.OpenReadStream())
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(chunk)) > 0)
            {
                if (buffer.Length + read > _options.MaxFileBytes)
                    throw new ValidationException($"Image exceeds the {_options.MaxFileBytes}-byte limit");
                buffer.Write(chunk, 0, read);
            }
            bytes = buffer.ToArray();
        }

        try
        {
            using SKData data = SKData.CreateCopy(bytes);
            using SKCodec codec = SKCodec.Create(data)
                ?? throw new ValidationException("Image content must be PNG, JPEG, or WebP");
            (string contentType, string extension) = codec.EncodedFormat switch
            {
                SKEncodedImageFormat.Png => ("image/png", ".png"),
                SKEncodedImageFormat.Jpeg => ("image/jpeg", ".jpg"),
                SKEncodedImageFormat.Webp => ("image/webp", ".webp"),
                _ => throw new ValidationException("Image content must be PNG, JPEG, or WebP")
            };

            int width = codec.Info.Width;
            int height = codec.Info.Height;
            ValidateDimensions(width, height, requireLayoutCanvas);
            using SKBitmap bitmap = SKBitmap.Decode(codec)
                ?? throw new ValidationException("The uploaded image could not be decoded");
            return new DecodedImage(bytes, contentType, extension, bitmap.Width, bitmap.Height,
                Path.GetFileName(file.FileName));
        }
        catch (ValidationException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            throw new ValidationException("The uploaded image could not be decoded");
        }
    }

    private void ValidateDimensions(int width, int height, bool requireLayoutCanvas)
    {
        if (width <= 0 || height <= 0 || width > _options.MaxWidth || height > _options.MaxHeight)
            throw new ValidationException(
                $"Image dimensions must be between 1x1 and {_options.MaxWidth}x{_options.MaxHeight}");
        if (requireLayoutCanvas
            && (width != _options.LayoutCanvasWidth || height != _options.LayoutCanvasHeight))
        {
            throw new ValidationException(
                $"Map layouts must be exactly {_options.LayoutCanvasWidth}x{_options.LayoutCanvasHeight} pixels");
        }
    }

    private static void ValidateOriginalFilename(string filename)
    {
        if (string.IsNullOrWhiteSpace(filename)
            || filename.Length > 255
            || Path.IsPathRooted(filename)
            || filename.Contains('/')
            || filename.Contains('\\')
            || filename is "." or "..")
        {
            throw new ValidationException("The original filename is invalid");
        }
    }

    private static MediaAsset CreateAsset(DecodedImage image, string kind, string directory)
    {
        string id = Guid.NewGuid().ToString("N");
        return new MediaAsset
        {
            AssetKey = $"upload/{id}",
            Kind = kind,
            Origin = MediaAssetOrigins.AdminUpload,
            StorageKey = $"uploads/{directory}/{id}{image.Extension}",
            OriginalFilename = image.OriginalFilename,
            ContentType = image.ContentType,
            ByteSize = image.Bytes.LongLength,
            Width = image.Width,
            Height = image.Height
        };
    }

    private sealed record DecodedImage(
        byte[] Bytes,
        string ContentType,
        string Extension,
        int Width,
        int Height,
        string OriginalFilename);
}
