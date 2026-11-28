using GymManagementSystem.BLL.Common;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.BLL.Attachments
{
    public class AttachmentService : IAttachmentService
    {
        private readonly string _root;

        public AttachmentService(string rootPath)
        {
            _root = rootPath;
        }

        public async Task<Result<string>> SaveAsync(IFormFile file, string category, CancellationToken cancellationToken = default)
        {
            var validation = await ValidateImageAsync(file, cancellationToken);
            if (!validation.Success) return Result<string>.Fail(validation.Error);

            var ext = NormalizedExtension(Path.GetExtension(file.FileName));
            var fileName = $"{Guid.NewGuid():N}{ext}";
            var dir = Path.Combine(_root, category);

            Directory.CreateDirectory(dir);

            await using var stream = new FileStream(Path.Combine(dir, fileName), FileMode.CreateNew);
            await file.CopyToAsync(stream, cancellationToken);

            return Result<string>.Ok($"{category}/{fileName}");
        }

        public string ToFullPath(string storagePath)
        {
            return Path.Combine(_root, storagePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string NormalizedExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension)) return string.Empty;
            var cleanedExt = extension.ToLowerInvariant();
            return cleanedExt == ".jpeg" ? ".jpg" : cleanedExt;
        }

        public async Task<Result> DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(storagePath))
                return Result.Fail("Storage path is empty.");

            var fullPath = ToFullPath(storagePath);

            try
            {
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    return Result.Ok();
                }
                return Result.Fail("File not found on server.");
            }
            catch (Exception ex)
            {
                return Result.Fail($"Delete failed: {ex.Message}");
            }
        }

        public async Task<Result<Stream>> GetAsync(string storagePath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(storagePath))
                return Result<Stream>.Fail("Storage path is empty.");

            var fullPath = ToFullPath(storagePath);

            if (!File.Exists(fullPath))
                return Result<Stream>.Fail("File not found.");

            try
            {
                var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return Result<Stream>.Ok(stream);
            }
            catch (Exception ex)
            {
                return Result<Stream>.Fail($"Could not read file: {ex.Message}");
            }
        }


        private static async Task<Result> ValidateImageAsync(IFormFile file, CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
                return Result.Fail("Image file is empty.");

            if (file.Length > AttachmentRules.MaxBytes)
                return Result.Fail("Image file size exceeds the maximum allowed size.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AttachmentRules.AllowedExtensions.Contains(ext))
                return Result.Fail("Invalid file extension. Only .jpg, .jpeg, and .png are allowed.");

            if (!AttachmentRules.AllowedMimeTypes.Contains(file.ContentType.ToLowerInvariant()))
                return Result.Fail("Invalid image content type.");

            // Magic-bytes validation — read header bytes in an isolated stream view;
            // file.CopyToAsync later opens its own stream from position 0, so this is safe.
            var header = new byte[8];
            using (var headerStream = file.OpenReadStream())
            {
                var bytesRead = await headerStream.ReadAsync(header, 0, header.Length, cancellationToken);
                if (bytesRead < 3)
                    return Result.Fail("File is too small to be a valid image.");
            }

            if (!AttachmentRules.HasValidMagicBytes(header))
                return Result.Fail("File content does not match a valid image format (JPEG or PNG).");

            return Result.Ok();
        }
    }
}
