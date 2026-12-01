using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using Evrenefeb.Toolkit.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Evrenefeb.Toolkit.Tests.Editor
{
    [TestFixture]
    public class ToolbarModuleControllerTests
    {
        [Serializable]
        private class PackageJsonStub
        {
            public string name;
            public SampleStub[] samples;
        }

        [Serializable]
        private class SampleStub
        {
            public string displayName;
        }

        private static Dictionary<string, (string packageName, string gitUrl)[]> GetExternalDependencies()
        {
            FieldInfo field = typeof(ToolbarModuleController).GetField(
                "ExternalDependencies",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "ExternalDependencies field should exist on ToolbarModuleController.");
            return (Dictionary<string, (string packageName, string gitUrl)[]>)field.GetValue(null);
        }

        private static Dictionary<string, string[]> GetDependencies()
        {
            FieldInfo field = typeof(ToolbarModuleController).GetField(
                "Dependencies",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "Dependencies field should exist on ToolbarModuleController.");
            return (Dictionary<string, string[]>)field.GetValue(null);
        }

        private static string ConvertGitUrlToRawPackageJsonUrl(string gitUrl)
        {
            string trimmed = gitUrl.TrimEnd('/');
            if (trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(0, trimmed.Length - 4);

            return trimmed.Replace("https://github.com/", "https://raw.githubusercontent.com/") + "/HEAD/package.json";
        }

        // TC-10: Functional (Live External GitHub Fetch) — Improved Timers package.json reachable & name matches
        [Test]
        public void TC10_ImprovedTimers_GitHubRepository_IsReachableAndPackageNameMatches()
        {
            var externals = GetExternalDependencies();
            Assert.IsTrue(externals.TryGetValue("Improved Timers Module", out var entries));
            Assert.AreEqual(1, entries.Length);

            (string expectedPackageName, string gitUrl) = entries[0];
            string rawPackageJsonUrl = ConvertGitUrlToRawPackageJsonUrl(gitUrl);

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Evrenefeb-Unity-Toolkit-VV-Tests/1.0");

            HttpResponseMessage response = client.GetAsync(rawPackageJsonUrl).GetAwaiter().GetResult();
            Assert.IsTrue(
                response.IsSuccessStatusCode,
                $"Expected HTTP 200 from '{rawPackageJsonUrl}', got {(int)response.StatusCode} ({response.ReasonPhrase}).");

            string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            PackageJsonStub manifest = JsonUtility.FromJson<PackageJsonStub>(json);
            Assert.IsNotNull(manifest, "Failed to parse remote package.json.");
            Assert.AreEqual(expectedPackageName, manifest.name);
        }

        // TC-11: Functional (Validation / BVA) — ExternalDependencies URL & packageName format checks
        [Test]
        public void TC11_ExternalDependencies_AllEntries_HaveValidGitUrlsAndPackageNames()
        {
            var externals = GetExternalDependencies();
            var dependencies = GetDependencies();

            Assert.IsNotEmpty(externals);

            foreach (var kvp in externals)
            {
                Assert.IsTrue(
                    dependencies.ContainsKey(kvp.Key),
                    $"ExternalDependencies key '{kvp.Key}' is missing from Dependencies dictionary.");

                foreach (var entry in kvp.Value)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(entry.packageName), "packageName must not be empty.");
                    Assert.IsTrue(
                        Uri.TryCreate(entry.gitUrl, UriKind.Absolute, out Uri uri) && uri.Scheme == Uri.UriSchemeHttps,
                        $"Invalid HTTPS git URL: '{entry.gitUrl}'");
                    Assert.IsTrue(
                        entry.gitUrl.EndsWith(".git", StringComparison.OrdinalIgnoreCase),
                        $"Git URL should end with .git: '{entry.gitUrl}'");
                }
            }
        }

        // TC-12: Structural (Configuration Consistency) — Dependencies keys match package.json sample displayNames
        [Test]
        public void TC12_Dependencies_KeysMatchPackageJsonSampleDisplayNames()
        {
            string packageJsonPath = null;
            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ToolbarModuleController).Assembly);
            if (pkgInfo != null && !string.IsNullOrEmpty(pkgInfo.resolvedPath))
                packageJsonPath = Path.Combine(pkgInfo.resolvedPath, "package.json");

            if (string.IsNullOrEmpty(packageJsonPath) || !File.Exists(packageJsonPath))
                packageJsonPath = Path.Combine(Application.dataPath, "Evrenefeb-Unity-Toolkit", "package.json");

            Assert.IsTrue(File.Exists(packageJsonPath), $"Could not locate package.json at '{packageJsonPath}'.");

            PackageJsonStub packageJson = JsonUtility.FromJson<PackageJsonStub>(File.ReadAllText(packageJsonPath));
            Assert.IsNotNull(packageJson?.samples, "package.json samples array should not be null.");

            var dependencies = GetDependencies();
            foreach (SampleStub sample in packageJson.samples)
            {
                Assert.IsTrue(
                    dependencies.ContainsKey(sample.displayName),
                    $"ToolbarModuleController.Dependencies is missing sample displayName '{sample.displayName}'.");
            }
        }

        // TC-13: Structural (Branch) — GetRequiredExternalPackages with external, non-external, and empty inputs
        [Test]
        public void TC13_GetRequiredExternalPackages_CoversExternalAndNonExternalBranches()
        {
            MethodInfo method = typeof(ToolbarModuleController).GetMethod(
                "GetRequiredExternalPackages",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "GetRequiredExternalPackages method should exist.");

            var withExternal = (HashSet<string>)method.Invoke(null, new object[] { new[] { "Improved Timers Module" } });
            Assert.AreEqual(1, withExternal.Count);
            Assert.IsTrue(withExternal.Contains("com.gitamend.improvedtimers"));

            var withoutExternal = (HashSet<string>)method.Invoke(null, new object[] { new[] { "Persistence Module" } });
            Assert.AreEqual(0, withoutExternal.Count);

            var empty = (HashSet<string>)method.Invoke(null, new object[] { Array.Empty<string>() });
            Assert.AreEqual(0, empty.Count);
        }

        // TC-14: Structural (Branch) — ToAssetsRelativePath inside-project and outside-project branches
        [Test]
        public void TC14_ToAssetsRelativePath_InsideAndOutsideProjectPaths()
        {
            MethodInfo method = typeof(ToolbarModuleController).GetMethod(
                "ToAssetsRelativePath",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "ToAssetsRelativePath method should exist.");

            string insideFullPath = Path.Combine(Application.dataPath, "Samples", "Persistence Module");
            string insideRelative = (string)method.Invoke(null, new object[] { insideFullPath });
            Assert.AreEqual("Assets/Samples/Persistence Module", insideRelative);

            string outsidePath = "C:/ExternalTemp/Test";
            string outsideResult = (string)method.Invoke(null, new object[] { outsidePath });
            Assert.AreEqual(outsidePath, outsideResult);
        }
    }
}
