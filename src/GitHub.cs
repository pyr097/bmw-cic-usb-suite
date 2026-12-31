using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CicUsbSuite
{
    /// <summary>A problem to show to the user. The message is a key of <see cref="Lang"/>.</summary>
    internal sealed class SuiteException : Exception
    {
        public SuiteException(string message, Exception inner = null) : base(message, inner) { }
    }

    [DataContract]
    internal sealed class Asset
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "browser_download_url")] public string Url;
        [DataMember(Name = "size")] public long Size;
        [DataMember(Name = "digest")] public string Digest;

        public string Sha256 =>
            Digest != null && Regex.IsMatch(Digest, "^sha256:[0-9a-fA-F]{64}$") ? Digest.Substring(7).ToLowerInvariant() : null;
    }

    [DataContract]
    internal sealed class Release
    {
        [DataMember(Name = "tag_name")] public string Tag;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "assets")] public List<Asset> Assets;

        /// <summary>True when GitHub could not be reached and this is the copy of an earlier run.</summary>
        public bool Offline;

        /// <summary>"0.12.4 Release 1" out of "v.0.12.4 Release 1", or out of the tag.</summary>
        public string Label
        {
            get
            {
                foreach (var text in new[] { Name, Tag })
                {
                    var m = Regex.Match(text ?? "", @"\d+(\.\d+)+.*$");
                    if (m.Success) return m.Value.Trim();
                }
                return Tag ?? "";
            }
        }

        public Version Version
        {
            get
            {
                var m = Regex.Match(Tag ?? "", @"\d+(\.\d+){1,3}");
                return m.Success ? Version.Parse(m.Value) : new Version(0, 0);
            }
        }

        public Asset Find(Regex name) => Assets?.FirstOrDefault(a => a.Name != null && name.IsMatch(a.Name));
    }

    /// <summary>The setting in About. When it is on, the downloads stay on the PC for use without internet. Otherwise they go when the app closes.</summary>
    internal static class Keep
    {
        private static string Setting => Path.Combine(Program.Folder, "keep-downloads.txt");

        public static bool On
        {
            get => File.Exists(Setting);
            set
            {
                try
                {
                    Directory.CreateDirectory(Program.Folder);
                    if (value) File.WriteAllText(Setting, "on"); else File.Delete(Setting);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Latest releases and their files, with a copy on the PC if the user wants one.</summary>
    internal sealed class GitHub
    {
        private const string Owner = "pyr097";
        private static readonly TimeSpan Stall = TimeSpan.FromSeconds(30);

        private readonly HttpClient http;
        private readonly string cache;

        public GitHub(string cacheFolder, string token = null)
        {
            cache = cacheFolder;
            http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("BMW-CIC-USB-Suite");
            if (token != null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        /// <summary>The release marked as latest. Drafts and pre-releases are never returned by GitHub here.</summary>
        public async Task<Release> Latest(string repo, bool allowOffline, CancellationToken stop)
        {
            var copy = Path.Combine(cache, repo + ".json");
            byte[] json;
            try
            {
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(TimeSpan.FromSeconds(20));
                    using (var answer = await http.GetAsync($"https://api.github.com/repos/{Owner}/{repo}/releases/latest", limit.Token).ConfigureAwait(false))
                    {
                        if (answer.StatusCode == System.Net.HttpStatusCode.NotFound) throw new SuiteException("There is no release on GitHub yet.");
                        answer.EnsureSuccessStatusCode();
                        json = await answer.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    }
                }
                var release = Parse(json);
                if (allowOffline && Keep.On)
                {
                    Directory.CreateDirectory(cache);
                    File.WriteAllBytes(copy, json);
                }
                return release;
            }
            catch (Exception e) when (Network(e) && !stop.IsCancellationRequested)
            {
                if (allowOffline && Keep.On && File.Exists(copy))
                {
                    var release = Parse(File.ReadAllBytes(copy));
                    release.Offline = true;
                    return release;
                }
                throw new SuiteException("GitHub cannot be reached. Check the internet connection and try again.", e);
            }
        }

        private static bool Network(Exception e) =>
            e is HttpRequestException || e is OperationCanceledException || e is IOException || e is SerializationException;

        internal static Release Parse(byte[] json)
        {
            using (var s = new MemoryStream(json))
                return (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(s);
        }

        /// <summary>Path of the file on the PC. It is only downloaded when there is no good copy yet.</summary>
        public async Task<string> Get(Asset asset, Action<long> received, CancellationToken stop)
        {
            Directory.CreateDirectory(cache);
            var file = Path.Combine(cache, Path.GetFileName(asset.Name));
            if (Good(file, asset)) { received(asset.Size); return file; }

            var part = file + ".part";
            try
            {
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(Stall);
                    using (var answer = await http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false))
                    {
                        answer.EnsureSuccessStatusCode();
                        using (var from = await answer.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (limit.Token.Register(() => from.Dispose()))
                        using (var to = File.Create(part))
                        {
                            var buffer = new byte[64 * 1024];
                            long total = 0;
                            int n;
                            while ((n = await from.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                            {
                                limit.CancelAfter(Stall);
                                to.Write(buffer, 0, n);
                                received(total += n);
                            }
                        }
                    }
                }
            }
            catch (Exception e) when ((Network(e) || e is ObjectDisposedException) && !stop.IsCancellationRequested)
            {
                Remove(part);
                throw new SuiteException("The download stopped. Check the internet connection and try again.", e);
            }

            if (!Good(part, asset))
            {
                Remove(part);
                throw new SuiteException("The download is damaged. Try again.");
            }
            Remove(file);
            File.Move(part, file);
            return file;
        }

        /// <summary>Checked against the checksum of GitHub, or against the size if GitHub gives none.</summary>
        public static bool Good(string file, Asset asset)
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length != asset.Size) return false;
            return asset.Sha256 == null || Sha256(file) == asset.Sha256;
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var s = File.OpenRead(file))
                return Hex(sha.ComputeHash(s));
        }

        public static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        /// <summary>Drops the files of earlier versions of the same download.</summary>
        public void Forget(Regex name, string keep)
        {
            foreach (var file in Directory.GetFiles(cache))
                if (name.IsMatch(Path.GetFileName(file)) && !string.Equals(file, keep, StringComparison.OrdinalIgnoreCase)) Remove(file);
        }

        private static void Remove(string file)
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
