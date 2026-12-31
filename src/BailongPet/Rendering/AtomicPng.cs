namespace BailongPet;

internal static class AtomicPng
{
    // The caller decides whether replacement was approved when the name was
    // chosen. Never infer permission from a file appearing during rendering.
    internal static void Write(string path, bool overwrite, Action<Stream> render, CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(render);
        path=Path.GetFullPath(path);
        if (!Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("图片需要 .png 扩展名。",nameof(path));

        string temporary=Path.Combine(Path.GetDirectoryName(path)!,Path.GetRandomFileName()+".tmp");
        // A failed CreateNew does not give us ownership of that name.
        var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        try
        {
            using (file) render(file);
            stop.ThrowIfCancellationRequested();
            File.Move(temporary,path,overwrite);
        }
        catch (Exception failure)
        {
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"未保存，临时文件未能清除。{temporary}",new AggregateException(failure,cleanup));
            }
            throw;
        }
    }
}
