using DotNetEnv;
using Microsoft.Playwright;
using Live.Helper;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;

namespace Live.Tests
{
    public class GTP
    {
        private readonly Dictionary<string, List<string>> _marketToVariantsMap = new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string> MarketAliasMap = new(StringComparer.OrdinalIgnoreCase)
        {
            { "BAC", "Argentina - Buenos Aires City" },
            { "BAP", "Argentina - Buenos Aires Province" },
            { "Cordoba", "Argentina - Cordoba Province" },
            { "Buenos Aires City", "Argentina - Buenos Aires City" },
            { "Buenos Aires Province", "Argentina - Buenos Aires Province" },
        };

        public Dictionary<string, List<string>> MarketToVariantsMap => _marketToVariantsMap;

        public async Task<IPage> SelectGameSystemAndParseMarketsAsync(IPage page, string variant, string gameSystem)
        {
            Console.WriteLine($"🔧 Switching to Game System: {gameSystem}");
            var rgsSwitcher = page.Locator("div[cy-data='rgs-switcher-controls']");
            if (await rgsSwitcher.CountAsync() > 0 && await rgsSwitcher.First.IsVisibleAsync())
            {
                await rgsSwitcher.First.ClickAsync();
                var systemOptions = page.Locator("ul[role='listbox'] > li[cy-data='switcher-menu-item']");
                int systemCount = await systemOptions.CountAsync();

                for (int i = 0; i < systemCount; i++)
                {
                    var option = systemOptions.Nth(i);
                    string text = (await option.InnerTextAsync()).Trim();

                    if (string.Equals(text, gameSystem, StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine($"✅ Found and clicked game system: {text}");
                        await option.ClickAsync();
                        break;
                    }
                }
            }

            await Task.Delay(2000);

                    var selectors = new[]
                    {
                $"li[cy-data='variant-select-V{variant}-selected-row']",
                $"li[cy-data='variant-select-V{variant}-row']"
                     };

            bool variantFound = false;

            foreach (var selector in selectors)
            {
                var switcherDivs = page.Locator("div[cy-data='switcher-controls']");
                int count = await switcherDivs.CountAsync();

                for (int i = 0; i < count; i++)
                {
                    var currentDiv = switcherDivs.Nth(i);
                    var variantLi = currentDiv.Locator(selector);

                    if (await variantLi.CountAsync() > 0 && await variantLi.First.IsVisibleAsync())
                    {
                        variantFound = true;

                        if (!selector.Contains("selected"))
                        {
                            Console.WriteLine($"🔀 Selecting variant V{variant}");
                            await variantLi.First.ClickAsync();
                        }

                        await Task.Delay(1500);

                        var marketsPara = page.Locator("text=Associated markets").Locator("xpath=following-sibling::p[1]");

                        if (await marketsPara.CountAsync() > 0)
                        {
                            string text = await marketsPara.First.InnerTextAsync();
                            Console.WriteLine($"🔍 Found markets in V{variant}: {text}");
                            var presentMarkets = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                            foreach (var market in presentMarkets)
                            {
                                if (!_marketToVariantsMap.ContainsKey(market))
                                    _marketToVariantsMap[market] = new List<string>();

                                if (!_marketToVariantsMap[market].Contains($"V{variant}"))
                                    _marketToVariantsMap[market].Add($"V{variant}");
                            }
                        }

                        return page;
                    }
                }
            }

            if (!variantFound)
            {
                Console.WriteLine($"⚠️ Variant V{variant} not found on the page. Will fallback later if needed.");

                // ✅ Attempt to read associated markets even if variant tab is missing
                var marketsPara = page.Locator("text=Associated markets").Locator("xpath=following-sibling::p[1]");

                if (await marketsPara.CountAsync() > 0)
                {
                    string text = await marketsPara.First.InnerTextAsync();
                    Console.WriteLine($"🔍 Found markets in fallback for V{variant}: {text}");
                    var presentMarkets = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                    foreach (var market in presentMarkets)
                    {
                        if (!_marketToVariantsMap.ContainsKey(market))
                            _marketToVariantsMap[market] = new List<string>();

                        if (!_marketToVariantsMap[market].Contains($"V{variant}"))
                            _marketToVariantsMap[market].Add($"V{variant}");
                    }
                }
            }

            return page;
        }
        public static string NormalizeGameNameWithVariant(string extractedGameName, string variant)
        {
            // Remove any trailing V followed by 2 digits (e.g., V97, V96, etc.)
            string cleanedGameName = Regex.Replace(extractedGameName, @"V\d{2}$", "", RegexOptions.IgnoreCase);
            if (variant.Equals("V96", StringComparison.OrdinalIgnoreCase))
                return cleanedGameName;
            // Add the desired variant
            return $"{cleanedGameName}{variant}";
        }






        public static async Task AppendNormalCrqLinksForMarkets(
            Dictionary<string, List<string>> marketToVariantsMap,
            string crqNumber,
            string gameName,
            string clientName,
            string version,
            bool isLive)
        {
            string normalCrqPath = Path.Combine(Directory.GetCurrentDirectory(), "Master_Links", "PGL.txt");
            string outputType = isLive ? "live" : "pgl";
            string targetFile = Path.Combine(Directory.GetCurrentDirectory(), "Links", $"{crqNumber}_{outputType}.txt");

            if (!File.Exists(normalCrqPath))
            {
                Console.WriteLine("❌ Master link file not found.");
                return;
            }

            var lines = await File.ReadAllLinesAsync(normalCrqPath);
            var outputLinks = new List<string>();
            string currentMarket = null;
            string formattedVersion = version.Replace('.', '_');

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.EndsWith(":"))
                {
                    currentMarket = line.TrimEnd(':').Trim();
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(currentMarket) && line.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    if (!marketToVariantsMap.TryGetValue(currentMarket, out var variants) || variants.Count == 0)
                        continue;

                    foreach (var variant in variants)
                    {
                        string gameNameVariant = NormalizeGameNameWithVariant(gameName, variant);
                        string gameNameVariantDesktop = gameNameVariant + "Desktop";

                        string updatedLink = line
                            .Replace("/gamenameDesktop/", $"/{gameNameVariantDesktop}/", StringComparison.OrdinalIgnoreCase)
                            .Replace("=gamenameDesktop&", $"={gameNameVariantDesktop}&", StringComparison.OrdinalIgnoreCase)
                            .Replace("/gamename/", $"/{gameNameVariant}/", StringComparison.OrdinalIgnoreCase)
                            .Replace("=gamename&", $"={gameNameVariant}&", StringComparison.OrdinalIgnoreCase);

                        if (!isLive)
                        {
                            updatedLink = updatedLink
                                .Replace("GameVersion=gamenameDesktop_engine_0_0_0_0", $"GameVersion={gameName}_{clientName}_{formattedVersion}", StringComparison.OrdinalIgnoreCase)
                                .Replace("GameVersion=gamename_engine_0_0_0_0", $"GameVersion={gameName}_{clientName}_{formattedVersion}", StringComparison.OrdinalIgnoreCase)
                                .Replace("gamepath=/mgs/gamename", $"gamepath=/mgs/{gameName}", StringComparison.OrdinalIgnoreCase);
                        }
                        else
                        {
                            updatedLink = Regex.Replace(updatedLink, @"[&?]GameVersion=[^&]+", "", RegexOptions.IgnoreCase);
                            updatedLink = Regex.Replace(updatedLink, @"[&?]gamepath=[^&]+", "", RegexOptions.IgnoreCase);
                            updatedLink = updatedLink.TrimEnd('&', '?');
                        }

                        outputLinks.Add($"[{currentMarket}] ({variant}) {updatedLink}");
                    }

                    outputLinks.Add("");
                }
            }

            if (outputLinks.Count > 0)
            {
                Console.WriteLine("📂 Writing links to CRQ file...");
                await File.AppendAllLinesAsync(targetFile, new[] { "\nNormal CRQ Market Links:" });
                await File.AppendAllLinesAsync(targetFile, outputLinks);
            }
        }

        public static async Task RunAsync()
        {
            Env.Load();

            // Ask for mode
            Console.WriteLine("Select mode: Live / PGL / Batch");
            string mode = Console.ReadLine()?.Trim().ToLowerInvariant();



            // Proceed with Live or PGL
            bool isLive = mode == "live";
            string outputType = isLive ? "live" : "pgl";

            string username = Environment.GetEnvironmentVariable("OKTA_USERNAME");
            string password = Environment.GetEnvironmentVariable("OKTA_PASSWORD");
            string loginUrl = Environment.GetEnvironmentVariable("GTP_LINK");

            Console.Write("Enter CRQ number: ");
            string crqNumber = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(crqNumber)) return;

            Console.Write("Enter Versions (comma-separated): ");
            string[] variants = Console.ReadLine()?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            Console.Write("Enter GTP target URL (signoff page): ");
            string targetUrl = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(targetUrl)) return;

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = false
            });

            var context = await browser.NewContextAsync();
            var page = await context.NewPageAsync();

            if (mode == "batch")
            {
                await BatchProcessor.RunBatchAsync(page, crqNumber, targetUrl, username, password, loginUrl, isLive);
                return;
            }

            var loginHelper = new LoginHelper();
            Console.WriteLine("🔐 Logging into GTP...");
            await loginHelper.LoginInContextAsync(page, loginUrl, username, password);

            var newPage = await context.NewPageAsync();
            Console.WriteLine($"🌐 Navigating to {targetUrl}...");
            await newPage.GotoAsync(targetUrl);

            Console.WriteLine("📝 Clicking 'View signed off artifacts'...");
            var artifactButton = await newPage.WaitForSelectorAsync("span.mui-jss-MuiButton-label:text('View signed off artifacts')");
            if (artifactButton != null) await artifactButton.ClickAsync();

            await Task.Delay(2000);

            var gtp = new GTP();
            foreach (var variant in variants)
                await gtp.SelectGameSystemAndParseMarketsAsync(newPage, variant.Replace("V", ""), "Veyron");

            var devDeployLink = await newPage.QuerySelectorAsync("a[href*='https://devdeploy.mgsops.net/app#/projects/System-Client-']");
            if (devDeployLink == null)
            {
                Console.WriteLine("❌ Dev Deploy link not found.");
                return;
            }

            var devDeployUrl = await devDeployLink.GetAttributeAsync("href");
            Console.WriteLine($"✅ Found Dev Deploy URL: {devDeployUrl}");

            var match = Regex.Match(devDeployUrl, @"System-Client-(?<client>[\w]+)-(?<game>[\w\d\-]+)/deployments/releases/(?<version>[\d\.\-rc]+)");
            if (!match.Success)
            {
                Console.WriteLine("❌ Failed to extract client/game/version from DevDeploy URL.");
                return;
            }

            string clientName = match.Groups["client"].Value;
            string gameNameRaw = match.Groups["game"].Value;
            string releaseVersionRaw = match.Groups["version"].Value;

            string gameName = gameNameRaw.Replace("-", "");
            string releaseVersion = Regex.Match(releaseVersionRaw, @"^\d+(\.\d+)*").Value;

            Console.WriteLine($"📦 Extracted Client: {clientName}, Game: {gameName}, Version: {releaseVersion}");

            string folderPath = Path.Combine(Directory.GetCurrentDirectory(), "Links");
            Directory.CreateDirectory(folderPath);
            string notesFile = Path.Combine(folderPath, $"{crqNumber}_{outputType}.txt");

            using (var writer = new StreamWriter(notesFile))
            {
                await writer.WriteLineAsync($"CRQ Number: {crqNumber}");
                await writer.WriteLineAsync($"Target URL: {targetUrl}");
                await writer.WriteLineAsync($"Game Name: {gameName}");
                await writer.WriteLineAsync($"Client Name: {clientName}");
                await writer.WriteLineAsync($"Release Version: {releaseVersion}");
                await writer.WriteLineAsync($"Variant Selected: {string.Join(", ", variants)}");
                await writer.WriteLineAsync("\nMarket to Variant Map:");

                foreach (var kvp in gtp.MarketToVariantsMap)
                    await writer.WriteLineAsync($"{kvp.Key} -> {string.Join(", ", kvp.Value)}");
            }

            await AppendNormalCrqLinksForMarkets(gtp.MarketToVariantsMap, crqNumber, gameName, clientName, releaseVersion, isLive);

            Console.WriteLine("✅ Finished. Browser will close in 10 seconds...");
            await Task.Delay(10000);
            await browser.CloseAsync();
        }
    }
}



