namespace PDFtoImage; 

/// <summary> Contains all relevant information to render a PDF page into an image. </summary>
/// <param name="Dpi">The DPI scaling to use for rasterization of the PDF.</param>
/// <param name="Width">The width of the desired page. Use <see langword="null"/> if the original width should be used.</param>
/// <param name="Height">The height of the desired page. Use <see langword="null"/> if the original height should be used.</param>
/// <param name="WithAnnotations">Specifies whether annotations be rendered.</param>
/// <param name="WithFormFill">Specifies whether form filling will be rendered.</param>
/// <param name="WithAspectRatio">Specifies that <paramref name="Width"/> or <paramref name="Height"/> should be adjusted for aspect ratio (either one must be <see langword="null"/>).</param>
/// <param name="Rotation">Specifies the rotation at 90 degree intervals.</param>
/// <param name="AntiAliasing">Specifies which parts of the PDF should be anti-aliasing for rendering.</param>
/// <param name="BackgroundColor">Specifies the background color. Defaults to White.</param>
/// <param name="Bounds">Specifies the bounds for the page relative to <see cref="Conversion.GetPageSizes(string,string)"/>. This can be used for clipping (bounds inside of page) or additional margins (bounds outside of page). The bound units are relative to the PDF size (at 72 DPI).</param>
/// <param name="DpiRelativeToBounds">Specifies that <see cref="Dpi"/> and <see cref="WithAspectRatio"/> will be calculated relative to <see cref="Bounds"/> instead of the original PDF.</param>
/// <param name="Grayscale">Specifies that the PDF should be rendered in Grayscale mode.</param>
public record class RenderOptions
(
    int Dpi = 220, // The DPI scaling to use for rasterization of the PDF.
    int? Width = null, // The width of the desired page. 
    int? Height = null, // The height of the desired page. 
    bool WithAnnotations = false, // Specifies whether annotations be rendered.
    bool WithFormFill = false, // Specifies whether form filling will be rendered.
    bool WithAspectRatio = false, // Specifies that Width Height should be adjusted for aspect ratio.
    PdfRotation Rotation = PdfRotation.Rotate0, // Specifies the rotation at 90 degree intervals.
    PdfAntiAliasing AntiAliasing = PdfAntiAliasing.All, // Specifies which parts of the PDF should be anti-aliasing for rendering.
    RectangleF? Bounds = null, // Specifies the bounds for the page relative to <see cref="Conversion.GetPageSizes(string,string)"/>. This can be used for clipping 
    bool DpiRelativeToBounds = false, // Specifies that <see cref="Dpi"/> and <see cref="WithAspectRatio"/> will be calculated relative to <see cref="Bounds"/> instead of the original PDF.
    bool Grayscale = false // Specifies that the PDF should be rendered in Grayscale mode.
    )
{
#pragma warning disable CA2211 
    // Non-constant fields should not be visible
    public static RenderOptions Default = new();
#pragma warning restore CA2211 

    /// <summary> Constructs <see cref="RenderOptions"/> with default values. </summary>
    public RenderOptions() : 
        this(220, null, null, false, false, false, 
            PdfRotation.Rotate0, PdfAntiAliasing.All, 
            null, false, false) 
    { 
    }

    internal NativeMethods.FPDFRenderFlags GetRenderFlags()
    {
        NativeMethods.FPDFRenderFlags renderFlags = default;
        if (this.WithAnnotations)
        {
            renderFlags |= NativeMethods.FPDFRenderFlags.ANNOT;
        }

        if (this.Grayscale)
        {
            renderFlags |= NativeMethods.FPDFRenderFlags.GRAYSCALE;
        }

        if (!this.AntiAliasing.HasFlag(PdfAntiAliasing.Text))
        {
            renderFlags |= NativeMethods.FPDFRenderFlags.RENDER_NO_SMOOTHTEXT;
        }

        if (!this.AntiAliasing.HasFlag(PdfAntiAliasing.Images))
        {
            renderFlags |= NativeMethods.FPDFRenderFlags.RENDER_NO_SMOOTHIMAGE;
        }

        if (!this.AntiAliasing.HasFlag(PdfAntiAliasing.Paths))
        {
            renderFlags |= NativeMethods.FPDFRenderFlags.RENDER_NO_SMOOTHPATH;
        }

        return renderFlags;
    }
}