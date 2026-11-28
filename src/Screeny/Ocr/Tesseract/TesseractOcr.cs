using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Screeny.Ocr.Tesseract;

internal static class TesseractOcr
{
    internal static Task<OcrLayout> RecognizeAsync(BitmapSource image, TesseractModels models)
        => Task.Run(async () =>
        {
            await models.VerifyInstalledAsync().ConfigureAwait(false);
            return Recognize(image, models.Folder);
        });

    internal static void CheckRuntime() => _ = Native.Version();

    private static OcrLayout Recognize(BitmapSource image, string modelFolder)
    {
        int width = image.PixelWidth;
        int height = image.PixelHeight;
        var gray = new FormatConvertedBitmap(image, PixelFormats.Gray8, null, 0);
        var pixels = new byte[checked(width * height)];
        gray.CopyPixels(pixels, width, 0);

        var api = Native.Create();
        if (api == 0) throw new InvalidOperationException("Tesseract creation failed.");
        try
        {
            if (Native.Init(api, ModelPath(modelFolder), "eng+rus", Native.LstmOnly) != 0)
                throw new InvalidOperationException("Tesseract model initialization failed.");
            Native.SetPageSegMode(api, Native.AutoPageSegmentation);
            Native.SetImage(api, pixels, width, height, 1, width);
            Native.SetSourceResolution(api, 96);
            if (Native.Recognize(api, 0) != 0)
                throw new InvalidOperationException("Tesseract recognition failed.");
            return ReadLayout(api);
        }
        finally { Native.Delete(api); }
    }

    private static string ModelPath(string folder)
    {
        // The manifest opts into UTF-8 on Windows 10 1903 and later. The older
        // Windows builds use their ANSI code page, so prefer a DOS path there.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)) return folder;

        var shortPath = new StringBuilder(folder.Length + 1);
        uint length = Native.GetShortPathName(folder, shortPath, (uint)shortPath.Capacity);
        return length > 0 && length < shortPath.Capacity ? shortPath.ToString() : folder;
    }

    private static OcrLayout ReadLayout(nint api)
    {
        var iterator = Native.GetIterator(api);
        if (iterator == 0) return OcrLayout.Empty;

        var lines = new List<OcrLine>();
        var words = new List<OcrWord>();
        void FinishLine()
        {
            if (words.Count == 0) return;
            lines.Add(new OcrLine(words.ToArray(), string.Join(" ", words.Select(w => w.Text))));
            words.Clear();
        }

        try
        {
            var page = Native.GetPageIterator(iterator);
            do
            {
                if (Native.IsAtBeginningOf(page, Native.TextLine) != 0) FinishLine();
                if (ReadWord(iterator, page) is { } word) words.Add(word);
            } while (Native.Next(iterator, Native.Word) != 0);
            FinishLine();
            return new OcrLayout(lines);
        }
        finally { Native.DeleteIterator(iterator); }
    }

    private static OcrWord? ReadWord(nint iterator, nint page)
    {
        if (Native.BoundingBox(page, Native.Word, out int left, out int top, out int right, out int bottom) == 0
            || right <= left || bottom <= top)
            return null;

        var text = Native.GetText(iterator, Native.Word);
        if (text == 0) return null;
        try
        {
            var value = Marshal.PtrToStringUTF8(text)?.Trim();
            return string.IsNullOrEmpty(value) ? null : new OcrWord(value, new Rect(left, top, right - left, bottom - top));
        }
        finally { Native.DeleteText(text); }
    }

    private static class Native
    {
        private const string Library = "tesseract55.dll";
        private const CallingConvention Cdecl = CallingConvention.Cdecl;
        private const DllImportSearchPath SearchPaths = DllImportSearchPath.AssemblyDirectory
            | DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.SafeDirectories;
        internal const int LstmOnly = 1;
        internal const int AutoPageSegmentation = 3;
        internal const int TextLine = 2;
        internal const int Word = 3;

        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessVersion", ExactSpelling = true)]
        internal static extern nint Version();
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPICreate", ExactSpelling = true)]
        internal static extern nint Create();
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPIDelete", ExactSpelling = true)]
        internal static extern void Delete(nint api);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPIInit2", ExactSpelling = true,
            CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        internal static extern int Init(nint api, string dataPath, string languages, int mode);
        [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", ExactSpelling = true, CharSet = CharSet.Unicode)]
        internal static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint size);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPISetPageSegMode", ExactSpelling = true)]
        internal static extern void SetPageSegMode(nint api, int mode);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPISetImage", ExactSpelling = true)]
        internal static extern void SetImage(nint api, byte[] data, int width, int height, int bytesPerPixel, int stride);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPISetSourceResolution", ExactSpelling = true)]
        internal static extern void SetSourceResolution(nint api, int ppi);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPIRecognize", ExactSpelling = true)]
        internal static extern int Recognize(nint api, nint monitor);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessBaseAPIGetIterator", ExactSpelling = true)]
        internal static extern nint GetIterator(nint api);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessResultIteratorDelete", ExactSpelling = true)]
        internal static extern void DeleteIterator(nint iterator);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessResultIteratorGetPageIteratorConst", ExactSpelling = true)]
        internal static extern nint GetPageIterator(nint iterator);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessPageIteratorIsAtBeginningOf", ExactSpelling = true)]
        internal static extern int IsAtBeginningOf(nint page, int level);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessPageIteratorBoundingBox", ExactSpelling = true)]
        internal static extern int BoundingBox(nint page, int level, out int left, out int top, out int right, out int bottom);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessResultIteratorGetUTF8Text", ExactSpelling = true)]
        internal static extern nint GetText(nint iterator, int level);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessDeleteText", ExactSpelling = true)]
        internal static extern void DeleteText(nint text);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, CallingConvention = Cdecl, EntryPoint = "TessResultIteratorNext", ExactSpelling = true)]
        internal static extern int Next(nint iterator, int level);
    }
}
