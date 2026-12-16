using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class DelegationRule
    {
        public int Id { get; set; }
        public int DelegatorEmpCode { get; set; }
        public int DelegateEmpCode { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool CanApproveConfidential { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Reason { get; set; }
    }

}
