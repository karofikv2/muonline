using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Client.Main.Core.Utilities
{
    /// <summary>A build of the app which the player's own server offers.</summary>
    public sealed record AppUpdate(string BaseUrl, int VersionCode, string Version, long Size, string Sha256, IReadOnlyList<string> Notes);

    /// <summary>
    /// Looks for a newer build on the player's own server and downloads it. The description of a build is signed with
    /// a key that only exists on that computer, so nobody else in the same network can hand out another package.
    /// </summary>
    public sealed class AppUpdateSource : IDisposable
    {
        /// <summary>Public half of the key the server signs with (P-256, SubjectPublicKeyInfo).</summary>
        public const string ServerKey =
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEkMhZowRApmf7XBkwsfx/DzdBAUgul08rwuUgtIOhWAXE/BWpCov12ikG1li9/V7Bf+fInieKdto1pfH9t/BC2A==";

        // The server gives up one of the two ports of its last game server, the one for the unused kind of client.
        private static readonly int[] Ports = [45905, 45906];
        private const long MaxSize = 600_000_000;

        private readonly HttpClient _http = new(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(6),
            AllowAutoRedirect = false,
            UseProxy = false,
        }) { Timeout = Timeout.InfiniteTimeSpan };

        private readonly string _key;

        public AppUpdateSource(string key = ServerKey) => _key = key;

        public void Dispose() => _http.Dispose();

        /// <summary>The newer build, or null if there is none. Throws <see cref="IOException"/> if the server does not answer.</summary>
        public async Task<AppUpdate> FindAsync(string host, int currentVersionCode, CancellationToken cancel)
        {
            string name = IPAddress.TryParse(host, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? $"[{host}]" : host;
            foreach (int port in Ports)
            {
                string baseUrl = $"http://{name}:{port}";
                byte[] answer;
                try
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                    limit.CancelAfter(TimeSpan.FromSeconds(8));
                    using var response = await _http.GetAsync($"{baseUrl}/cap-nhat?ma={currentVersionCode}", HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength is not (> 0 and < 65536))
                        continue;
                    answer = await response.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
                {
                    cancel.ThrowIfCancellationRequested();
                    continue;
                }

                var update = Read(answer, baseUrl);
                return update != null && update.VersionCode > currentVersionCode ? update : null;
            }

            throw new IOException("No update server answered.");
        }

        /// <summary>Leaves a note in the server's log. Nobody waits for it.</summary>
        public async Task ReportAsync(string host, int currentVersionCode, string text, CancellationToken cancel)
        {
            foreach (int port in Ports)
            {
                try
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                    limit.CancelAfter(TimeSpan.FromSeconds(8));
                    using var response = await _http.GetAsync(
                        $"http://{host}:{port}/cap-nhat?ma={currentVersionCode}&cai={Uri.EscapeDataString(text)}", limit.Token).ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                        return;
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
                {
                    // Only a note.
                }
            }
        }

        /// <summary>First line: signature. Everything after it: the signed description.</summary>
        private AppUpdate Read(byte[] answer, string baseUrl)
        {
            int end = Array.IndexOf(answer, (byte)'\n');
            if (end <= 0)
                return null;

            try
            {
                byte[] signature = Convert.FromBase64String(Encoding.ASCII.GetString(answer, 0, end));
                byte[] text = answer[(end + 1)..];
                using var key = ECDsa.Create();
                key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(_key), out _);
                if (!key.VerifyData(text, signature, HashAlgorithmName.SHA256))
                    return null;

                using var json = JsonDocument.Parse(text);
                var root = json.RootElement;
                var notes = new List<string>();
                if (root.TryGetProperty("moi", out var lines))
                {
                    foreach (var line in lines.EnumerateArray())
                        notes.Add(line.GetString());
                }

                long size = root.GetProperty("dai").GetInt64();
                return size is <= 0 or > MaxSize
                    ? null
                    : new AppUpdate(baseUrl, root.GetProperty("ma").GetInt32(), root.GetProperty("ten").GetString(), size, root.GetProperty("sha256").GetString(), notes);
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// Downloads the package to <paramref name="path"/>, continuing a part that is already there, and checks it.
        /// </summary>
        public async Task DownloadAsync(AppUpdate update, string path, Action<long> progress, CancellationToken cancel)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    await DownloadRestAsync(update, path, progress, cancel).ConfigureAwait(false);
                    break;
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (attempt >= 4)
                        throw new IOException("The connection to the server was lost.", ex);
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2), cancel).ConfigureAwait(false);
                }
            }

            if (await HashAsync(path, cancel).ConfigureAwait(false) != update.Sha256)
            {
                File.Delete(path);
                throw new InvalidDataException("The downloaded package is damaged.");
            }
        }

        private async Task DownloadRestAsync(AppUpdate update, string path, Action<long> progress, CancellationToken cancel)
        {
            await using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, 1 << 16);
            if (file.Length > update.Size)
                file.SetLength(0);
            long done = file.Length;
            progress?.Invoke(done);
            if (done == update.Size)
                return;

            using var request = new HttpRequestMessage(HttpMethod.Get, update.BaseUrl + "/app.apk");
            if (done > 0)
                request.Headers.Range = new RangeHeaderValue(done, null);

            // No answer for 20 seconds counts as a lost connection.
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stall.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.StatusCode != HttpStatusCode.PartialContent)
            {
                file.SetLength(0);
                done = 0;
            }

            if (response.Content.Headers.ContentLength != update.Size - done)
                throw new InvalidDataException("The server offers another package by now.");

            file.Position = done;
            await using var source = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
            byte[] buffer = new byte[1 << 17];
            while (done < update.Size)
            {
                stall.CancelAfter(TimeSpan.FromSeconds(20));
                int read = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
                if (read == 0)
                    throw new IOException("The download ended early.");
                await file.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                done += read;
                progress?.Invoke(done);
            }
        }

        private static async Task<string> HashAsync(string path, CancellationToken cancel)
        {
            await using var file = File.OpenRead(path);
            return Convert.ToHexString(await SHA256.HashDataAsync(file, cancel).ConfigureAwait(false)).ToLowerInvariant();
        }
    }
}
