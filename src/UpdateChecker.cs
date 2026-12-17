using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;

namespace CrosshairWidget
{
    internal sealed class ReleaseInfo
    {
        public string Version;
        public string Tag;
        public string SetupUrl;
        public string ReleasePageUrl;
    }

    /// <summary>
    /// 手动检查更新。只读取项目的 GitHub Releases Atom 订阅，不需要 API Token，也不会在启动时联网。
    /// </summary>
    internal static class UpdateChecker
    {
        public static ReleaseInfo FetchLatest()
        {
            EnableTls12();
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(AppInfo.ReleasesFeedUrl);
            request.Method = "GET";
            request.UserAgent = AppInfo.ProductName + "/" + AppInfo.Version + " (Windows; update check)";
            request.Accept = "application/atom+xml, application/xml;q=0.9, text/xml;q=0.8";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.AllowAutoRedirect = true;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);

            string xml;
            try
            {
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    xml = reader.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                string detail = "";
                try
                {
                    if (ex.Response != null)
                    {
                        using (Stream stream = ex.Response.GetResponseStream())
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                            detail = reader.ReadToEnd();
                    }
                }
                catch { }
                if (ex.Status == WebExceptionStatus.NameResolutionFailure ||
                    ex.Status == WebExceptionStatus.ConnectFailure ||
                    ex.Status == WebExceptionStatus.Timeout ||
                    ex.Status == WebExceptionStatus.TrustFailure)
                {
                    throw new InvalidOperationException("无法连接 GitHub，请检查网络后重试。");
                }
                throw new InvalidOperationException("GitHub 返回了错误" +
                    (ex.Response is HttpWebResponse ? "（HTTP " + (int)((HttpWebResponse)ex.Response).StatusCode + "）" : "") +
                    "，请稍后重试。");
            }

            if (string.IsNullOrEmpty(xml)) return null;

            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            try
            {
                doc.LoadXml(xml);
            }
            catch
            {
                throw new InvalidOperationException("GitHub 返回了无法识别的更新信息。");
            }

            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("a", "http://www.w3.org/2005/Atom");
            XmlNode entry = doc.SelectSingleNode("/a:feed/a:entry", ns);
            if (entry == null) return null;

            string tag = null;
            string pageUrl = null;
            XmlNodeList links = entry.SelectNodes("a:link", ns);
            if (links != null)
            {
                foreach (XmlNode link in links)
                {
                    XmlElement el = link as XmlElement;
                    if (el == null) continue;
                    string rel = el.GetAttribute("rel");
                    string href = el.GetAttribute("href");
                    if (string.IsNullOrEmpty(href)) continue;
                    if (rel == "alternate" || pageUrl == null)
                    {
                        pageUrl = href;
                        int idx = href.LastIndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            tag = Uri.UnescapeDataString(href.Substring(idx + 5)).Trim('/');
                            if (rel == "alternate") break;
                        }
                    }
                }
            }
            if (string.IsNullOrEmpty(tag)) return null;

            string version = tag;
            if (version.Length > 1 && (version[0] == 'v' || version[0] == 'V'))
                version = version.Substring(1);

            ReleaseInfo info = new ReleaseInfo();
            info.Tag = tag;
            info.Version = version;
            info.ReleasePageUrl = pageUrl;
            info.SetupUrl = AppInfo.RepositoryUrl + "/releases/download/" +
                Uri.EscapeDataString(tag) + "/CrosshairWidgetSetup-" + version + ".exe";
            return info;
        }

        public static bool IsNewer(string candidate, string current)
        {
            int[] a = ParseVersion(candidate);
            int[] b = ParseVersion(current);
            for (int i = 0; i < 3; i++)
            {
                if (a[i] > b[i]) return true;
                if (a[i] < b[i]) return false;
            }
            return false;
        }

        private static int[] ParseVersion(string text)
        {
            int[] result = new int[] { 0, 0, 0 };
            if (string.IsNullOrEmpty(text)) return result;
            string s = text.Trim();
            if (s.Length > 0 && (s[0] == 'v' || s[0] == 'V')) s = s.Substring(1);
            int suffix = s.IndexOfAny(new char[] { '-', '+', ' ' });
            if (suffix >= 0) s = s.Substring(0, suffix);
            string[] parts = s.Split('.');
            for (int i = 0; i < 3 && i < parts.Length; i++)
            {
                int n;
                if (int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 0)
                    result[i] = n;
            }
            return result;
        }

        public static string DownloadInstaller(ReleaseInfo info, Action<int> progress)
        {
            if (info == null || string.IsNullOrEmpty(info.SetupUrl))
                throw new InvalidOperationException("这个版本没有提供可下载的安装程序。");

            EnableTls12();
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CrosshairWidget", "Updates");
            Directory.CreateDirectory(dir);
            string finalPath = Path.Combine(dir, "CrosshairWidgetSetup-" + info.Version + ".exe");
            string partialPath = finalPath + ".download";
            try { if (File.Exists(partialPath)) File.Delete(partialPath); } catch { }

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(info.SetupUrl);
            request.Method = "GET";
            request.UserAgent = AppInfo.ProductName + "/" + AppInfo.Version + " (Windows; updater)";
            request.Accept = "application/octet-stream";
            request.Timeout = 20000;
            request.ReadWriteTimeout = 30000;
            request.AllowAutoRedirect = true;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            try
            {
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream input = response.GetResponseStream())
                using (FileStream output = new FileStream(partialPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = response.ContentLength;
                    if (total <= 0) total = -1;
                    byte[] buffer = new byte[65536];
                    long received = 0;
                    int lastPercent = -1;
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, read);
                        received += read;
                        if (total > 0 && progress != null)
                        {
                            int percent = (int)Math.Min(100, received * 100 / total);
                            if (percent != lastPercent)
                            {
                                lastPercent = percent;
                                progress(percent);
                            }
                        }
                    }
                    output.Flush();
                }
            }
            catch (WebException)
            {
                try { if (File.Exists(partialPath)) File.Delete(partialPath); } catch { }
                throw new InvalidOperationException("下载安装程序失败，请检查网络后重试。");
            }
            catch
            {
                try { if (File.Exists(partialPath)) File.Delete(partialPath); } catch { }
                throw;
            }

            // GitHub 的发布包应始终是已编译的 Setup exe；这里至少校验它具备 PE 头，避免执行错误页面。
            try
            {
                FileInfo fi = new FileInfo(partialPath);
                if (fi.Length < 32 * 1024)
                    throw new InvalidOperationException("下载到的安装程序不完整，请稍后重试。");
                using (FileStream fs = File.OpenRead(partialPath))
                {
                    int b1 = fs.ReadByte();
                    int b2 = fs.ReadByte();
                    if (b1 != 'M' || b2 != 'Z')
                        throw new InvalidOperationException("下载到的文件不是有效的 Windows 安装程序。");
                }
                if (File.Exists(finalPath)) File.Delete(finalPath);
                File.Move(partialPath, finalPath);
            }
            catch
            {
                try { if (File.Exists(partialPath)) File.Delete(partialPath); } catch { }
                throw;
            }
            return finalPath;
        }

        public static string FormatSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }
    }
}
