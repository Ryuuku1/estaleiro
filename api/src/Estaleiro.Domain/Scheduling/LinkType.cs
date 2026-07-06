namespace Estaleiro.Domain.Scheduling;

/// <summary>Dependency link types, MS Project semantics (§10.2).</summary>
public enum LinkType
{
    /// <summary>Successor starts after the predecessor finishes (FS).</summary>
    FinishToStart = 0,

    /// <summary>Successor starts after the predecessor starts (SS).</summary>
    StartToStart = 1,

    /// <summary>Successor finishes after the predecessor finishes (FF).</summary>
    FinishToFinish = 2,

    /// <summary>Successor finishes after the predecessor starts (SF).</summary>
    StartToFinish = 3,
}

/// <summary>Notation helpers for <see cref="LinkType"/>.</summary>
public static class LinkTypeExtensions
{
    /// <summary>
    /// Portuguese MS Project notation (§6): FS is shown as the bare predecessor id, SS = "II",
    /// FF = "CC", SF = "IC".
    /// </summary>
    public static string ToPtNotation(this LinkType type) => type switch
    {
        LinkType.FinishToStart => "",
        LinkType.StartToStart => "II",
        LinkType.FinishToFinish => "CC",
        LinkType.StartToFinish => "IC",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown link type."),
    };

    /// <summary>English two-letter abbreviation: FS, SS, FF, SF.</summary>
    public static string ToAbbreviation(this LinkType type) => type switch
    {
        LinkType.FinishToStart => "FS",
        LinkType.StartToStart => "SS",
        LinkType.FinishToFinish => "FF",
        LinkType.StartToFinish => "SF",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown link type."),
    };

    /// <summary>Parses the English two-letter abbreviation (FS, SS, FF, SF).</summary>
    public static LinkType ParseAbbreviation(string abbreviation) => abbreviation switch
    {
        "FS" => LinkType.FinishToStart,
        "SS" => LinkType.StartToStart,
        "FF" => LinkType.FinishToFinish,
        "SF" => LinkType.StartToFinish,
        _ => throw new FormatException($"Unknown link type abbreviation '{abbreviation}'."),
    };
}
