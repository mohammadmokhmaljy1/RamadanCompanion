using System.Globalization;
using System.Resources;

namespace RamadanCompanion.Resources
{
    // الصنف الذي يمثّل ملفات Strings.resx و Strings.ar.resx.
    // WPFLocalizeExtension يبحث عن صنف باسم RamadanCompanion.Resources.Strings فيه خاصية ResourceManager ثابتة،
    // وبدونه لا يجد القاموس ويعرض «Key: ...» بدل النص. (Visual Studio يولّد هذا الصنف عادةً في Strings.Designer.cs)
    public static class Strings
    {
        private static ResourceManager? _resourceManager;

        public static ResourceManager ResourceManager =>
            _resourceManager ??= new ResourceManager("RamadanCompanion.Resources.Strings", typeof(Strings).Assembly);

        public static CultureInfo? Culture { get; set; }
    }
}
