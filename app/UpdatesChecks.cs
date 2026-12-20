using System;
using System.Text;
using State = Speck.Updates.State;

namespace Speck
{
    // Pure release fixtures. These tests never start a request or open a browser.
    internal static class UpdatesChecks
    {
        static int count;
        static readonly Version running = new Version(1, 9, 3, 7);
        static void Check(bool ok, string name)
        {
            count++;
            if (!ok) throw new Exception("Updates: " + name);
        }
        static Updates.Result Read(string json)
        {
            return Updates.Evaluate(running, 200, Encoding.UTF8.GetBytes(json));
        }
        internal static int Run()
        {
            count = 0;
            const string json = @"{""tag_name"":""v1.10.0"",""draft"":false,""prerelease"":false,
                ""html_url"":""https://example.invalid/"",""assets"":[{""name"":""example.exe""}]}";
            var update = Read(json);
            Check(update.Status == State.Available && update.Latest == new Version(1,10,0),
                "compare minor versions numerically");
            Check(Updates.ReleasePage == "https://github.com/haider0072/Speck/releases/latest" &&
                !update.Details.Contains("example.invalid"), "fixed release destination");
            Check(Read(json.Replace("v1.10.0","1.9.3")).Status == State.Current, "ignore assembly revision");
            Check(Read(json.Replace("v1.10.0","V1.9.3+win.01-x64")).Status == State.Current, "ignore metadata");
            Check(Read(json.Replace("v1.10.0","1.9.2")).Status == State.Ahead, "local patch is newer");
            Check(Read(json.Replace("v1.10.0","2.0.0")).Status == State.Available, "major version");
            Check(Read(json.Replace("v1.10.0","1.9.4")).Status == State.Available, "patch version");
            Check(Read(json.Replace("draft\":false","draft\":true")).Status == State.Missing, "ignore drafts");
            Check(Read(json.Replace("prerelease\":false","prerelease\":true")).Status == State.Missing,
                "ignore prereleases even with stable tags");
            Check(Read(json.Replace("v1.10.0","v1.10.0-rc.1")).Status == State.Invalid, "reject prerelease tags");
            foreach (string bad in new[] { null, "", "1.9", "v1.9.3.1", "v01.9.3", "1.09.3", "1.9.-1",
                "v1.9.03", " 1.9.3", "1.9.3\n", "1.9.3+", "1.9.3+a..b", "2147483648.0.0",
                "1.9.4/related", "https://example.invalid/", new String('1', 150) })
                Check(Updates.StableVersion(bad) == null, "invalid tag " + bad);
            foreach (string bad in new[] { "", "null", "{}", "<html>", "{", "[]", "{\"tag_name\":\"v2.0.0\"}",
                json.Replace("v1.10.0",""), json.Replace("false","null") })
                Check(Read(bad).Status == State.Invalid, "invalid response " + bad);
            Check(Updates.Evaluate(running, 200, null).Status == State.Invalid, "empty response");
            Check(Updates.Evaluate(running, 200, new byte[1024 * 1024 + 1]).Status == State.Invalid, "size cap");
            foreach (int code in new[] { 403, 429 })
                Check(Updates.Evaluate(running, code, null).Status == State.Limited, "rate limit " + code);
            Check(Updates.Evaluate(running, 404, null).Status == State.Missing, "no stable release");
            foreach (int code in new[] { 204, 301, 302, 500, 503 })
                Check(Updates.Evaluate(running, code, Encoding.UTF8.GetBytes(json)).Status == State.Unavailable,
                    "ignore unexpected status " + code);
            return count;
        }
    }
}
