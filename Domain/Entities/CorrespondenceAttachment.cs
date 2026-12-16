using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class CorrespondenceAttachment
    {
        public string? Description { get; set; }
        public int Id { get; set; }
        public int CorrespondenceId { get; set; }
        public Correspondence Correspondence { get; set; } = null!;

        public string OriginalFileName { get; set; } = string.Empty;
        public string StoragePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }

        public string AttachmentRole { get; set; } = "OriginalScan";
        public string Language { get; set; } = "ar";
        public int Version { get; set; } = 1;
        public string Sha256Hash { get; set; } = string.Empty;

        public int UploadedByEmpCode { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }

}
