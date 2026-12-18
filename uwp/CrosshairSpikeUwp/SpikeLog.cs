using System;
using System.IO;
using Windows.Storage;

namespace CrosshairSpikeUwp
{
    internal static class SpikeLog
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            string line = DateTimeOffset.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n";
            try
            {
                string path = Path.Combine(ApplicationData.Current.LocalFolder.Path, "spike.log");
                lock (Gate)
                {
                    File.AppendAllText(path, line);
                }
                return;
            }
            catch
            {
            }
            try
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                File.AppendAllText(Path.Combine(dir, "spike-fallback.log"), line);
            }
            catch
            {
            }
        }
    }
}
