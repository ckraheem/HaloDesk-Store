using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.Actions.Tests.Clipboard;

/// <summary>The before-and-after examples in the ring editor show what the actions really do.</summary>
public class GuideExampleTests
{
    public static TheoryData<string, Type> Examples() => new()
    {
        { "clipboard.trimWhitespace", typeof(TrimWhitespaceTransform) },
        { "clipboard.upper", typeof(UpperCaseTransform) },
        { "clipboard.lower", typeof(LowerCaseTransform) },
        { "clipboard.titleCase", typeof(TitleCaseTransform) },
        { "clipboard.formatJson", typeof(FormatJsonTransform) },
        { "clipboard.minifyJson", typeof(MinifyJsonTransform) },
        { "clipboard.formatSql", typeof(FormatSqlTransform) },
        { "clipboard.sqlInList", typeof(SqlInListTransform) },
        { "clipboard.sqlComment", typeof(SqlCommentTransform) },
        { "clipboard.base64Encode", typeof(Base64EncodeTransform) },
        { "clipboard.base64Decode", typeof(Base64DecodeTransform) },
        { "clipboard.urlEncode", typeof(UrlEncodeTransform) },
        { "clipboard.urlDecode", typeof(UrlDecodeTransform) },
    };

    [Theory]
    [MemberData(nameof(Examples))]
    public void Example_is_true(string id, Type transform)
    {
        var guide = ActionGuide.For(id, new Dictionary<string, string>(), string.Empty);
        var result = ((ITextTransform)Activator.CreateInstance(transform)!).Transform(guide.Before);
        result.Error.Should().BeNull();
        result.Output!.ReplaceLineEndings().Should().Be(guide.After);
    }
}
