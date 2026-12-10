namespace PDFtoImage.Internals; 

internal static class StreamManager
{
    private static readonly Lock syncRoot = new();
    private static int nextId = 1;
    private static readonly Dictionary<int, MemoryStream> files = [];

    public static int Register(MemoryStream stream)
    {
        lock (syncRoot)
        {
            int id = nextId++;
            files.Add(id, stream);
            return id;
        }
    }

    public static void Unregister(int id)
    {
        lock (syncRoot)
        {
            files.Remove(id);
        }
    }

    public static MemoryStream Get(int id)
    {
        lock (syncRoot)
        {
            files.TryGetValue(id, out MemoryStream? stream);
            if (stream is null)
            {
                throw new InvalidOperationException($"Stream with id {id} is not registered.");
            }

            return stream;
        }
    }
}