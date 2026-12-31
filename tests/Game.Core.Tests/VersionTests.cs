using System.Diagnostics;
using System.Text.RegularExpressions;
using Game.Core.Net;

namespace Game.Core.Tests;

public sealed class VersionTests
{
    [Theory]
    [InlineData("v0.7.0-qa-abcde", "v0.7.1-qa-00000", -1)]
    [InlineData("v0.7.1-qa-00000", "v0.7.0-qa-abcde", 1)]
    [InlineData("v0.7.0-qa-abcde", "v0.7.0-qa-00000", 0)]
    [InlineData("v0.7.0-abcde", "v0.7.0-qa-00000", 0)]
    [InlineData("vv0.7.0-qa-abcde", "v0.7.1-qa-00000", -1)]
    [InlineData("vv0.7.0-qa-abcde", "v0.7.0-qa-00000", 0)]
    [InlineData("", "v0.7.0-abcde", -1)]
    [InlineData("v0.7.0-abcde", "", 1)]
    [InlineData("", "", 0)]
    [InlineData("dev", "v0.7.0-abcde", -1)]
    [InlineData("v0.7.0", "v0.7", 0)]
    [InlineData("v1.2.3", "v1.10.0", -1)]
    [InlineData("lixo", "v0.0.0", 0)]
    public void Semantic_version_compares_numbers_and_ignores_the_hash(string a, string b, int expected) =>
        Assert.Equal(expected, Math.Sign(CoopSession.CompareVersion(a, b)));

    [Fact]
    public void The_publisher_writes_the_same_version_on_the_page_and_in_version_json()
    {
        string root = Path.GetDirectoryName(SimulationTests.FindContent())!;
        string temp = Path.Combine(Path.GetTempPath(), "mdd2-publish-" + Guid.NewGuid().ToString("N"));
        try
        {
            string repo = Path.Combine(temp, "repo");
            string bundle = Path.Combine(repo, "src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle");
            Directory.CreateDirectory(Path.Combine(repo, "tools"));
            File.Copy(Path.Combine(root, "tools/publish-pages.sh"), Path.Combine(repo, "tools/publish-pages.sh"));
            File.WriteAllText(Path.Combine(repo, "VERSION"), "0.7\n");
            Directory.CreateDirectory(bundle);
            foreach (string part in new[] { "main.js", "clock.js", "sound.js", "net.js", "relay.js" })
                File.WriteAllText(Path.Combine(repo, part), "// " + part);
            foreach (string folder in new[] { "content", "framework" })
            {
                Directory.CreateDirectory(Path.Combine(repo, folder));
                File.WriteAllText(Path.Combine(repo, folder, "file.txt"), folder);
            }
            foreach (string part in new[] { "main.js", "clock.js", "sound.js", "net.js", "relay.js" })
                File.WriteAllText(Path.Combine(bundle, part), "// " + part);
            foreach (string folder in new[] { "content", "framework" })
            {
                Directory.CreateDirectory(Path.Combine(bundle, folder));
                File.WriteAllText(Path.Combine(bundle, folder, "file.txt"), folder);
            }
            File.Copy(Path.Combine(root, "src/Game.Web/wwwroot/index.html"), Path.Combine(bundle, "index.html"));
            Directory.CreateDirectory(Path.Combine(repo, "src/Game.Web/bin/Release/net10.0/browser-wasm"));
            Git(repo, "init -q");
            Git(repo, "config user.email test@example.com");
            Git(repo, "config user.name Test");
            Git(repo, "add -A");
            Git(repo, "commit -qm source");
            string commit = Git(repo, "rev-parse --short=5 HEAD").Trim();

            string bare = Path.Combine(temp, "site.git");
            Directory.CreateDirectory(bare);
            Git(bare, "init -q --bare");
            string site = Path.Combine(temp, "site");
            Git(temp, $"clone -q {bare} site");
            Git(site, "config user.email test@example.com");
            Git(site, "config user.name Test");
            Git(site, "checkout -q -b gh-pages");
            Directory.CreateDirectory(Path.Combine(site, "main-folder"));
            File.WriteAllText(Path.Combine(site, "main-folder/keep.txt"), "main");
            Git(site, "add -A");
            Git(site, "commit -qm site");
            Git(site, "push -q -u origin gh-pages");

            Bash(Path.Combine(repo, "tools/publish-pages.sh"), site, "qa");
            string qaFolder = Directory.GetDirectories(site, "qa-*").Single();
            string qaPage = File.ReadAllText(Path.Combine(qaFolder, "index.html"));
            string qaExpected = $"v0.7.0-qa-{commit}";
            Assert.Contains($"data-version=\"{qaExpected}\"", qaPage);
            string qaVersion = Json(File.ReadAllText(Path.Combine(qaFolder, "version.json")));
            Assert.Equal(qaExpected, qaVersion);
            Assert.DoesNotContain("\"vv", Json(File.ReadAllText(Path.Combine(qaFolder, "version.json"))));

            Bash(Path.Combine(repo, "tools/publish-pages.sh"), site, "main");
            string mainPage = File.ReadAllText(Path.Combine(site, "main-folder/index.html"));
            string mainExpected = $"v0.7.0-{commit}";
            Assert.Contains($"data-version=\"{mainExpected}\"", mainPage);
            Assert.Equal(mainExpected, Json(File.ReadAllText(Path.Combine(site, "main-folder/version.json"))));

            // Releasing copies the tested QA build and keeps its version exactly.
            string releasePage = Directory.GetFiles(qaFolder, "release-*", SearchOption.AllDirectories).Single();
            Bash(Path.Combine(repo, "tools/publish-pages.sh"), site, "release");
            Assert.Equal(mainExpected, Json(File.ReadAllText(Path.Combine(site, "main-folder/version.json"))));
            Assert.True(File.Exists(releasePage));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    private static string Json(string text) => Regex.Match(text, "\"version\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;

    private static string Git(string cwd, string arguments)
    {
        var psi = new ProcessStartInfo("git", arguments) { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(psi)!;
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"git {arguments}: {output}");
        return output;
    }

    private static void Bash(string script, params string[] arguments)
    {
        var psi = new ProcessStartInfo("bash") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add(script);
        foreach (string argument in arguments) psi.ArgumentList.Add(argument);
        using var process = Process.Start(psi)!;
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"bash {script} {string.Join(' ', arguments)}: {output}");
    }
}
