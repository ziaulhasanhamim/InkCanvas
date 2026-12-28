namespace InkCanvas.Core;

public readonly record struct RgbColor(byte R, byte G, byte B, byte A = 255)
{
    public static RgbColor FromHex(uint rgb, byte alpha = 255) =>
        new((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), alpha);

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
}

public sealed record EditorTheme
{
    public required string Name { get; init; }
    public required bool IsDark { get; init; }

    // Canvas & chrome
    public required RgbColor Background { get; init; }
    public required RgbColor GutterBackground { get; init; }
    public required RgbColor GutterDivider { get; init; }
    public required RgbColor Surface { get; init; }
    public required RgbColor SurfaceBorder { get; init; }
    public required RgbColor SurfaceHover { get; init; }
    public required RgbColor Accent { get; init; }
    public required RgbColor AccentSoft { get; init; }

    // Text & editor chrome
    public required RgbColor Foreground { get; init; }
    public required RgbColor MutedForeground { get; init; }
    public required RgbColor LineNumber { get; init; }
    public required RgbColor LineNumberActive { get; init; }
    public required RgbColor ActiveLine { get; init; }
    public required RgbColor Selection { get; init; }
    public required RgbColor Caret { get; init; }
    public required RgbColor FindMatch { get; init; }
    public required RgbColor FindMatchActive { get; init; }
    public required RgbColor ScrollbarThumb { get; init; }

    // Syntax tokens
    public required RgbColor TokenKeyword { get; init; }
    public required RgbColor TokenType { get; init; }
    public required RgbColor TokenString { get; init; }
    public required RgbColor TokenNumber { get; init; }
    public required RgbColor TokenComment { get; init; }
    public required RgbColor TokenPunctuation { get; init; }
    public required RgbColor TokenHeading { get; init; }
    public required RgbColor TokenInlineCode { get; init; }
    public required RgbColor TokenProperty { get; init; }
    public required RgbColor TokenBoolean { get; init; }
    public required RgbColor TokenLink { get; init; }

    public RgbColor ColorForToken(TokenKind kind) => kind switch
    {
        TokenKind.Keyword => TokenKeyword,
        TokenKind.TypeName => TokenType,
        TokenKind.String => TokenString,
        TokenKind.Number => TokenNumber,
        TokenKind.Comment => TokenComment,
        TokenKind.Punctuation => TokenPunctuation,
        TokenKind.Heading => TokenHeading,
        TokenKind.InlineCode => TokenInlineCode,
        TokenKind.Property => TokenProperty,
        TokenKind.BooleanOrNull => TokenBoolean,
        TokenKind.Link => TokenLink,
        _ => Foreground,
    };

    /// <summary>Calm slate charcoal palette — low contrast fatigue, restrained accents.</summary>
    public static EditorTheme SlateDark { get; } = new()
    {
        Name = "Slate",
        IsDark = true,
        Background = RgbColor.FromHex(0x14171D),
        GutterBackground = RgbColor.FromHex(0x111419),
        GutterDivider = RgbColor.FromHex(0x232934),
        Surface = RgbColor.FromHex(0x1A1E26),
        SurfaceBorder = RgbColor.FromHex(0x28303D),
        SurfaceHover = RgbColor.FromHex(0x232935),
        Accent = RgbColor.FromHex(0x6C9BCB),
        AccentSoft = RgbColor.FromHex(0x6C9BCB, 46),

        Foreground = RgbColor.FromHex(0xD7DCE5),
        MutedForeground = RgbColor.FromHex(0x8892A4),
        LineNumber = RgbColor.FromHex(0x525B6B),
        LineNumberActive = RgbColor.FromHex(0xB9C2D0),
        ActiveLine = RgbColor.FromHex(0x1D222B),
        Selection = RgbColor.FromHex(0x3E5A7A, 128),
        Caret = RgbColor.FromHex(0x9EC1E6),
        FindMatch = RgbColor.FromHex(0xB3924B, 64),
        FindMatchActive = RgbColor.FromHex(0xD4A857, 125),
        ScrollbarThumb = RgbColor.FromHex(0x465061, 140),

        TokenKeyword = RgbColor.FromHex(0xA4B8DC),
        TokenType = RgbColor.FromHex(0x86C5BD),
        TokenString = RgbColor.FromHex(0x9FC090),
        TokenNumber = RgbColor.FromHex(0xCFA782),
        TokenComment = RgbColor.FromHex(0x657082),
        TokenPunctuation = RgbColor.FromHex(0x8E97A8),
        TokenHeading = RgbColor.FromHex(0xB5C9E8),
        TokenInlineCode = RgbColor.FromHex(0x9FC090),
        TokenProperty = RgbColor.FromHex(0x98B4D4),
        TokenBoolean = RgbColor.FromHex(0xC99FB0),
        TokenLink = RgbColor.FromHex(0x86B4CF),
    };

    /// <summary>Warm off-white paper palette — crisp ink hierarchy without stark glare.</summary>
    public static EditorTheme PaperLight { get; } = new()
    {
        Name = "Paper",
        IsDark = false,
        Background = RgbColor.FromHex(0xF8F7F4),
        GutterBackground = RgbColor.FromHex(0xF1EFEA),
        GutterDivider = RgbColor.FromHex(0xE2DFD7),
        Surface = RgbColor.FromHex(0xEFEDE8),
        SurfaceBorder = RgbColor.FromHex(0xDAD6CC),
        SurfaceHover = RgbColor.FromHex(0xE7E4DC),
        Accent = RgbColor.FromHex(0x3D6388),
        AccentSoft = RgbColor.FromHex(0x3D6388, 30),

        Foreground = RgbColor.FromHex(0x23262E),
        MutedForeground = RgbColor.FromHex(0x646A75),
        LineNumber = RgbColor.FromHex(0x9B978C),
        LineNumberActive = RgbColor.FromHex(0x3E434D),
        ActiveLine = RgbColor.FromHex(0xEFECE4),
        Selection = RgbColor.FromHex(0x7FA6CC, 86),
        Caret = RgbColor.FromHex(0x2B4D6F),
        FindMatch = RgbColor.FromHex(0xD9B55C, 82),
        FindMatchActive = RgbColor.FromHex(0xC7982A, 128),
        ScrollbarThumb = RgbColor.FromHex(0x8C877C, 120),

        TokenKeyword = RgbColor.FromHex(0x3C5E8C),
        TokenType = RgbColor.FromHex(0x2E6F6B),
        TokenString = RgbColor.FromHex(0x476F3E),
        TokenNumber = RgbColor.FromHex(0x8F5B32),
        TokenComment = RgbColor.FromHex(0x868B94),
        TokenPunctuation = RgbColor.FromHex(0x5E636E),
        TokenHeading = RgbColor.FromHex(0x2A476E),
        TokenInlineCode = RgbColor.FromHex(0x476F3E),
        TokenProperty = RgbColor.FromHex(0x365C7D),
        TokenBoolean = RgbColor.FromHex(0x7B4B64),
        TokenLink = RgbColor.FromHex(0x2C6487),
    };
}
