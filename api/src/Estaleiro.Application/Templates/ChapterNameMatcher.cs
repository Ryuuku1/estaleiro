using System.Globalization;
using System.Text;

namespace Estaleiro.Application.Templates;

/// <summary>
/// Accent- and abbreviation-tolerant chapter-name matching (FR-2.4). Names are normalized
/// (uppercased, accents stripped, punctuation removed) and compared by a prefix-aware token-set
/// ratio so "INST. ELÉTRICAS" matches "INSTALAÇÕES ELÉTRICAS".
/// </summary>
public static class ChapterNameMatcher
{
    /// <summary>Below this confidence, a template chapter is reported as unmatched (null task).</summary>
    public const double MinimumConfidence = 0.4;

    /// <summary>Confidence 0..1 that two chapter names refer to the same specialty.</summary>
    public static double Score(string a, string b)
    {
        var tokensA = Tokenize(a);
        var tokensB = Tokenize(b);
        if (tokensA.Count == 0 || tokensB.Count == 0)
        {
            return 0;
        }

        var matched = 0;
        var usedB = new bool[tokensB.Count];
        foreach (var tokenA in tokensA)
        {
            for (var i = 0; i < tokensB.Count; i++)
            {
                if (!usedB[i] && TokensMatch(tokenA, tokensB[i]))
                {
                    usedB[i] = true;
                    matched++;
                    break;
                }
            }
        }

        return 2.0 * matched / (tokensA.Count + tokensB.Count);
    }

    /// <summary>Best match among <paramref name="candidates"/>, or default when none clears the threshold.</summary>
    public static (int Index, double Confidence) BestMatch(string target, IReadOnlyList<string> candidates)
    {
        var bestIndex = -1;
        var bestScore = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            var score = Score(target, candidates[i]);
            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        return bestScore >= MinimumConfidence ? (bestIndex, bestScore) : (-1, bestScore);
    }

    private static bool TokensMatch(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.Ordinal))
        {
            return true;
        }

        // Abbreviation: one token is a prefix of the other (e.g. INST → INSTALACOES).
        var (shorter, longer) = a.Length <= b.Length ? (a, b) : (b, a);
        return shorter.Length >= 3 && longer.StartsWith(shorter, StringComparison.Ordinal);
    }

    private static List<string> Tokenize(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ');
        }

        return builder.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t is not ("E" or "DE" or "DO" or "DA" or "DOS" or "DAS")) // PT stop words
            .ToList();
    }
}
