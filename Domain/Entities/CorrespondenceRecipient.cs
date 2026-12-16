using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class CorrespondenceRecipient
    {
        public int Id { get; set; }
        public int CorrespondenceId { get; set; }
        public Correspondence Correspondence { get; set; } = null!;

        public bool IsCopyTo { get; set; }
        public int? ExternalOrganizationId { get; set; }
        public ExternalOrganization? ExternalOrganization { get; set; }
        public int? InternalDepartmentId { get; set; }
        public int? InternalEmpCode { get; set; }

        public bool IsAcknowledged { get; set; }
        public DateTime? AcknowledgedAt { get; set; }
    }

}
