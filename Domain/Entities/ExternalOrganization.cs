using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domain.Enums;
namespace Domain.Entities
{
    public class ExternalOrganization
    {
        public int Id { get; set; }
        public string NameAr { get; set; } = string.Empty;
        public string? NameEn { get; set; }
        public string? NameFr { get; set; }

        public OrganizationCategory Category { get; set; }
        public string? CountryCode { get; set; }
        public string? CountryNameAr { get; set; }
        public string? CountryNameEn { get; set; }

        public string? ProtocolSalutationAr { get; set; }
        public string? ProtocolSalutationEn { get; set; }
        public string? OfficialEmail { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; } = true;
    }

}
