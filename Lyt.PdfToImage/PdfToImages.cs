namespace PDFtoImage;

/// <summary> Provides methods to render PDFs into images. </summary>
public static class PdfToImages
{
    /// <summary> Returns the page count of a given PDF. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <returns>The page count of the given PDF.</returns>
    public static int GetPageCount(this Stream pdfStream, bool leaveOpen = false, string? password = null)
    {
        using var pdfDocument = PdfDocument.Load(pdfStream, password, !leaveOpen);
        return pdfDocument.PageSizes.Count;
    }

    /// <summary> Returns the sizes of all PDF pages. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <returns>The page sizes containing width and height.</returns>
    public static IList<SizeF> GetPageSizes(this Stream pdfStream, bool leaveOpen = false, string? password = null)
    {
        using var pdfDocument = PdfDocument.Load(pdfStream, password, !leaveOpen);
        return pdfDocument.PageSizes.ToList().AsReadOnly();
    }

    /// <summary> Returns the PDF page size for a given page number. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="page">The specific page to query the size for.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <returns>The page size containing width and height.</returns>
    public static SizeF GetPageSize(this Stream pdfStream, Index page = default, bool leaveOpen = false, string? password = null)
    {
        using var pdfDocument = PdfDocument.Load(pdfStream, password, !leaveOpen);
        var pageCount = pdfDocument.PageSizes.Count;
        var offset = page.GetOffset(pageCount);

        if (offset < 0 || offset >= pageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(page), $"The page number must be between 0 and {pageCount - 1}. The PDF has {pageCount} pages in total.");
        }

        return pdfDocument.PageSizes[offset];
    }

    /// <summary> Renders a single page of a given PDF into an image. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="page">The specific page to be converted.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <param name="options">Additional options for PDF rendering.</param>
    /// <returns>The rendered PDF page as an image.</returns>
    public static SKBitmap SingleImage(this Stream pdfStream, Index page = default, bool leaveOpen = false, string? password = null, RenderOptions? options = null)
    {
        options ??= RenderOptions.Default;
        SKBitmap? bitmap = null;
        try
        {
            using var pdfDocument = PdfDocument.Load(pdfStream, password, !leaveOpen);
            var pageCount = pdfDocument.PageSizes.Count;
            var offset = page.GetOffset(pageCount);

            if (offset < 0 || offset >= pageCount)
            {
                throw new ArgumentOutOfRangeException(nameof(page), $"The page number must be between 0 and {pageCount - 1}. The PDF has {pageCount} pages in total.");
            }

            return Render(pdfDocument, offset, options);
        }
        catch
        {
            // Ownership only reaches the caller after document cleanup succeeds.
            bitmap?.Dispose();
            throw;
        }
    }

    /// <summary> Renders all pages of a given PDF into images. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <param name="options">Additional options for PDF rendering.</param>
    /// <returns>The rendered PDF pages as images.</returns>
    public static List<SKBitmap> AllImages(this Stream pdfStream, bool leaveOpen = false, string? password = null, RenderOptions? options = null)
    {
        options ??= RenderOptions.Default;
        using var pdfDocument = PdfDocument.Load(pdfStream, password, disposeStream: false);
        int pageCount = pdfDocument.PageSizes.Count;
        var bitmaps = new List<SKBitmap>();
        for (int page = 0; page < pageCount; page++)
        {
            var bitmap = Render(pdfDocument, page, options);
            bitmaps.Add(bitmap);
        }

        return bitmaps;
    }

    /// <summary> Renders all pages of a given PDF into images. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <param name="options">Additional options for PDF rendering.</param>
    /// <returns>The rendered PDF pages as images.</returns>
    public static async IAsyncEnumerable<SKBitmap> AllImagesAsync(this Stream pdfStream, bool leaveOpen = false, string? password = null, RenderOptions? options = null)
    {
        options ??= RenderOptions.Default;
        using var pdfDocument = PdfDocument.Load(pdfStream, password, disposeStream: false);
        int pageCount = pdfDocument.PageSizes.Count;
        for (int page = 0; page < pageCount; page++)
        {
            var bitmap = Render(pdfDocument, page, options);
            yield return bitmap;
        }
    }

    /// <summary> Renders a selection of pages of a given PDF into images. </summary>
    /// <param name="pdfStream">The PDF as a stream.</param>
    /// <param name="pages">The specific pages to be converted.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the <paramref name="pdfStream"/> open after the PDF document is loaded; otherwise, <see langword="false"/>.</param>
    /// <param name="password">The password for opening the PDF. Use <see langword="null"/> if no password is needed.</param>
    /// <param name="options">Additional options for PDF rendering.</param>
    /// <returns>The rendered PDF pages as images.</returns>
    public static List<SKBitmap> SelectedImages(this Stream pdfStream, IEnumerable<int> pages, bool leaveOpen = false, string? password = null, RenderOptions? options = null)
    {
        options ??= RenderOptions.Default;
        using var ownedStream = leaveOpen ? null : pdfStream;
        var validatedPages = pages.ToArray();
        using var pdfDocument = PdfDocument.Load(pdfStream, password, disposeStream: false);
        var pageCount = pdfDocument.PageSizes.Count;

        if (validatedPages.Any(p => p < 0 || p >= pageCount))
        {
            throw new ArgumentOutOfRangeException(nameof(pages), $"The page numbers must be between 0 and {pageCount - 1}. The PDF has {pageCount} pages in total.");
        }

        var bitmaps = new List<SKBitmap>();
        foreach (int page in validatedPages)
        {
            var bitmap = Render(pdfDocument, page, options);
            bitmaps.Add(bitmap);
        }

        return bitmaps;
    }

    private static SKBitmap Render(this PdfDocument pdfDocument, int page, RenderOptions options)
    {
        NativeMethods.FPDFRenderFlags renderFlags = PdfDocument.GetRenderFlags(options); 
        return pdfDocument.Render(
                page,
                options.Width,
                options.Height,
                options.Dpi,
                options.Dpi,
                options.Rotation,
                renderFlags,
                options.WithFormFill,
                options.BackgroundColor ?? SKColors.White,
                options.Bounds,
                options.UseTiling,
                options.WithAspectRatio,
                options.DpiRelativeToBounds);
    }
}