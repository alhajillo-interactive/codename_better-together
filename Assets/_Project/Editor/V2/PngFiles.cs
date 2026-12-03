// V2 editor helper: writes the builders' generated PNGs. Rebuilding a scene rewrote every texture even when its pixels had not
// changed, and Windows sometimes refused the write (IOException 1224: the file is still memory-mapped by the editor), which
// aborted a whole scene build halfway. Identical files are now left alone, and a refused write is retried a few times.
using System.IO;
using System.Threading;

namespace BetterTogether.EditorTools.V2
{
    internal static class PngFiles
    {
        private const int Attempts = 6;
        private const int RetryMilliseconds = 250;

        /// <summary>Writes <paramref name="png"/> to <paramref name="path"/> unless the file already holds exactly those bytes.</summary>
        /// <returns>True when the file was written (the caller's import then picks up the change).</returns>
        internal static bool Write(string path, byte[] png)
        {
            if (File.Exists(path) && SameBytes(File.ReadAllBytes(path), png))
                return false;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    File.WriteAllBytes(path, png);
                    return true;
                }
                catch (IOException) when (attempt < Attempts)
                {
                    Thread.Sleep(RetryMilliseconds * attempt);
                }
            }
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (var i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }
    }
}
