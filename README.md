# Lyt.PdfToImage

A .Net 11 desktop only C# wrapper around PDFium: Creates images from a PDF document for viewing purposes ONLY.

Provides images as BGRA 32 byte buffers and therefore has no dependency other than PDFium. 

# Credits

PDFium :  https://pdfium.googlesource.com/pdfium/ ( Apache 2 License ) 

PDFium Binaries : https://github.com/bblanchon/pdfium-binaries maintained by Benoît Blanchon ( MIT License ) 

Derivative work from PDFtoImage https://github.com/sungaila/PDFtoImage by David Sungaila ( MIT License ) 

# Notes

You will need to convert the raw bytes images to your UI framework requirements.
Example for Avalonia:

```csharp
    public static Bitmap ToAvaloniaBitmap(PdfFrame pdfFrame)
    {
        // Create an Avalonia Bitmap matching the exact dimensions of the provided Pdf Frame
        var pixelSize = new PixelSize(pdfFrame.Width, pdfFrame.Height);

        // Match Avalonia's native screen DPI (typically 96)
        var dpi = new Vector(96, 96);
        unsafe
        {
            fixed (byte* p = pdfFrame.Data)
            {
                IntPtr ptr = (IntPtr)p;
                return new Bitmap(
                    PixelFormat.Bgra8888, AlphaFormat.Opaque, data: ptr, pixelSize, dpi, stride: pdfFrame.Stride);
            } // Automatically unpinned here
        }
    }

```