using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class CorrespondenceSequence
    {

        public int Id { get; set; }
        public int Year { get; set; }
        public string Prefix { get; set; } = string.Empty; // IN, OUT, INT, NV, CIR
        public int LastNumber { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}
