using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class DocumentTemplate
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public string NameAr { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string DescriptionAr { get; set; } = "";
        public string Direction { get; set; } = "Both"; // "Incoming" | "Outgoing" | "Internal" | "Both"
        public string StampLabel { get; set; } = "";
        public string StampColorHex { get; set; } = "#155b4b";
        public string DefaultGreeting { get; set; } = "تحية طيبة وبعد،";
        public string DefaultBody { get; set; } = "";
        public string DefaultClosing { get; set; } = "وتفضلوا بقبول فائق التحية والتقدير،";
        public bool IsActive { get; set; } = true;
    }
}
