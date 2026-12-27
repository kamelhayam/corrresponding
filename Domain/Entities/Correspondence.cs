using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Domain.Enums;
namespace Domain.Entities
{
    public class Correspondence
    {
        public int Id { get; set; }

        public int? ParentCorrespondenceId { get; set; }
        public Correspondence? ParentCorrespondence { get; set; }

        // الترقيم الموحد والمرجعي
        public string ReferenceNumber { get; set; } = string.Empty;      // مثل: IN-2026-0001 أو OUT-2026-0001 أو NV-2026-0001
        public string? ExternalReferenceNumber { get; set; }             // رقم خطاب الجهة المرسلة
        public DateTime? ExternalLetterDate { get; set; }                // تاريخ خطاب الجهة المرسلة

        // التصنيف والنوع
        public CorrespondenceDirection Direction { get; set; }
        public DiplomaticDocumentType DocumentType { get; set; }
        public SecurityClassification Classification { get; set; } = SecurityClassification.Public;
        public PriorityLevel Priority { get; set; } = PriorityLevel.Normal;
        public CorrespondenceStatus Status { get; set; } = CorrespondenceStatus.Draft;


        // قالب المراسلة والختم الرسمي
        public int? DocumentTemplateId { get; set; }
        public DocumentTemplate? DocumentTemplate { get; set; }
        public string? StampText { get; set; }

        // المحتوى متعدد اللغات (عربي / إنجليزي / فرنسي)
        public string Language { get; set; } = "ar";                     // ar, en, fr
        public string SubjectAr { get; set; } = string.Empty;
        public string? SubjectEn { get; set; }
        public string? SubjectFr { get; set; }
        public string? Summary { get; set; }
        public string? BodyHtml { get; set; }                            // نص الخطاب الرسمي عند الإنشاء الإلكتروني

        // تعليمات التداول الدبلوماسي والحفظ
        public string? HandlingCaveats { get; set; }                     // مثل: شخصي / للمرسل إليه فقط / لا يُنسخ
        public int? RetentionYears { get; set; }                         // مدة الحفظ بالسنوات (null = حفظ دائم)
        public bool IsPermanentArchive { get; set; }

        // المرسل والمستلم الخارجي
        public int? ExternalOrganizationId { get; set; }
        public ExternalOrganization? ExternalOrganization { get; set; }
        public string? ExternalContactPerson { get; set; }               // اسم/صفة المسؤول في الجهة الخارجية

        // المالك الحالي داخل المنظمة (مرتبط بـ Empcode و DeptId)
        public int? OriginDepartmentId { get; set; }
        public int? CurrentDepartmentId { get; set; }
        public int? CurrentAssignedEmpCode { get; set; }

        // التواريخ والاعتماد والتسليم
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public int CreatedByEmpCode { get; set; }
        public DateTime? DueDate { get; set; }                           // موعد الاستحقاق (SLA)
        public DateTime? ApprovedAt { get; set; }
        public int? ApprovedByEmpCode { get; set; }
        public DateTime? DispatchedAt { get; set; }
        public string? DispatchMethod { get; set; }                      // بريد دبلوماسي / تسليم باليد / بريد إلكتروني
        public string? VerificationQrToken { get; set; }                 // رمز التحقق للطباعة والباركود

        // العلاقات
        public ICollection<CorrespondenceAction> Actions { get; set; } = new List<CorrespondenceAction>();
        public ICollection<CorrespondenceAttachment> Attachments { get; set; } = new List<CorrespondenceAttachment>();
        public ICollection<CorrespondenceRecipient> Recipients { get; set; } = new List<CorrespondenceRecipient>();
        public ICollection<CorrespondenceRelation> ParentRelations { get; set; } = new List<CorrespondenceRelation>();
        public ICollection<CorrespondenceRelation> ChildRelations { get; set; } = new List<CorrespondenceRelation>();
    }



    
}
