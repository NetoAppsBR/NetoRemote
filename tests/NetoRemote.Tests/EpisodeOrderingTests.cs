using NetoRemote.Core.Media;
using Xunit;

namespace NetoRemote.Tests;

public sealed class EpisodeOrderingTests : IDisposable
{
    private readonly string _tempRoot;

    public EpisodeOrderingTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "NetoRemote_EpTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { }
    }

    private string CreateFile(params string[] parts)
    {
        var full = Path.Combine(new[] { _tempRoot }.Concat(parts).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "dummy");
        return full;
    }

    [Fact]
    public void FindNextEpisode_S01E01_FindsS01E02_AndIgnoresSubtitlesAndSamples()
    {
        var ep1 = CreateFile("Serie", "Serie.S01E01.mkv");
        CreateFile("Serie", "Serie.S01E01.srt");
        CreateFile("Serie", "Serie.S01E01.sample.mkv");
        CreateFile("Serie", "Serie.Extra.mkv");
        var ep2 = CreateFile("Serie", "Serie.S01E02.mkv");

        var next = EpisodeOrdering.FindNextEpisode(ep1);

        Assert.True(next.Found);
        Assert.False(next.IsAmbiguous);
        Assert.Equal(ep2, next.NextFilePath);
    }

    [Fact]
    public void FindNextEpisode_Supports1x02AndNaturalOrdering2Before10()
    {
        var ep1 = CreateFile("Natural", "Episodio 1.mkv");
        var ep2 = CreateFile("Natural", "Episodio 2.mkv");
        CreateFile("Natural", "Episodio 10.mkv");

        var next = EpisodeOrdering.FindNextEpisode(ep1);
        Assert.True(next.Found);
        Assert.Equal(ep2, next.NextFilePath);

        var alt1 = CreateFile("Alt", "Show 1x02.mp4");
        var alt2 = CreateFile("Alt", "Show 1x03.mp4");
        var nextAlt = EpisodeOrdering.FindNextEpisode(alt1);
        Assert.True(nextAlt.Found);
        Assert.Equal(alt2, nextAlt.NextFilePath);
    }

    [Fact]
    public void FindNextEpisode_EndOfSeason_FindsNextSeasonFolder()
    {
        var s1Last = CreateFile("MinhaSerie", "Temporada 1", "MinhaSerie.S01E10.mkv");
        var s2First = CreateFile("MinhaSerie", "Temporada 2", "MinhaSerie.S02E01.mkv");

        var next = EpisodeOrdering.FindNextEpisode(s1Last);

        Assert.True(next.Found);
        Assert.False(next.IsAmbiguous);
        Assert.Equal(s2First, next.NextFilePath);
    }

    [Fact]
    public void FindNextEpisode_AmbiguousDuplicateEpisode_RefusesToOpen()
    {
        var ep1 = CreateFile("Amb", "Show.S01E01.mkv");
        CreateFile("Amb", "Show.S01E02.720p.mkv");
        CreateFile("Amb", "Show.S01E02.1080p.mkv");

        var next = EpisodeOrdering.FindNextEpisode(ep1);

        Assert.False(next.Found);
        Assert.True(next.IsAmbiguous);
        Assert.Null(next.NextFilePath);
    }

    [Fact]
    public void FindNextEpisode_AmbiguousNextSeasonFolders_RefusesToOpen()
    {
        var s1Last = CreateFile("AmbSeason", "Season 1", "Show.S01E08.mkv");
        CreateFile("AmbSeason", "Season 2", "Show.S02E01.mkv");
        CreateFile("AmbSeason", "Temporada 2", "Show.S02E01.mkv");

        var next = EpisodeOrdering.FindNextEpisode(s1Last);

        Assert.False(next.Found);
        Assert.True(next.IsAmbiguous);
        Assert.Null(next.NextFilePath);
    }
}
