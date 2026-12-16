using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class CorrespondenceRelation
    {
        public int Id { get; set; }
        public int ParentCorrespondenceId { get; set; }
        public Correspondence ParentCorrespondence { get; set; } = null!;

        public int ChildCorrespondenceId { get; set; }
        public Correspondence ChildCorrespondence { get; set; } = null!;

        public string RelationType { get; set; } = "ReplyTo";
    }

}
