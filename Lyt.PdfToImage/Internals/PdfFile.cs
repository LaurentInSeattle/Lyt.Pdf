namespace PDFtoImage.Internals;

internal sealed class PdfFile : IDisposable
{
    private IntPtr document;
    private IntPtr form;
    private bool disposed;

    // PDFium retains the FPDF_FORMFILLINFO pointer until the form handle is closed.
    private IntPtr formFillInfoPtr;
    private readonly int id;
    private MemoryStream? memoryStream;
    private readonly bool disposeStream;

    // Keep the availability provider, its native FPDF_FILEACCESS storage and the
    // StreamManager registration alive until the document has been closed. Availability-backed
    // PDFium parsing may continue to use the file-access callbacks while the document is alive.
    private IntPtr availabityProvider;
    private IntPtr fileAccessState;

    public PdfFile(MemoryStream stream, string? password, bool disposeStream)
    {
        this.memoryStream = stream;
        this.disposeStream = disposeStream;

        try
        {
            if (!this.memoryStream.CanRead)
            {
                throw new ArgumentException("The given stream does not support reading.", nameof(stream));
            }

            if (!this.memoryStream.CanSeek)
            {
                throw new ArgumentException("The given stream does not support seeking.", nameof(stream));
            }

            // Read Length only once. Besides validating the stream, this exact value is passed
            // to FPDF_FILEACCESS so custom streams cannot report a different length later.
            long length = this.memoryStream.Length;

            if (length > uint.MaxValue)
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    throw new NotSupportedException("PDF streams larger than 4 GiB cannot be accessed on Windows. This is a technical limitation of PDFium's FPDF_FILEACCESS API.");
                }

                if (IntPtr.Size == 4)
                {
                    throw new NotSupportedException("PDF streams larger than 4 GiB are not supported on 32-bit platforms.");
                }
            }

            PdfLibrary.EnsureLoaded();
            this.id = StreamManager.Register(stream);
            this.availabityProvider = NativeMethods.Avail_Create(length, this.id, out this.fileAccessState);
            if (this.availabityProvider == IntPtr.Zero)
            {
                throw new PdfUnknownException();
            }

            // Give PDFium's availability parser one document pass before opening it.
            // PDFtoImage only exposes a complete seekable stream, so IsDataAvail always reports
            // requested ranges as present and download hints cannot cause additional data to
            // arrive. Keep GetDocument() as the conclusive open/error operation.
            _ = NativeMethods.Avail_IsDocAvail(this.availabityProvider);
            this.document = NativeMethods.Avail_GetDocument(this.availabityProvider, password, out var error);
            if (this.document == IntPtr.Zero)
            {
                throw PdfException.CreateException(error) ?? new PdfUnknownException();
            }

            // Let the same availability context process form-related data before initializing
            // the form-fill environment. PDF_FORM_NOTEXIST is a normal result, and there is no
            // download cycle to drive because the complete stream is already available.
            _ = NativeMethods.Avail_IsFormAvail(this.availabityProvider);
            (this.form, this.formFillInfoPtr) = CreateFormEnvironment(this.document);
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    private static unsafe (IntPtr form, IntPtr formFillInfoPtr) CreateFormEnvironment(IntPtr document)
    {
        var ffi = new NativeMethods.FPDF_FORMFILLINFO(1);
        nint formFillInfoPtr = Marshal.AllocHGlobal(sizeof(NativeMethods.FPDF_FORMFILLINFO));
        try
        {
            *(NativeMethods.FPDF_FORMFILLINFO*)formFillInfoPtr = ffi;
            nint form = NativeMethods.Doc_InitFormFillEnvironment(document, formFillInfoPtr);
            if (form == IntPtr.Zero)
            {
                throw new PdfUnknownException();
            }

            return (form, formFillInfoPtr);
        }
        catch
        {
            Marshal.FreeHGlobal(formFillInfoPtr);
            throw;
        }
    }

    private static void DestroyFormEnvironment(ref IntPtr form, ref IntPtr formFillInfoPtr)
    {
        try
        {
            if (form != IntPtr.Zero)
            {
                NativeMethods.Doc_ExitFormFillEnvironment(form);
                form = IntPtr.Zero;
            }
        }
        finally
        {
            if (formFillInfoPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(formFillInfoPtr);
                formFillInfoPtr = IntPtr.Zero;
            }
        }
    }

    public void RenderPDFPageToBitmap(
        int pageNumber, IntPtr bitmapHandle, int boundsOriginX, int boundsOriginY, int boundsWidth, int boundsHeight,
        int rotate, NativeMethods.FPDFRenderFlags flags, bool renderFormFill)
    {
        this.ThrowIfDisposed();
        using PageData pageData = new(this, pageNumber);
        NativeMethods.RenderPageBitmap(bitmapHandle, pageData.Page, boundsOriginX, boundsOriginY, boundsWidth, boundsHeight, rotate, flags);
        if (renderFormFill)
        {
            NativeMethods.RemoveFormFieldHighlight(this.form);
            NativeMethods.FFLDraw(this.form, bitmapHandle, pageData.Page, boundsOriginX, boundsOriginY, boundsWidth, boundsHeight, rotate, flags);
        }
    }

    public int GetPageCount()
    {
        this.ThrowIfDisposed();
        return NativeMethods.GetPageCount(this.document);
    }

    public SizeF GetPDFDocInfo(int pageNumber)
    {
        this.ThrowIfDisposed();
        this.ResolvePage(pageNumber);
        if (NativeMethods.GetPageSizeByIndex(this.document, pageNumber, out double width, out double height))
        {
            return new SizeF((float)width, (float)height);
        }

        throw new PdfPageNotFoundException();
    }

    private IntPtr LoadPage(int pageNumber)
    {
        this.ResolvePage(pageNumber);
        nint page = NativeMethods.LoadPage(this.document, pageNumber, out var error);
        if (page != IntPtr.Zero)
        {
            return page;
        }

        throw PdfException.CreateException(error) ?? new PdfUnknownException();
    }

    // Run the page-availability pass before the regular page APIs. For problematic linearized
    // PDFs this lets PDFium process availability metadata that can make pages reachable even when
    // the normal /Pages walk cannot resolve them. Because the full stream is already present,
    // download hints cannot change availability; the following page API remains the conclusive
    // test of whether the requested page can actually be used.
    private void ResolvePage(int pageNumber)
    {
        if (pageNumber >= 0)
        {
            _ = NativeMethods.Avail_IsPageAvail(this.availabityProvider, pageNumber);
        }
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
        this.Cleanup();
    }

    private void Cleanup()
    {
        try
        {
            DestroyFormEnvironment(ref this.form, ref this.formFillInfoPtr);
        }
        finally
        {
            try
            {
                if (this.document != IntPtr.Zero)
                {
                    NativeMethods.CloseDocument(this.document);
                    this.document = IntPtr.Zero;
                }
            }
            finally
            {
                try
                {
                    // The document uses the availability provider's file-access callbacks.
                    // Close the document first, then destroy the provider, and only then release
                    // the unmanaged FPDF_FILEACCESS storage passed to FPDFAvail_Create().
                    if (this.availabityProvider != IntPtr.Zero || this.fileAccessState != IntPtr.Zero)
                    {
                        NativeMethods.Avail_Destroy(this.availabityProvider, this.fileAccessState);
                        this.availabityProvider = IntPtr.Zero;
                        this.fileAccessState = IntPtr.Zero;
                    }
                }
                finally
                {
                    StreamManager.Unregister(this.id);

                    var stream = this.memoryStream;
                    this.memoryStream = null;
                    if (this.disposeStream)
                    {
                        stream?.Dispose();
                    }
                }
            }
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(this.disposed, this);

    private sealed class PageData : IDisposable
    {
        private readonly IntPtr form;
        private bool disposed;

        public IntPtr Page { get; private set; }

        public double Width { get; private set; }

        public double Height { get; private set; }

        public PageData(PdfFile file, int pageNumber)
        {
            try
            {
                nint page = file.LoadPage(pageNumber);
                this.form = file.form;
                this.Page = page;
                NativeMethods.OnAfterLoadPage(this.Page, this.form);

                this.Width = NativeMethods.GetPageWidth(this.Page);
                this.Height = NativeMethods.GetPageHeight(this.Page);
            }
            catch
            {
                this.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            nint page = this.Page;
            this.Page = IntPtr.Zero;
            this.disposed = true;
            if (page == IntPtr.Zero)
            {
                return;
            }

            try
            {
                NativeMethods.Form_OnBeforeClosePage(page, this.form);
            }
            finally
            {
                NativeMethods.ClosePage(page);
            }
        }
    }
}