using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;

namespace CctvStudio.Services;

/// <summary>نویسندهٔ سادهٔ PDF: هر صفحه یک تصویر JPEG تمام‌صفحه (DCTDecode). بدون وابستگی خارجی.</summary>
public static class PdfWriter
{
    public static void WriteImagePages(string path, IList<byte[]> jpegPages, double widthPt, double heightPt)
    {
        using var fs = File.Create(path);
        var offsets = new List<long>();
        var sb = new StringBuilder();
        void W(string s) { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }
        void WBytes(byte[] b) => fs.Write(b, 0, b.Length);

        W("%PDF-1.4\n%âãÏÓ\n");
        int n = jpegPages.Count;
        // object numbering: 1 catalog, 2 pages, then per page: page, contents, image
        var objOffset = new Dictionary<int, long>();
        void BeginObj(int id) { objOffset[id] = fs.Position; W($"{id} 0 obj\n"); }
        void EndObj() => W("\nendobj\n");

        BeginObj(1); W("<< /Type /Catalog /Pages 2 0 R >>"); EndObj();
        var kids = new StringBuilder();
        for (int i = 0; i < n; i++) kids.Append($"{3 + i * 3} 0 R ");
        BeginObj(2); W($"<< /Type /Pages /Kids [ {kids}] /Count {n} >>"); EndObj();

        for (int i = 0; i < n; i++)
        {
            int pageId = 3 + i * 3, contId = pageId + 1, imgId = pageId + 2;
            var jpeg = jpegPages[i];
            // ابعاد تصویر را از هدر JPEG/SOF می‌خوانیم
            GetJpegSize(jpeg, out int iw, out int ih);

            BeginObj(pageId);
            W($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {widthPt:0.##} {heightPt:0.##}] /Resources << /XObject << /Im0 {imgId} 0 R >> /ProcSet [/PDF /ImageC] >> /Contents {contId} 0 R >>");
            EndObj();

            string content = $"q {widthPt:0.##} 0 0 {heightPt:0.##} 0 0 cm /Im0 Do Q";
            BeginObj(contId);
            W($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
            EndObj();

            BeginObj(imgId);
            W($"<< /Type /XObject /Subtype /Image /Width {iw} /Height {ih} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
            WBytes(jpeg);
            W("\nendstream");
            EndObj();
        }

        // اطلاعات سند: سازندهٔ خروجی به‌صورت ثابت CctvStudio است
        int infoId = 3 + n * 3;
        BeginObj(infoId);
        W($"<< /Producer (CctvStudio {Brand.Version}) /Creator (CctvStudio) /Title (CctvStudio - CCTV Layout Report) >>");
        EndObj();

        long xref = fs.Position;
        int count = infoId + 1;
        W($"xref\n0 {count}\n0000000000 65535 f \n");
        for (int id = 1; id < count; id++)
            W($"{objOffset[id]:0000000000} 00000 n \n");
        W($"trailer\n<< /Size {count} /Root 1 0 R /Info {infoId} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }

    private static void GetJpegSize(byte[] d, out int w, out int h)
    {
        w = h = 0;
        int i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF) { i++; continue; }
            byte m = d[i + 1];
            if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { i += 2; continue; }
            int len = (d[i + 2] << 8) | d[i + 3];
            if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
            {
                h = (d[i + 5] << 8) | d[i + 6];
                w = (d[i + 7] << 8) | d[i + 8];
                return;
            }
            i += 2 + len;
        }
    }

    public static byte[] ToJpeg(System.Drawing.Image img, long quality = 90)
    {
        using var ms = new MemoryStream();
        var enc = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
        var ep = new System.Drawing.Imaging.EncoderParameters(1);
        ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
        img.Save(ms, enc, ep);
        return ms.ToArray();
    }
}
