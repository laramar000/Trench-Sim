using Client.Core;

namespace Client.Tests;

// Stage M1: the Credits screen names every author and licence the art list (client/assets/ASSETS.md) gives, so a new
// asset cannot ship without its credit. The web page has no Credits screen: its web/licences.txt is held to the same list,
// and to the licence of every library and font it ships with.
public class CreditsTests
{
    private static readonly string Licences = File.ReadAllText(Path.Combine(Repository.Root, "web", "licences.txt"));

    private static readonly string Words = string.Join("\n", Credits.Entries.Select(e => $"{e.Heading}: {e.Text}"));

    [Fact]
    public void EveryAssetAuthorAndLicenceIsCredited()
    {
        var rows = File.ReadAllLines(Path.Combine(Repository.Root, "client", "assets", "ASSETS.md"))
            .Where(l => l.StartsWith("| `", StringComparison.Ordinal))
            .Select(l => l.Split('|'))
            .ToList();
        Assert.NotEmpty(rows);
        foreach (var cells in rows)
        {
            var (author, licence) = (cells[3].Trim(), cells[4].Trim());
            // Each named person or group (the parts before any bracketed role), and the licence.
            foreach (var name in author.Split(';').Select(a => a.Split('(')[0].Trim()).Where(a => a.Length > 0))
            {
                foreach (var person in name.Split(',').Select(p => p.Trim()))
                {
                    Assert.Contains(person, Words, StringComparison.Ordinal);
                    Assert.Contains(person, Licences, StringComparison.Ordinal);
                }
            }
            Assert.Contains(licence == "Original" ? "Original" : licence, Words, StringComparison.Ordinal);
            Assert.Contains(licence == "Original" ? "Original" : licence, Licences, StringComparison.Ordinal);
        }
    }

    // The page ships three.js, the .NET runtime and its fonts: each with its licence in full, the fonts' beside them too.
    [Fact]
    public void TheWebPageShipsEveryLicence()
    {
        foreach (var words in new[] { "three.js authors", ".NET Foundation and Contributors", "Permission is hereby granted, free of charge", "Poly Haven", "MakeHuman" })
        {
            Assert.Contains(words, Licences, StringComparison.Ordinal);
        }
        var fonts = Path.Combine(Repository.Root, "web", "src", "skin", "fonts");
        var shipped = Directory.GetFiles(fonts, "*.woff2");
        Assert.NotEmpty(shipped);
        foreach (var font in shipped)
        {
            var licence = File.ReadAllText(Path.Combine(fonts, Path.GetFileNameWithoutExtension(font).Split('-')[0] + "-OFL.txt")).Trim();
            Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", licence, StringComparison.Ordinal);
            Assert.Contains(licence, Licences, StringComparison.Ordinal);
        }
        Assert.Contains("licences.txt", File.ReadAllText(Path.Combine(Repository.Root, "web", "scripts", "prepare.mjs")), StringComparison.Ordinal);
    }

    // The page's Settings end with the notice in one line, straight from here.
    [Fact]
    public void TheWebPageShowsTheNoticeInSettings()
    {
        foreach (var words in new[] { "unofficial", "non-profit fan project", "not affiliated with", "endorsed" })
        {
            Assert.Contains(words, Credits.ShortNotice, StringComparison.Ordinal);
        }
        Assert.Contains("this.info.notice", File.ReadAllText(Path.Combine(Repository.Root, "web", "src", "menu.ts")), StringComparison.Ordinal);
    }

    // Jason 2026-10-29: the game says it is an unofficial, non-profit fan project with no tie to Trench Crusade.
    [Fact]
    public void TheFanProjectNoticeIsShown()
    {
        var notice = Assert.Single(Credits.Entries, e => e.Heading == Credits.NoticeHeading).Text;
        foreach (var words in new[] { "unofficial", "non-profit fan project", "not affiliated with", "endorsed", "Trench Crusade", "not for sale" })
        {
            Assert.Contains(words, notice, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheEngineAndRuntimeAreCredited()
    {
        Assert.Contains("Godot Engine", Words, StringComparison.Ordinal);
        Assert.Contains(".NET", Words, StringComparison.Ordinal);
        Assert.All(Credits.Entries, e => Assert.False(string.IsNullOrWhiteSpace(e.Text)));
    }
}
