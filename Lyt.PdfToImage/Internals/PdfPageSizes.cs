namespace PDFtoImage.Internals; 

/// <summary> The page sizes of a document, each measured the first time it is asked for. </summary>
internal sealed class PdfPageSizes : IReadOnlyList<SizeF>
{
    private readonly PdfFile file;
    private readonly SizeF?[] measured;
    private readonly Lock syncRoot = new();

    public PdfPageSizes(PdfFile file, int count)
    {
        this.file = file; 
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        this.measured = new SizeF?[count];
    }

    public int Count => this.measured.Length;

    public SizeF this[int index]
    {
        get
        {
            if (index < 0 || index >= this.measured.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            // SizeF? is a multi-field value type, so reads and writes to the cache are not
            // guaranteed to be atomic. Serialize lazy initialization to keep concurrent reads
            // deterministic; PDFium calls are serialized globally anyway.
            lock (this.syncRoot)
            {
                var measured = this.measured[index];
                if (measured.HasValue)
                {
                    return measured.Value;
                }

                var size = this.file.GetPDFDocInfo(index);
                this.measured[index] = size;
                return size;
            }
        }
    }

    public IEnumerator<SizeF> GetEnumerator()
    {
        for (int i = 0; i < this.measured.Length; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}