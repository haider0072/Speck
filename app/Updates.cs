using System;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Speck
{
    // Only the tray command starts a check. Never follow links supplied by an API response.
    internal static class Updates
    {
        const string Endpoint = "https://api.github.com/repos/haider0072/Speck/releases/latest";
        internal const string ReleasePage = "https://github.com/haider0072/Speck/releases/latest";
        const int TimeoutMs = 8000, MaxBytes = 1024 * 1024;

        [DataContract]
        sealed class Release
        {
            [DataMember(Name="tag_name", IsRequired=true)] public string Tag { get; set; }
            [DataMember(Name="draft", IsRequired=true)] public bool Draft { get; set; }
            [DataMember(Name="prerelease", IsRequired=true)] public bool Prerelease { get; set; }
        }

        internal enum State { Available, Current, Ahead, Offline, Timeout, Limited, Missing, Invalid, Unavailable }
        internal sealed class Result
        {
            internal readonly State Status;
            internal readonly Version Latest;
            internal Result(State status, Version latest = null) { Status = status; Latest = latest; }

            internal string Title {
                get {
                    switch (Status) {
                        case State.Available: return "Speck " + Latest + " is available";
                        case State.Current: return "You're up to date";
                        case State.Ahead: return "Your copy is newer";
                        default: return "Couldn't check for updates";
                    }
                }
            }
            internal string Details {
                get {
                    switch (Status) {
                        case State.Available:
                            return "Exit Speck from the tray before updating.\nIf you installed Speck, run SpeckSetup.exe.\nFor a portable copy, replace Speck.exe.";
                        case State.Current: return "Speck " + Latest + " is the latest stable release on GitHub.";
                        case State.Ahead: return "The latest stable release on GitHub is " + Latest + ". No update is needed.";
                        case State.Offline: return "Speck couldn't reach GitHub. Check your internet connection and try again.";
                        case State.Timeout: return "GitHub took too long to respond. Try again in a moment.";
                        case State.Limited: return "GitHub is limiting requests. Please try again later.";
                        case State.Missing: return "GitHub didn't return a stable release for Speck. Try again later.";
                        case State.Invalid: return "Speck couldn't read the release information from GitHub. Try again later.";
                        default: return "GitHub couldn't complete the request. Try again later.";
                    }
                }
            }
        }

        // Compare major.minor.patch numerically. Ignore SemVer build metadata and
        // the Windows assembly revision. A prerelease tag never becomes an offer.
        internal static Version StableVersion(string tag)
        {
            if (String.IsNullOrEmpty(tag) || tag.Length > 128) return null;
            const string part = @"(?:0|[1-9][0-9]*)";
            var match = Regex.Match(tag, @"\A[vV]?(" + part + @"\." + part + @"\." + part +
                @")(?:\+[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*)?\z");
            Version version;
            return match.Success && Version.TryParse(match.Groups[1].Value, out version) ? version : null;
        }

        internal static Result Evaluate(Version current, int status, byte[] data)
        {
            if (status == 403 || status == 429) return new Result(State.Limited);
            if (status == 404) return new Result(State.Missing);
            if (status != 200) return new Result(State.Unavailable);
            if (data == null || data.Length == 0 || data.Length > MaxBytes) return new Result(State.Invalid);
            Release release;
            try {
                using (var stream = new MemoryStream(data, false))
                    release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
            } catch (SerializationException) { return new Result(State.Invalid); }
            catch (System.Xml.XmlException) { return new Result(State.Invalid); }
            if (release == null) return new Result(State.Invalid);
            if (release.Draft || release.Prerelease) return new Result(State.Missing);
            Version latest = StableVersion(release.Tag);
            if (latest == null) return new Result(State.Invalid);
            int comparison = latest.CompareTo(new Version(current.Major, current.Minor, current.Build));
            return new Result(comparison > 0 ? State.Available : comparison < 0 ? State.Ahead : State.Current, latest);
        }

        internal static async Task<Result> CheckAsync(Version current, CancellationToken cancel)
        {
            // A DNS lookup or system proxy can stall beyond HttpClient.Timeout.
            // Keep the entire request off the UI thread and bound the UI's wait too.
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                var deadline = Task.Delay(TimeoutMs, stop.Token);
                var token = stop.Token;
                var request = Task.Run(() => FetchAsync(current, token));
                Task completed = await Task.WhenAny(request, deadline).ConfigureAwait(false);
                stop.Cancel();
                if (completed != request) return new Result(State.Timeout);
                return await request.ConfigureAwait(false);
            }
        }

        static async Task<Result> FetchAsync(Version current, CancellationToken cancel)
        {
            try {
                cancel.ThrowIfCancellationRequested();
                using (var client = new HttpClient(new HttpClientHandler {
                    AllowAutoRedirect = false, UseCookies = false, SslProtocols = SslProtocols.Tls12
                })) {
                    client.Timeout = TimeSpan.FromMilliseconds(TimeoutMs);
                    client.MaxResponseContentBufferSize = MaxBytes;
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Speck/" + current.ToString(3));
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                    using (var response = await client.GetAsync(Endpoint, cancel).ConfigureAwait(false)) {
                        byte[] data = response.IsSuccessStatusCode ?
                            await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false) : null;
                        return Evaluate(current, (int)response.StatusCode, data);
                    }
                }
            } catch (OperationCanceledException) { return new Result(State.Timeout); }
            catch (HttpRequestException) { return new Result(State.Offline); }
            catch (IOException) { return new Result(State.Offline); }
            catch (Exception) { return new Result(State.Unavailable); }
        }
    }
}
