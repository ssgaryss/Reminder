using System.IO;

namespace RestReminder
{
    internal static class AtomicFile
    {
        internal static void Commit(string pending, string path)
        {
            if (!File.Exists(path))
            {
                File.Move(pending, path);
                return;
            }
            // Windows may still have a reader on a just-written file. Keep the
            // old data in place while retrying sharing/lock violations briefly.
            for (int attempt = 0; ; ++attempt)
            {
                try
                {
                    File.Replace(pending, path, null);
                    return;
                }
                catch (IOException ex) when (attempt < 4 && (ex.HResult & 0xffff) is 32 or 33 or 1175 && File.Exists(pending))
                {
                    System.Threading.Thread.Sleep(10 << attempt);
                }
            }
        }
    }
}
