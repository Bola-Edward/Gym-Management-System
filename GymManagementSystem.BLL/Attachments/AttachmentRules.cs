using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GymManagementSystem.BLL.Attachments
{
    public static class AttachmentRules
    {
        public const long MaxBytes = 5 * 1024 * 1024; // 5 MB

        public static readonly HashSet<string> AllowedExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png" };

        public static readonly HashSet<string> AllowedMimeTypes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/jpg", "image/png" };

        // Magic-byte signatures for supported image formats
        private static readonly IReadOnlyList<byte[]> ImageSignatures = new List<byte[]>
        {
            new byte[] { 0xFF, 0xD8, 0xFF },                                // JPEG
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } // PNG
        };

        public static bool HasValidMagicBytes(byte[] header)
            => ImageSignatures.Any(sig =>
                header.Length >= sig.Length &&
                sig.Select((b, i) => header[i] == b).All(x => x));
    }
}
