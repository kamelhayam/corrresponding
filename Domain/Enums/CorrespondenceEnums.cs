using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Enums
{
    public enum CorrespondenceDirection
    {
        Incoming = 1,       // وارد خارجي
        Outgoing = 2,       // صادر خارجي
        Internal = 3,       // مذكرة داخلية
        Circular = 4        // تعميم / منشور
    }

    public enum DiplomaticDocumentType
    {
        OfficialLetter = 1,         // خطاب رسمي
        NoteVerbale = 2,            // مذكرة شفوية
        Memorandum = 3,             // مذكرة دبلوماسية / إيضاحية
        DiplomaticCable = 4,        // برقية دبلوماسية
        FormalInvitation = 5,       // دعوة رسمية / إخطار اجتماع
        MeetingDocument = 6,        // وثيقة اجتماع / مشروع قرار
        Credentials = 7,            // أوراق اعتماد / تفويض
        InternalMemo = 8,           // مذكرة داخلية
        Circular = 9                // تعميم
    }

    public enum SecurityClassification
    {
        Public = 1,         // عام / مفتوح
        Restricted = 2,     // محدود / للعلم الداخلي
        Confidential = 3,   // سري
        TopSecret = 4       // سري للغاية / شخصي
    }

    public enum PriorityLevel
    {
        Normal = 1,         // عادي
        Urgent = 2,         // عاجل
        TopUrgent = 3       // عاجل جداً / فوراً
    }

    public enum CorrespondenceStatus
    {
        Draft = 1,              // مسودة
        Registered = 2,         // مقيد بالسجل العام
        UnderReview = 3,        // قيد المراجعة / التأشير
        InProgress = 4,         // قيد الإجراء
        PendingApproval = 5,    // بانتظار الاعتماد النهائي
        Approved = 6,           // معتمد
        Dispatched = 7,         // صادر / تم الإرسال
        Closed = 8,             // منتهي / محفوظ
        Rejected = 9            // مرفوض / معاد للتعديل
    }

    public enum RoutingActionType
    {
        ForInformation = 1,     // للاطلاع والحفظ
        ForReview = 2,          // للدراسة وإبداء الرأي
        ForAction = 3,          // لاتخاذ اللازم والعرض
        ForDirectReply = 4,     // للرد المباشر
        ForApproval = 5,        // للاعتماد
        ForTranslation = 6      // للترجمة المعتمدة
    }

    public enum OrganizationCategory
    {
        MemberStateMinistry = 1,        // وزارة بدولة عضو
        Embassy = 2,                    // سفارة
        Consulate = 3,                  // قنصلية
        PermanentMission = 4,           // مندوبية دائمة
        LeagueOfArabStates = 5,         // الأمانة العامة لجامعة الدول العربية
        SpecializedArabOrg = 6,         // منظمة عربية متخصصة
        InternationalOrg = 7,           // منظمة دولية / أممية
        GovernmentAuthority = 8,        // هيئة أو مؤسسة حكومية
        Other = 9
    }
}
