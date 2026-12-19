using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RamadanCompanion.Models
{
    public class FastMissReason
    {
        public byte FastMissReasonId { get; set; }
        public string? NameAr { get; set; }
        public string? NameEn { get; set; }

        // الإنكليزية إن وُجدت، وإلا العربية
        public string DisplayName =>
            !RamadanCompanion.Services.LanguageService.Instance.IsArabic && !string.IsNullOrEmpty(NameEn) ? NameEn : NameAr ?? string.Empty;
    }
}
