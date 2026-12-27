using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using System.Security.Cryptography;
namespace Infrastructure.Services
{

    public class BusinessRuleException : Exception
    {
        public BusinessRuleException(string message) : base(message) { }
    }

    public interface ICorrespondenceService
    {
        Task RejectAsync(int correspondenceId, int actorEmpCode, string reason, CancellationToken ct = default);

        Task<bool> CanApproveByDelegationAsync(int empCode, SecurityClassification classification, CancellationToken ct = default);
        Task<Domain.Entities.Correspondence> RegisterIncomingExternalAsync(
            Domain.Entities.Correspondence model,
            int targetDepartmentId,
            int? targetEmpCode,
            string? initialInstructions,
            int currentEmpCode,
            CancellationToken ct = default);

        Task<Domain.Entities.Correspondence> CreateOutgoingDraftAsync(
            Domain.Entities.Correspondence model,
            IEnumerable<int> copyToOrgIds,
            int currentEmpCode,
            CancellationToken ct = default);

        Task<Domain.Entities.Correspondence> SendInternalMemoAsync(
            Domain.Entities.Correspondence model,
            IEnumerable<int> targetDepartmentIds,
            IEnumerable<int> targetEmpCodes,
            RoutingActionType actionType,
            string? instructions,
            bool requiresDirectorApproval,
            int currentEmpCode,
            CancellationToken ct = default);

        Task RouteCorrespondenceAsync(
            int correspondenceId,
            int fromEmpCode,
            int? fromDeptId,
            int? toDeptId,
            int? toEmpCode,
            RoutingActionType actionType,
            string? instructions,
            DateTime? dueDate,
            CancellationToken ct = default);

        Task ApproveAndDispatchExternalAsync(
            int correspondenceId,
            int approverEmpCode,
            string dispatchMethod,
            CancellationToken ct = default);


        Task AddAttachmentsAsync(
        int correspondenceId,
        IEnumerable<IFormFile> files,
        string? description,
        int uploadedByEmpCode,
        string storageRootPath,
        CancellationToken ct = default);

        Task SubmitForApprovalAsync(
    int correspondenceId,
    int actorEmpCode,
    string? notes,
    CancellationToken ct = default);

        Task CloseCorrespondenceAsync(
            int correspondenceId,
            int actorEmpCode,
            string? reason,
            CancellationToken ct = default);

    }

    public class CorrespondenceService : ICorrespondenceService
    {
        private readonly CorrespondenceDbContext _db;

        public CorrespondenceService(CorrespondenceDbContext db)
        {
            _db = db;
        }


    
        // 1. تسجيل وارد خارجي وتوجيهه للإدارة المختصة
        public async Task<Domain.Entities.Correspondence> RegisterIncomingExternalAsync(
            Domain.Entities.Correspondence model,
            int targetDepartmentId,
            int? targetEmpCode,
            string? initialInstructions,
            int currentEmpCode,
            CancellationToken ct = default)
        {
            var prefix = model.DocumentType == DiplomaticDocumentType.NoteVerbale ? "NV-IN" : "IN";
            model.Direction = CorrespondenceDirection.Incoming;
            model.ReferenceNumber = await GenerateNextReferenceNumberAsync(prefix, ct);
            model.Status = CorrespondenceStatus.Registered;
            model.CurrentDepartmentId = targetDepartmentId;
            model.CurrentAssignedEmpCode = targetEmpCode;
            model.CreatedByEmpCode = currentEmpCode;
            model.CreatedAt = DateTime.UtcNow;
            model.VerificationQrToken = Guid.NewGuid().ToString("N");

            model.Actions.Add(new CorrespondenceAction
            {
                FromEmpCode = currentEmpCode,
                ToDepartmentId = targetDepartmentId,
                ToEmpCode = targetEmpCode,
                ActionType = RoutingActionType.ForAction,
                Instructions = initialInstructions ?? "وارد خارجي جديد - للتوجيه واتخاذ اللازم",
                DueDate = model.DueDate,
                CreatedAt = DateTime.UtcNow
            });

            _db.Correspondences.Add(model);
            await _db.SaveChangesAsync(ct);

            await LogAuditAsync(model.Id, currentEmpCode, "RegisteredIncoming", $"قيد وارد خارجي برقم {model.ReferenceNumber}", ct);
            return model;
        }

        // 2. إنشاء مسودة صادر خارجي (يُمنح رقم الصادر الرسمي عند الاعتماد النهائي)
        public async Task<Domain.Entities.Correspondence> CreateOutgoingDraftAsync(
            Domain.Entities.Correspondence model,
            IEnumerable<int> copyToOrgIds,
            int currentEmpCode,
            CancellationToken ct = default)
        {
            model.Direction = CorrespondenceDirection.Outgoing;
            model.ReferenceNumber = $"DRAFT-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
            model.Status = CorrespondenceStatus.Draft;
            model.CreatedByEmpCode = currentEmpCode;
            model.CurrentAssignedEmpCode = currentEmpCode;
            model.CreatedAt = DateTime.UtcNow;

            if (model.ExternalOrganizationId.HasValue)
            {
                model.Recipients.Add(new CorrespondenceRecipient
                {
                    ExternalOrganizationId = model.ExternalOrganizationId.Value,
                    IsCopyTo = false
                });
            }

            foreach (var ccOrgId in copyToOrgIds.Distinct())
            {
                if (ccOrgId != model.ExternalOrganizationId)
                {
                    model.Recipients.Add(new CorrespondenceRecipient
                    {
                        ExternalOrganizationId = ccOrgId,
                        IsCopyTo = true
                    });
                }
            }

            _db.Correspondences.Add(model);
            await _db.SaveChangesAsync(ct);

            await LogAuditAsync(model.Id, currentEmpCode, "CreatedOutgoingDraft", "إنشاء مسودة خطاب صادر خارجي", ct);
            return model;
        }

        // 3. إرسال مذكرة داخلية أو تعميم داخلي بين الإدارات والموظفين
        public async Task<Domain.Entities.Correspondence> SendInternalMemoAsync(
            Domain.Entities.Correspondence model,
            IEnumerable<int> targetDepartmentIds,
            IEnumerable<int> targetEmpCodes,
            RoutingActionType actionType,
            string? instructions,
            bool requiresDirectorApproval,
            int currentEmpCode,
            CancellationToken ct = default)
        {
            var isCircular = model.DocumentType == DiplomaticDocumentType.Circular;
            model.Direction = isCircular ? CorrespondenceDirection.Circular : CorrespondenceDirection.Internal;
            model.ExternalOrganizationId = null;
            model.CreatedByEmpCode = currentEmpCode;
            model.CreatedAt = DateTime.UtcNow;
            model.VerificationQrToken = Guid.NewGuid().ToString("N");

            var prefix = isCircular ? "CIR" : "INT";
            model.ReferenceNumber = await GenerateNextReferenceNumberAsync(prefix, ct);
            model.Status = requiresDirectorApproval
                ? CorrespondenceStatus.PendingApproval
                : CorrespondenceStatus.InProgress;

            var deptList = targetDepartmentIds.Distinct().ToList();
            var empList = targetEmpCodes.Distinct().ToList();

            foreach (var deptId in deptList)
            {
                model.Recipients.Add(new CorrespondenceRecipient
                {
                    InternalDepartmentId = deptId,
                    IsCopyTo = false
                });

                if (!requiresDirectorApproval)
                {
                    model.Actions.Add(new CorrespondenceAction
                    {
                        FromEmpCode = currentEmpCode,
                        FromDepartmentId = model.OriginDepartmentId,
                        ToDepartmentId = deptId,
                        ActionType = actionType,
                        Instructions = instructions,
                        DueDate = model.DueDate,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            foreach (var empCode in empList)
            {
                model.Recipients.Add(new CorrespondenceRecipient
                {
                    InternalEmpCode = empCode,
                    IsCopyTo = false
                });

                if (!requiresDirectorApproval)
                {
                    model.Actions.Add(new CorrespondenceAction
                    {
                        FromEmpCode = currentEmpCode,
                        FromDepartmentId = model.OriginDepartmentId,
                        ToEmpCode = empCode,
                        ActionType = actionType,
                        Instructions = instructions,
                        DueDate = model.DueDate,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            model.CurrentDepartmentId = deptList.FirstOrDefault();
            model.CurrentAssignedEmpCode = empList.FirstOrDefault();

            _db.Correspondences.Add(model);
            await _db.SaveChangesAsync(ct);

            await LogAuditAsync(model.Id, currentEmpCode, "SentInternalMemo", $"إصدار مراسلة داخلية برقم {model.ReferenceNumber}", ct);
            return model;
        }

        // 4. إحالة وتأشير أي معاملة (داخلية أو خارجية)
        public async Task RouteCorrespondenceAsync(
            int correspondenceId,
            int fromEmpCode,
            int? fromDeptId,
            int? toDeptId,
            int? toEmpCode,
            RoutingActionType actionType,
            string? instructions,
            DateTime? dueDate,
            CancellationToken ct = default)
        {
            var item = await _db.Correspondences.FirstOrDefaultAsync(x => x.Id == correspondenceId, ct)
                ?? throw new InvalidOperationException("المعاملة غير موجودة.");

            // التحقق من وجود تفويض فعال
            var activeDelegation = await _db.DelegationRules
                .AsNoTracking()
                .Where(d => d.IsActive
                            && d.DelegateEmpCode == fromEmpCode
                            && d.StartDate <= DateTime.UtcNow
                            && d.EndDate >= DateTime.UtcNow)
                .Select(d => (int?)d.DelegatorEmpCode)
                .FirstOrDefaultAsync(ct);

            var action = new CorrespondenceAction
            {
                CorrespondenceId = correspondenceId,
                FromEmpCode = fromEmpCode,
                FromDepartmentId = fromDeptId,
                ActingOnBehalfOfEmpCode = activeDelegation,
                ToDepartmentId = toDeptId,
                ToEmpCode = toEmpCode,
                ActionType = actionType,
                Instructions = instructions,
                DueDate = dueDate,
                CreatedAt = DateTime.UtcNow
            };

            item.CurrentDepartmentId = toDeptId ?? item.CurrentDepartmentId;
            item.CurrentAssignedEmpCode = toEmpCode;
            item.Status = actionType == RoutingActionType.ForApproval
                ? CorrespondenceStatus.PendingApproval
                : CorrespondenceStatus.InProgress;

            _db.CorrespondenceActions.Add(action);
            await _db.SaveChangesAsync(ct);

            await LogAuditAsync(correspondenceId, fromEmpCode, "Routed", $"إحالة المعاملة ({actionType})", ct);
        }

        // 5. الاعتماد النهائي للصادر الخارجي ومنحه رقم الصادر الرسمي
        public async Task ApproveAndDispatchExternalAsync(
            int correspondenceId,
            int approverEmpCode,
            string dispatchMethod,
            CancellationToken ct = default)
        {
            var item = await _db.Correspondences.FirstOrDefaultAsync(x => x.Id == correspondenceId, ct)
                ?? throw new InvalidOperationException("المعاملة غير موجودة.");

            if (item.Direction == CorrespondenceDirection.Outgoing && item.ReferenceNumber.StartsWith("DRAFT-"))
            {
                var prefix = item.DocumentType == DiplomaticDocumentType.NoteVerbale ? "NV-OUT" : "OUT";
                item.ReferenceNumber = await GenerateNextReferenceNumberAsync(prefix, ct);
            }

            item.Status = CorrespondenceStatus.Dispatched;
            item.ApprovedByEmpCode = approverEmpCode;
            item.ApprovedAt = DateTime.UtcNow;
            item.DispatchedAt = DateTime.UtcNow;
            item.DispatchMethod = dispatchMethod;
            item.VerificationQrToken ??= Guid.NewGuid().ToString("N");

            await _db.SaveChangesAsync(ct);
            await LogAuditAsync(correspondenceId, approverEmpCode, "ApprovedAndDispatched", $"اعتماد وإصدار برقم {item.ReferenceNumber}", ct);
        }

        private async Task<string> GenerateNextReferenceNumberAsync(string prefix, CancellationToken ct)
        {
            var year = DateTime.UtcNow.Year;
            var seq = await _db.CorrespondenceSequences
                .FirstOrDefaultAsync(x => x.Year == year && x.Prefix == prefix, ct);

            if (seq == null)
            {
                seq = new CorrespondenceSequence
                {
                    Year = year,
                    Prefix = prefix,
                    LastNumber = 1
                };
                _db.CorrespondenceSequences.Add(seq);
            }
            else
            {
                seq.LastNumber += 1;
            }

            await _db.SaveChangesAsync(ct);
            return $"{prefix}-{year}-{seq.LastNumber:D4}";
        }

        private async Task LogAuditAsync(int correspondenceId, int empCode, string action, string details, CancellationToken ct)
        {
            _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = correspondenceId,
                EmpCode = empCode,
                Action = action,
                Details = details,
                Timestamp = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);
        }
       
        
        public async Task SubmitForApprovalAsync(
            int correspondenceId,
            int actorEmpCode,
            string? notes,
            CancellationToken ct = default)
        {
            var item = await _db.Correspondences
                .FirstOrDefaultAsync(c => c.Id == correspondenceId, ct);

            if (item == null)
                throw new InvalidOperationException($"Correspondence {correspondenceId} was not found.");

            item.Status = CorrespondenceStatus.PendingApproval;

            _db.CorrespondenceActions.Add(new CorrespondenceAction
            {
                CorrespondenceId = correspondenceId,
                FromEmpCode = actorEmpCode,
                ActionType = RoutingActionType.ForApproval,
                Instructions = string.IsNullOrWhiteSpace(notes) ? "Submitted for final approval" : notes.Trim(),
                CreatedAt = DateTime.UtcNow
            });

            _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = correspondenceId,
                EmpCode = actorEmpCode,
                Action = "SubmittedForApproval",
                Details = notes,
                Timestamp = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
        }

        public async Task CloseCorrespondenceAsync(
            int correspondenceId,
            int actorEmpCode,
            string? reason,
            CancellationToken ct = default)
        {
            var item = await _db.Correspondences
                .FirstOrDefaultAsync(c => c.Id == correspondenceId, ct);

            if (item == null)
                throw new InvalidOperationException($"Correspondence {correspondenceId} was not found.");

            item.Status = CorrespondenceStatus.Closed;

            _db.CorrespondenceActions.Add(new CorrespondenceAction
            {
                CorrespondenceId = correspondenceId,
                FromEmpCode = actorEmpCode,
                ActionType = RoutingActionType.ForInformation,
                Instructions = string.IsNullOrWhiteSpace(reason) ? "Correspondence closed and filed" : reason.Trim(),
                CreatedAt = DateTime.UtcNow
            });

            _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = correspondenceId,
                EmpCode = actorEmpCode,
                Action = "Closed",
                Details = reason,
                Timestamp = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
        }

        public async Task AddAttachmentsAsync(
    int correspondenceId,
    IEnumerable<IFormFile> files,
    string? description,
    int uploadedByEmpCode,
    string storageRootPath,
    CancellationToken ct = default)
        {
            if (files == null)
                return;

            var fileList = files.Where(f => f != null && f.Length > 0).ToList();
            if (fileList.Count == 0)
                return;

            var exists = await _db.Correspondences
                .AnyAsync(c => c.Id == correspondenceId, ct);

            if (!exists)
                throw new InvalidOperationException($"Correspondence {correspondenceId} was not found.");

            var folderPath = Path.Combine(storageRootPath, correspondenceId.ToString());
            Directory.CreateDirectory(folderPath);
            var correspondence = await _db.Correspondences
             .FirstOrDefaultAsync(c => c.Id == correspondenceId, ct);

            if (correspondence == null)
                throw new InvalidOperationException($"Correspondence {correspondenceId} was not found.");
            var existingCount = await _db.CorrespondenceAttachments
    .CountAsync(a => a.CorrespondenceId == correspondenceId, ct);

            var nextVersion = existingCount + 1;
            foreach (var file in fileList)
            {
                var originalName = Path.GetFileName(file.FileName);
                var ext = Path.GetExtension(originalName);
                var storedName = $"{Guid.NewGuid():N}{ext}";
                var fullPath = Path.Combine(folderPath, storedName);

                await using var stream = new FileStream(fullPath, FileMode.Create);
                await file.CopyToAsync(stream, ct);
                stream.Position = 0;
                var hashBytes = await SHA256.HashDataAsync(stream, ct);
                var sha256Hex = Convert.ToHexString(hashBytes);

                _db.Set<CorrespondenceAttachment>().Add(new CorrespondenceAttachment
                {
                    CorrespondenceId = correspondenceId,
                    OriginalFileName = originalName,
                    StoragePath = fullPath,
                    ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                    FileSizeBytes = file.Length,
                    Description = description,
                    UploadedByEmpCode = uploadedByEmpCode,
                    UploadedAt = DateTime.UtcNow,
                    Language = string.IsNullOrWhiteSpace(correspondence.Language) ? "ar" : correspondence.Language,
                    Version = nextVersion++,
                    Sha256Hash = sha256Hex,
                    AttachmentRole = string.IsNullOrWhiteSpace(description) ? "OriginalScan" : description.Trim()
                });
            }

            _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = correspondenceId,
                EmpCode = uploadedByEmpCode,
                Action = "AttachmentUploaded",
                Details = $"Uploaded {fileList.Count} attachment(s)",
                Timestamp = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
        }




        public async Task RejectAsync(int correspondenceId, int actorEmpCode, string reason, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("سبب الرفض مطلوب.");

            var item = await _db.Correspondences.FirstOrDefaultAsync(c => c.Id == correspondenceId, ct)
                ?? throw new InvalidOperationException("المعاملة غير موجودة.");

            //if (item.Status != CorrespondenceStatus.PendingApproval)
            //    throw new InvalidOperationException("يمكن رفض المعاملات المرفوعة للاعتماد فقط.");

            item.Status = CorrespondenceStatus.Rejected;
            item.CurrentAssignedEmpCode = item.CreatedByEmpCode;

            _db.CorrespondenceActions.Add(new CorrespondenceAction
            {
                CorrespondenceId = correspondenceId,
                FromEmpCode = actorEmpCode,
                ToEmpCode = item.CreatedByEmpCode,
                ActionType = RoutingActionType.ForReview,
                Instructions = $"مرفوض: {reason.Trim()}",
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
            await LogAuditAsync(correspondenceId, actorEmpCode, "Rejected", reason.Trim(), ct);
        }




        public async Task<bool> CanApproveByDelegationAsync(int empCode, SecurityClassification classification, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var needsConfidentialRight = classification >= SecurityClassification.Confidential;

            return await _db.DelegationRules
                .AsNoTracking()
                .AnyAsync(d => d.IsActive
                               && d.DelegateEmpCode == empCode
                               && d.StartDate <= now
                               && d.EndDate >= now
                               && (!needsConfidentialRight || d.CanApproveConfidential), ct);
        }




    }
}
