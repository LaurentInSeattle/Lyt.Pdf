namespace PDFtoImage.Internals; 

internal sealed class PdfLibrary : IDisposable
{
    private static readonly Lock syncRoot = new();
    private static PdfLibrary? library;

    private bool initialized;

    public static void EnsureLoaded()
    {
        lock (syncRoot)
        {
            library ??= new PdfLibrary();
        }
    }

    private PdfLibrary()
    {
        NativeMethods.InitLibrary();
        this.initialized = true;
    }

    // PDFium is shared by all AppDomains/load contexts.
    // Only an explicit shutdown, after all native objects have been closed, may destroy its global state.
    public void Dispose()
    {
        lock (syncRoot)
        {
            if (!this.initialized)
            {
                return;
            }

            NativeMethods.DestroyLibrary();
            this.initialized = false;

            if (ReferenceEquals(library, this))
            {
                library = null;
            }
        }
    }
}