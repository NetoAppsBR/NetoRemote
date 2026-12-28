using System.Globalization;
using System.Text.RegularExpressions;

namespace NetoRemote.Core.Media;

public sealed record NextEpisodeResult(
    bool Found,
    bool IsAmbiguous,
    string? NextFilePath,
    string Message);

/// <summary>
/// Ordenação inteligente de episódios locais:
/// - Reconhece S01E02, S1E2, 1x02 e ordem natural numérica (2 antes de 10).
/// - Ignora legendas, samples, trailers e extras.
/// - Ao encerrar a temporada na pasta atual, procura a pasta da próxima temporada
///   (Season 2, Temporada 2, S02, T02).
/// - Se houver ambiguidade (ex.: dois arquivos empatados para o próximo episódio ou
///   múltiplas pastas candidatas), recusa abrir e avisa.
/// </summary>
public static partial class EpisodeOrdering
{
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mkv", ".mp4", ".avi", ".mov", ".m4v", ".webm", ".ts", ".wmv", ".mpg", ".mpeg"
    };

    private static readonly string[] IgnoredKeywords =
    [
        "sample", "trailer", "extra", "extras", "featurette", "bonus", "deleted", "behind the scenes", "making of", "teaser"
    ];

    [GeneratedRegex(@"[Ss](?<season>\d{1,2})[Ee](?<ep>\d{1,3})", RegexOptions.Compiled)]
    private static partial Regex SeasonEpisodeRegex();

    [GeneratedRegex(@"(?<!\d)(?<season>\d{1,2})[xX](?<ep>\d{1,3})(?!\d)", RegexOptions.Compiled)]
    private static partial Regex AltEpisodeRegex();

    [GeneratedRegex(@"^(?:season|temporada|s|t)\s*0*(?<num>\d{1,2})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SeasonFolderRegex();

    [GeneratedRegex(@"(\d+)", RegexOptions.Compiled)]
    private static partial Regex NumberChunkRegex();

    public static bool IsEligibleVideoFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return false;
        var ext = Path.GetExtension(filePath);
        if (!VideoExtensions.Contains(ext)) return false;

        var name = Path.GetFileNameWithoutExtension(filePath);
        foreach (var kw in IgnoredKeywords)
        {
            if (ContainsWholeWord(name, kw))
                return false;
        }
        return true;
    }

    public static (int? Season, int? Episode) TryParseSeasonEpisode(string fileName)
    {
        var m1 = SeasonEpisodeRegex().Match(fileName);
        if (m1.Success)
            return (int.Parse(m1.Groups["season"].Value, CultureInfo.InvariantCulture),
                    int.Parse(m1.Groups["ep"].Value, CultureInfo.InvariantCulture));

        var m2 = AltEpisodeRegex().Match(fileName);
        if (m2.Success)
            return (int.Parse(m2.Groups["season"].Value, CultureInfo.InvariantCulture),
                    int.Parse(m2.Groups["ep"].Value, CultureInfo.InvariantCulture));

        return (null, null);
    }

    public static int CompareNatural(string a, string b)
    {
        var partsA = NumberChunkRegex().Split(a);
        var partsB = NumberChunkRegex().Split(b);
        var len = Math.Min(partsA.Length, partsB.Length);

        for (var i = 0; i < len; i++)
        {
            if (string.Equals(partsA[i], partsB[i], StringComparison.OrdinalIgnoreCase))
                continue;

            if (long.TryParse(partsA[i], NumberStyles.None, CultureInfo.InvariantCulture, out var numA) &&
                long.TryParse(partsB[i], NumberStyles.None, CultureInfo.InvariantCulture, out var numB))
            {
                var cmp = numA.CompareTo(numB);
                if (cmp != 0) return cmp;
            }

            var strCmp = StringComparer.OrdinalIgnoreCase.Compare(partsA[i], partsB[i]);
            if (strCmp != 0) return strCmp;
        }

        return partsA.Length.CompareTo(partsB.Length);
    }

    public static IReadOnlyList<string> SortVideoFiles(IEnumerable<string> paths)
    {
        return paths
            .Where(IsEligibleVideoFile)
            .OrderBy(p =>
            {
                var (s, e) = TryParseSeasonEpisode(Path.GetFileName(p));
                return s.HasValue && e.HasValue ? 0 : 1;
            })
            .ThenBy(p => TryParseSeasonEpisode(Path.GetFileName(p)).Season ?? int.MaxValue)
            .ThenBy(p => TryParseSeasonEpisode(Path.GetFileName(p)).Episode ?? int.MaxValue)
            .ThenBy(Path.GetFileName, Comparer<string?>.Create((a, b) => CompareNatural(a ?? "", b ?? "")))
            .ToList();
    }

    public static NextEpisodeResult FindNextEpisode(string currentFilePath)
    {
        if (string.IsNullOrWhiteSpace(currentFilePath) || !File.Exists(currentFilePath))
            return new NextEpisodeResult(false, false, null, "Arquivo atual não encontrado no disco.");

        var currentDir = Path.GetDirectoryName(currentFilePath);
        if (string.IsNullOrEmpty(currentDir) || !Directory.Exists(currentDir))
            return new NextEpisodeResult(false, false, null, "Pasta do vídeo atual indisponível.");

        var sorted = SortVideoFiles(Directory.EnumerateFiles(currentDir));
        var currentIndex = -1;
        for (var i = 0; i < sorted.Count; i++)
        {
            if (string.Equals(Path.GetFullPath(sorted[i]), Path.GetFullPath(currentFilePath), StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
            return new NextEpisodeResult(false, false, null, "Vídeo atual não está na lista elegível da pasta.");

        var currentMeta = TryParseSeasonEpisode(Path.GetFileName(currentFilePath));

        // 1) Próximo episódio na mesma pasta
        if (currentIndex + 1 < sorted.Count)
        {
            var nextCandidate = sorted[currentIndex + 1];
            var nextMeta = TryParseSeasonEpisode(Path.GetFileName(nextCandidate));

            // Se o próximo arquivo tem o MESMO S/E do atual (ex.: versão duplicada), pula ou sinaliza ambiguidade
            if (currentMeta.Season.HasValue && currentMeta.Episode.HasValue &&
                nextMeta.Season == currentMeta.Season && nextMeta.Episode == currentMeta.Episode)
            {
                return new NextEpisodeResult(false, true, null,
                    $"Ambiguidade encontrada: existem múltiplos arquivos para S{currentMeta.Season:D2}E{currentMeta.Episode:D2}.");
            }

            // Verifica se existem 2 arquivos empatados para o próximo episódio
            if (nextMeta.Season.HasValue && nextMeta.Episode.HasValue && currentIndex + 2 < sorted.Count)
            {
                var afterNextMeta = TryParseSeasonEpisode(Path.GetFileName(sorted[currentIndex + 2]));
                if (afterNextMeta.Season == nextMeta.Season && afterNextMeta.Episode == nextMeta.Episode)
                {
                    return new NextEpisodeResult(false, true, null,
                        $"Ambiguidade encontrada: existem múltiplos arquivos para o próximo episódio S{nextMeta.Season:D2}E{nextMeta.Episode:D2}.");
                }
            }

            return new NextEpisodeResult(true, false, nextCandidate, $"Próximo episódio: {Path.GetFileName(nextCandidate)}");
        }

        // 2) Acabou a temporada atual -> procura pasta seguinte (Season N+1 / Temporada N+1)
        var currentFolderName = Path.GetFileName(currentDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var folderMatch = SeasonFolderRegex().Match(currentFolderName);
        int? currentSeasonNum = folderMatch.Success
            ? int.Parse(folderMatch.Groups["num"].Value, CultureInfo.InvariantCulture)
            : currentMeta.Season;

        var parentDir = Directory.GetParent(currentDir)?.FullName;
        if (currentSeasonNum.HasValue && !string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
        {
            var nextSeason = currentSeasonNum.Value + 1;
            var candidateDirs = Directory.EnumerateDirectories(parentDir)
                .Where(d =>
                {
                    var name = Path.GetFileName(d);
                    var m = SeasonFolderRegex().Match(name);
                    return m.Success && int.Parse(m.Groups["num"].Value, CultureInfo.InvariantCulture) == nextSeason;
                })
                .ToList();

            if (candidateDirs.Count > 1)
            {
                return new NextEpisodeResult(false, true, null,
                    $"Ambiguidade: encontrei mais de uma pasta para a temporada {nextSeason}.");
            }

            if (candidateDirs.Count == 1)
            {
                var nextSeasonFiles = SortVideoFiles(Directory.EnumerateFiles(candidateDirs[0]));
                if (nextSeasonFiles.Count == 0)
                    return new NextEpisodeResult(false, false, null, $"A pasta da temporada {nextSeason} não tem vídeos.");

                if (nextSeasonFiles.Count >= 2)
                {
                    var firstMeta = TryParseSeasonEpisode(Path.GetFileName(nextSeasonFiles[0]));
                    var secondMeta = TryParseSeasonEpisode(Path.GetFileName(nextSeasonFiles[1]));
                    if (firstMeta.Season.HasValue && firstMeta.Episode.HasValue &&
                        firstMeta.Season == secondMeta.Season && firstMeta.Episode == secondMeta.Episode)
                    {
                        return new NextEpisodeResult(false, true, null,
                            $"Ambiguidade na temporada {nextSeason}: múltiplos arquivos para o episódio 1.");
                    }
                }

                return new NextEpisodeResult(true, false, nextSeasonFiles[0],
                    $"Próxima temporada: {Path.GetFileName(nextSeasonFiles[0])}");
            }
        }

        return new NextEpisodeResult(false, false, null, "Você chegou ao último episódio disponível nesta pasta.");
    }

    private static bool ContainsWholeWord(string text, string keyword)
    {
        var pattern = $@"(^|[^a-zA-Z0-9]){Regex.Escape(keyword)}($|[^a-zA-Z0-9])";
        return Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
    }
}
