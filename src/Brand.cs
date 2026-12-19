using System.Windows.Media.Imaging;

namespace Sonora
{
    internal static class Brand
    {
        internal static BitmapFrame Logo()
        {
            using (var stream = typeof(Brand).Assembly.GetManifestResourceStream("Sonora.Brand.png"))
            {
                var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                image.Freeze();
                return image;
            }
        }
    }
}
