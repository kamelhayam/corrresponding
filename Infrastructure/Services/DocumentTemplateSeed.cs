using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
// غيّري السطر التالي إلى الـ namespace الحقيقي لكلاس corres
using Infrastructure.Persistence;
using Infrastructure.Data;

namespace Infrastructure.Persistence.Seed
{
    public static class DocumentTemplateSeed
    {
        public static List<DocumentTemplate> GetAll() => new()
        {
            new() { Id = 1,  Code = "CONGRATULATIONS",       NameAr = "تهنئة",              NameEn = "Congratulations",         DescriptionAr = "التهنئة بالمناسبات والترقيات",      Direction = "Outgoing", StampLabel = "تهنئة",        StampColorHex = "#155b4b", DefaultBody = "يسرّ المنظمة العربية للتنمية الإدارية أن تتقدم إليكم بأسمى آيات التهاني والتبريكات بمناسبة [المناسبة/الترقية]، متمنين لكم دوام التوفيق والسداد." },
            new() { Id = 2,  Code = "OFFICIAL_LETTER",       NameAr = "مخاطبة رسمية",       NameEn = "Official Letter",         DescriptionAr = "المراسلات الرسمية مع الجهات",       Direction = "Both",     StampLabel = "مخاطبة رسمية", StampColorHex = "#155b4b", DefaultBody = "بالإشارة إلى الموضوع أعلاه، نود إحاطة سيادتكم علمًا بأن [التفاصيل]." },
            new() { Id = 3,  Code = "INTERNAL_MEMO",         NameAr = "مذكرة داخلية",       NameEn = "Internal Memo",           DescriptionAr = "التواصل بين الإدارات",              Direction = "Internal", StampLabel = "مذكرة داخلية", StampColorHex = "#155b4b", DefaultBody = "بالإشارة إلى [المرجع/طلب رقم] بتاريخ [التاريخ]، برجاء التكرم بـ [الإجراء المطلوب]." },
            new() { Id = 4,  Code = "OFFICIAL_INVITATION",   NameAr = "دعوة رسمية",         NameEn = "Official Invitation",     DescriptionAr = "دعوات الاجتماعات والمؤتمرات",       Direction = "Outgoing", StampLabel = "دعوة رسمية",   StampColorHex = "#1e5f74", DefaultBody = "يتشرف المنظمة العربية للتنمية الإدارية بدعوة سيادتكم لحضور [اسم الفعالية/الاجتماع] المقرر عقده يوم [اليوم] الموافق [التاريخ] في [المكان/الرابط]." },
            new() { Id = 5,  Code = "APPRECIATION_LETTER",   NameAr = "شكر وتقدير",         NameEn = "Appreciation Letter",     DescriptionAr = "الشكر على التعاون والإنجاز",        Direction = "Outgoing", StampLabel = "شكر وتقدير",   StampColorHex = "#155b4b", DefaultBody = "تتقدم المنظمة العربية للتنمية الإدارية بخالص الشكر والتقدير إليكم على جهودكم المتميزة وتعاونكم المثمر في [الموضوع/المبادرة]." },
            new() { Id = 6,  Code = "CONDOLENCE_LETTER",     NameAr = "تعزية",              NameEn = "Condolence Letter",       DescriptionAr = "التعزية الرسمية",                   Direction = "Outgoing", StampLabel = "تعزية",        StampColorHex = "#374151", DefaultGreeting = "ببالغ الحزن والأسى،", DefaultBody = "تتقدم المنظمة العربية للتنمية الإدارية بخالص العزاء وصادق المواساة في وفاة المغفور له/لها بإذن الله [الاسم]، سائلين المولى عز وجل أن يتغمده/ها بواسع رحمته.", DefaultClosing = "إنا لله وإنا إليه راجعون." },
            new() { Id = 7,  Code = "APOLOGY_LETTER",        NameAr = "اعتذار رسمي",        NameEn = "Apology Letter",          DescriptionAr = "الاعتذار عن موقف أو تأخير",         Direction = "Outgoing", StampLabel = "اعتذار رسمي",  StampColorHex = "#9a3412", DefaultBody = "نود أن نعبر لكم عن خالص اعتذارنا عن [السبب/التأخير]، ونؤكد التزامنا باتخاذ الإجراءات اللازمة لمعالجة ذلك في أقرب وقت." },
            new() { Id = 8,  Code = "OFFICIAL_REQUEST",      NameAr = "طلب رسمي",           NameEn = "Official Request",        DescriptionAr = "طلب معلومات أو موافقات",            Direction = "Both",     StampLabel = "طلب رسمي",     StampColorHex = "#1d4ed8", DefaultBody = "نرجو من سيادتكم التكرم بالموافقة على / تزويدنا بـ [المعلومات أو الموافقة المطلوبة]، وذلك لأغراض [السبب]." },
            new() { Id = 9,  Code = "OFFICIAL_REPLY",        NameAr = "رد على خطاب",        NameEn = "Official Reply",          DescriptionAr = "الرد على المراسلات الواردة",        Direction = "Outgoing", StampLabel = "رد رسمي",      StampColorHex = "#155b4b", DefaultBody = "إشارة إلى خطابكم رقم [الرقم] بتاريخ [التاريخ] بشأن [الموضوع]، نود إفادتكم بأن [الرد]." },
            new() { Id = 10, Code = "ADMIN_CIRCULAR",        NameAr = "تعميم إداري",        NameEn = "Administrative Circular", DescriptionAr = "نشر تعليمات لجميع الإدارات",        Direction = "Internal", StampLabel = "تعميم إداري",  StampColorHex = "#b45309", DefaultBody = "يُرجى من كافة الإدارات والوحدات الالتزام بما يلي اعتبارًا من تاريخ [التاريخ]:\n1- [البند الأول]\n2- [البند الثاني]" },
            new() { Id = 11, Code = "OFFICIAL_NOTIFICATION", NameAr = "إخطار رسمي",         NameEn = "Official Notification",   DescriptionAr = "الإبلاغ بقرار أو إجراء",            Direction = "Both",     StampLabel = "إخطار رسمي",   StampColorHex = "#b45309", DefaultBody = "نود إخطاركم رسميًا بصدور القرار/الإجراء التالي: [التفاصيل]، وذلك اعتبارًا من تاريخ [التاريخ]." },
            new() { Id = 12, Code = "REMINDER_LETTER",       NameAr = "تذكير",              NameEn = "Reminder Letter",         DescriptionAr = "التذكير بموضوع سابق",               Direction = "Outgoing", StampLabel = "تذكير",        StampColorHex = "#d97706", DefaultBody = "نود تذكير سيادتكم بخطابنا السابق رقم [الرقم] بتاريخ [التاريخ] بشأن [الموضوع]، مع رجاء التكرم بالإفادة في أقرب وقت ممكن." },
            new() { Id = 13, Code = "FOLLOWUP_LETTER",       NameAr = "متابعة",             NameEn = "Follow-up Letter",        DescriptionAr = "متابعة طلب أو مراسلة",              Direction = "Both",     StampLabel = "متابعة",       StampColorHex = "#0369a1", DefaultBody = "متابعةً لطلبنا/مراسلتنا السابقة رقم [الرقم] بتاريخ [التاريخ] بشأن [الموضوع]، نرجو إفادتنا بآخر المستجدات." },
            new() { Id = 14, Code = "INQUIRY_LETTER",        NameAr = "استفسار",            NameEn = "Inquiry Letter",          DescriptionAr = "طلب توضيحات أو معلومات",            Direction = "Both",     StampLabel = "استفسار",      StampColorHex = "#0369a1", DefaultBody = "نرجو من سيادتكم التكرم بتوضيح النقاط التالية المتعلقة بـ [الموضوع]:\n- [الاستفسار الأول]\n- [الاستفسار الثاني]" },
            new() { Id = 15, Code = "OFFICIAL_STATEMENT",    NameAr = "إفادة رسمية",        NameEn = "Official Statement",      DescriptionAr = "تقديم إفادة أو توضيح",              Direction = "Both",     StampLabel = "إفادة رسمية",  StampColorHex = "#155b4b", DefaultBody = "تفيد المنظمة العربية للتنمية الإدارية بأن [نص الإفادة/التوضيح الرسمي]، وقد أُعدّت هذه الإفادة بناءً على طلب الجهة المعنية." },
            new() { Id = 16, Code = "NOMINATION_LETTER",     NameAr = "خطاب ترشيح",         NameEn = "Nomination Letter",       DescriptionAr = "ترشيح موظف لدورة أو لجنة",          Direction = "Outgoing", StampLabel = "ترشيح",        StampColorHex = "#155b4b", DefaultBody = "يسرّنا ترشيح السيد/السيدة [الاسم]، المسمى الوظيفي [الوظيفة]، للمشاركة في [الدورة/اللجنة] المقرر انعقادها في [التاريخ/المكان]." },
            new() { Id = 17, Code = "ASSIGNMENT_LETTER",     NameAr = "خطاب تكليف",         NameEn = "Assignment Letter",       DescriptionAr = "تكليف موظف بمهمة",                  Direction = "Internal", StampLabel = "تكليف",        StampColorHex = "#1e40af", DefaultBody = "بناءً على مقتضيات العمل، يُكلَّف السيد/السيدة [الاسم] بمهمة [وصف المهمة] وذلك خلال الفترة من [تاريخ البداية] إلى [تاريخ النهاية]." },
            new() { Id = 18, Code = "APPROVAL_LETTER",       NameAr = "خطاب اعتماد",        NameEn = "Approval Letter",         DescriptionAr = "اعتماد طلب أو إجراء",               Direction = "Both",     StampLabel = "معتمد",        StampColorHex = "#15803d", DefaultBody = "نود إفادتكم باعتماد الطلب/الإجراء المقدم بتاريخ [التاريخ] والمتعلق بـ [الموضوع]، وذلك وفقًا للشروط والضوابط المعمول بها." },
            new() { Id = 19, Code = "REJECTION_LETTER",      NameAr = "خطاب رفض",           NameEn = "Rejection Letter",        DescriptionAr = "رفض طلب مع توضيح السبب",            Direction = "Both",     StampLabel = "مرفوض",        StampColorHex = "#b91c1c", DefaultBody = "بعد دراسة الطلب المقدم من قبلكم بتاريخ [التاريخ] بشأن [الموضوع]، نأسف لإبلاغكم بعدم الموافقة وذلك للأسباب التالية: [توضيح السبب]." },
            new() { Id = 20, Code = "COOPERATION_LETTER",    NameAr = "خطاب تعاون",         NameEn = "Cooperation Letter",      DescriptionAr = "التنسيق والتعاون مع الجهات",        Direction = "Outgoing", StampLabel = "تعاون وتنسيق", StampColorHex = "#155b4b", DefaultBody = "انطلاقًا من حرص المنظمة العربية للتنمية الإدارية على تعزيز الشراكة والتعاون مع جهتكم الموقرة، نود التنسيق بشأن [مجال التعاون]." },
            new() { Id = 21, Code = "MEETING_REQUEST",       NameAr = "طلب اجتماع",         NameEn = "Meeting Request",         DescriptionAr = "طلب عقد اجتماع",                    Direction = "Both",     StampLabel = "طلب اجتماع",   StampColorHex = "#0369a1", DefaultBody = "نرجو التكرم بتحديد موعد مناسب لعقد اجتماع لمناقشة [جدول الأعمال]، ونقترح أن يكون يوم [اليوم] الموافق [التاريخ] الساعة [الوقت]." },
            new() { Id = 22, Code = "MEETING_MINUTES",       NameAr = "محضر اجتماع",        NameEn = "Meeting Minutes",         DescriptionAr = "توثيق القرارات والتوصيات",          Direction = "Internal", StampLabel = "محضر اجتماع",  StampColorHex = "#155b4b", DefaultBody = "عُقد اجتماع [اسم الاجتماع] يوم [اليوم] الموافق [التاريخ] بحضور [الأسماء]، وقد تم التوصل إلى القرارات والتوصيات التالية:\n1- [القرار الأول]" },
            new() { Id = 23, Code = "REFERRAL_LETTER",       NameAr = "خطاب إحالة",         NameEn = "Referral Letter",         DescriptionAr = "إحالة موضوع إلى جهة مختصة",         Direction = "Both",     StampLabel = "إحالة",        StampColorHex = "#4f46e5", DefaultBody = "نُحيل إلى سيادتكم الموضوع المشار إليه أعلاه والمتعلق بـ [التفاصيل] للاطلاع واتخاذ ما ترونه مناسبًا حسب الاختصاص." },
            new() { Id = 24, Code = "COMPLAINT_LETTER",      NameAr = "خطاب شكوى",          NameEn = "Complaint Letter",        DescriptionAr = "تقديم شكوى رسمية",                  Direction = "Incoming", StampLabel = "شكوى رسمية",   StampColorHex = "#b91c1c", DefaultBody = "نود التقدم بشكوى رسمية بشأن [موضوع الشكوى] الذي وقع بتاريخ [التاريخ]، نرجو التحقيق في الموضوع واتخاذ الإجراء اللازم." },
            new() { Id = 25, Code = "COMPLAINT_RESPONSE",    NameAr = "رد على شكوى",        NameEn = "Complaint Response",      DescriptionAr = "معالجة الشكاوى والرد عليها",        Direction = "Outgoing", StampLabel = "رد على شكوى",  StampColorHex = "#155b4b", DefaultBody = "إشارة إلى الشكوى الواردة بتاريخ [التاريخ] بشأن [الموضوع]، نود إفادتكم بأنه تم فحص الشكوى واتخاذ الإجراء التالي: [الإجراء]." },
            new() { Id = 26, Code = "CONFIRMATION_LETTER",   NameAr = "خطاب تأكيد",         NameEn = "Confirmation Letter",     DescriptionAr = "تأكيد حضور أو اتفاق",               Direction = "Both",     StampLabel = "تأكيد",        StampColorHex = "#15803d", DefaultBody = "نؤكد لسيادتكم رسميًا [حضورنا/موافقتنا على الاتفاق] الخاص بـ [الموضوع] والمقرر بتاريخ [التاريخ]." },
            new() { Id = 27, Code = "AUTHORIZATION_LETTER",  NameAr = "خطاب تفويض",         NameEn = "Authorization Letter",    DescriptionAr = "تفويض شخص أو جهة",                  Direction = "Both",     StampLabel = "تفويض",        StampColorHex = "#6d28d9", DefaultBody = "تفوّض المنظمة العربية للتنمية الإدارية السيد/السيدة [الاسم] (رقم الهوية/الوظيفة: [البيان]) للقيام بـ [نطاق التفويض] وذلك خلال الفترة [الفترة]." },
            new() { Id = 28, Code = "ANNOUNCEMENT_LETTER",   NameAr = "خطاب تنويه",         NameEn = "Announcement Letter",     DescriptionAr = "التنويه عن حدث أو تغيير",           Direction = "Both",     StampLabel = "تنويه",        StampColorHex = "#d97706", DefaultBody = "نود التنويه عن [الحدث/التغيير] المقرر تطبيقه اعتبارًا من [التاريخ]، وذلك حرصًا على إحاطة جميع المعنيين علمًا." },
            new() { Id = 29, Code = "DOCUMENT_REQUEST",      NameAr = "خطاب طلب مستندات",   NameEn = "Document Request",        DescriptionAr = "طلب أوراق أو وثائق",                Direction = "Both",     StampLabel = "طلب مستندات",  StampColorHex = "#0369a1", DefaultBody = "نرجو من سيادتكم التكرم بموافاتنا بالمستندات والوثائق التالية لاستكمال إجراءات [الموضوع]:\n1- [المستند الأول]\n2- [المستند الثاني]" },
            new() { Id = 30, Code = "COVER_LETTER",          NameAr = "خطاب إرسال مرفقات",  NameEn = "Cover Letter",            DescriptionAr = "إرسال مستندات إلى جهة",             Direction = "Outgoing", StampLabel = "إرسال مرفقات", StampColorHex = "#155b4b", DefaultBody = "نرفق لسيادتكم طيّ هذا الخطاب المستندات التالية الخاصة بـ [الموضوع]:\n1- [المرفق الأول]\n2- [المرفق الثاني]" },
        };

        public static async Task EnsureSeededAsync(CorrespondenceDbContext db)
        {
            if (await db.DocumentTemplates.AnyAsync())
                return;

            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                    await conn.OpenAsync();

                await using var tx = await db.Database.BeginTransactionAsync();

                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT [dbo].[DocumentTemplates] ON;");
                db.DocumentTemplates.AddRange(GetAll());
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT [dbo].[DocumentTemplates] OFF;");

                await tx.CommitAsync();
            });
        }
    }
}