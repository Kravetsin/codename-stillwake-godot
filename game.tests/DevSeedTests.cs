using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Stillwake.Game.Dev;
using Stillwake.Sim;
using Stillwake.Sim.Crew;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>
/// Dev scenarios write heroes straight into a save. A scenario needs Godot and is not built here, so the Godot-free seed
/// (<see cref="DieDemo"/>) is loaded, and every hero any seed writes is held to the fields a saved <see cref="Hero"/> has.
/// </summary>
public class DevSeedTests
{
    private static string Here([CallerFilePath] string path = "") => path;

    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, ".."));

    /// <summary>A hero's literal in a seed: the object put into a save's <c>heroes</c>, up to its closing brace.</summary>
    private static readonly Regex HeroLiteral = new(@"\[""heroes""\]\s*=\s*new JsonArray\(new JsonObject\s*\{(?<body>.*?)\n\s*\}\);", RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex Key = new(@"^\s*\[""(?<key>\w+)""\]\s*=", RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>The names a saved hero's fields take, as the save writes them.</summary>
    private static readonly HashSet<string> Fields =
        [.. typeof(Hero).GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))];

    /// <summary>Each key of a hero <paramref name="text"/> writes that a saved hero has no field for.</summary>
    public static IEnumerable<string> Unknown(string text) =>
        HeroLiteral.Matches(text).SelectMany(m => Key.Matches(m.Groups["body"].Value)).Select(k => k.Groups["key"].Value).Where(k => !Fields.Contains(k));

    [Fact]
    public void TheDeathSeedLoadsItsHeroAtTheSpawn()
    {
        var m = new Registry();
        var world = World.Create(1, Registry.Wreck, m.All);
        var fresh = new Registry();
        world = DieDemo.Seed(world, () => fresh.All);
        Assert.Equal(fresh.Grid.SpotOf(fresh.Crew.Spawn), fresh.Crew.HeroOf(0)!.At);
    }

    [Fact]
    public void EverySeedWritesAHeroOnlyByFieldsASavedHeroHas()
    {
        var found = Directory.EnumerateFiles(Path.Combine(Root, "game"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Split('/').Any(p => p is "bin" or "obj" or ".godot"))
            .SelectMany(f => Unknown(File.ReadAllText(f)).Select(k => $"{Path.GetRelativePath(Root, f)}: {k}"))
            .ToList();
        Assert.True(found.Count == 0, "A seeded hero names a field Hero does not have:\n" + string.Join('\n', found));
        Assert.True(HeroLiteral.Matches(File.ReadAllText(Path.Combine(Root, "game", "dev", "BreatheDemo.cs"))).Count == 1, "the guard reads no hero");
    }

    [Fact]
    public void TheGuardBites()
    {
        const string seed = """
            root["slices"]!["crew"]!["heroes"] = new JsonArray(new JsonObject
            {
                ["id"] = 0,
                ["cell"] = start,
                ["at"] = new JsonObject { ["x"] = 1, ["y"] = 2 },
                ["air"] = 2,
            });
            """;
        Assert.Equal(["cell"], Unknown(seed));
    }
}
