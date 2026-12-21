using System.Globalization;
using HaloDesk.Actions.Clipboard;
using HaloDesk.Actions.Clipboard.Transforms;

namespace HaloDesk.Actions.Tests.Clipboard;

public class TransformTests
{
    private static string Ok(ITextTransform transform, string input)
    {
        var result = transform.Transform(input);
        result.Error.Should().BeNull();
        result.Success.Should().BeTrue();
        return result.Output!;
    }

    private static string Fail(ITextTransform transform, string input)
    {
        var result = transform.Transform(input);
        result.Success.Should().BeFalse();
        result.Output.Should().BeNull();
        result.Error.Should().NotBeNullOrWhiteSpace();
        return result.Error!;
    }

    public static TheoryData<string> AllTransformIds() => [.. ClipboardServiceCollectionExtensions.Transforms.Select(t => t.Id)];

    [Theory]
    [MemberData(nameof(AllTransformIds))]
    public void Every_transform_has_unique_metadata_and_never_throws_on_hostile_input(string id)
    {
        var transform = ClipboardServiceCollectionExtensions.Transforms.Single(t => t.Id == id);
        transform.Title.Should().NotBeNullOrWhiteSpace();
        transform.Icon.Should().NotBeNullOrEmpty();

        foreach (var input in new[] { string.Empty, "   ", "\0\uFFFF\uD800", "{\"a\":", "%%%", new string('x', 200_000), "'unterminated" })
        {
            var act = () => transform.Transform(input);
            act.Should().NotThrow();
        }
    }

    [Fact]
    public void Transform_ids_are_unique() =>
        ClipboardServiceCollectionExtensions.Transforms.Select(t => t.Id).Should().OnlyHaveUniqueItems();

    [Theory]
    [MemberData(nameof(AllTransformIds))]
    public void Empty_clipboard_fails_except_for_generators(string id)
    {
        var transform = ClipboardServiceCollectionExtensions.Transforms.Single(t => t.Id == id);
        var result = transform.Transform("  ");

        result.Success.Should().Be(!transform.RequiresInput);
    }

    // JSON

    [Fact]
    public void FormatJson_indents_with_two_spaces_and_keeps_non_ascii()
    {
        Ok(new FormatJsonTransform(), """{"name":"Zoë","tags":[1,2]}""")
            .ReplaceLineEndings("\n").Should().Be("{\n  \"name\": \"Zoë\",\n  \"tags\": [\n    1,\n    2\n  ]\n}");
    }

    [Fact]
    public void MinifyJson_removes_whitespace_and_tolerates_comments()
    {
        Ok(new MinifyJsonTransform(), "{\n  // c\n  \"a\": [ 1, 2 ],\n}").Should().Be("""{"a":[1,2]}""");
    }

    [Fact]
    public void Invalid_json_fails_with_the_line()
    {
        Fail(new FormatJsonTransform(), "{\n  \"a\": oops\n}").Should().Contain("line 2");
        Fail(new MinifyJsonTransform(), "not json");
    }

    // SQL

    [Fact]
    public void FormatSql_puts_clauses_on_lines_and_uppercases_keywords()
    {
        var output = Ok(new FormatSqlTransform(), "select a, b from users u left join orders o on o.user_id = u.id where u.active = 1 and o.total > 10 order by a").ReplaceLineEndings("\n");

        output.Should().Be(
            "SELECT a,\n" +
            "\tb\n" +
            "FROM users u\n" +
            "LEFT JOIN orders o ON o.user_id = u.id\n" +
            "WHERE u.active = 1\n" +
            "\tAND o.total > 10\n" +
            "ORDER BY a");
    }

    [Fact]
    public void FormatSql_keeps_strings_comments_and_function_calls_intact()
    {
        var output = Ok(new FormatSqlTransform(), "select count(*), 'it''s from here' as s -- note\nfrom [my table] where x between 1 and 5");

        output.Should().Contain("COUNT(*)");
        output.Should().Contain("'it''s from here'");
        output.Should().Contain("-- note");
        output.Should().Contain("[my table]");
        output.Should().Contain("BETWEEN 1 AND 5"); // BETWEEN's AND does not break the line
    }

    [Fact]
    public void FormatSql_indents_subqueries()
    {
        var output = Ok(new FormatSqlTransform(), "select * from (select id from t) x where id in (1, 2)").ReplaceLineEndings("\n");

        output.Should().Contain("FROM (\n\tSELECT id\n\tFROM t\n) x");
        output.Should().Contain("IN (1, 2)");
    }

    [Fact]
    public void FormatSql_keeps_within_group_on_one_line()
    {
        var output = Ok(new FormatSqlTransform(), "select string_agg(name, ', ') within group (order by name) from t group by a").ReplaceLineEndings("\n");

        output.Should().Contain("STRING_AGG(name, ', ') WITHIN GROUP (ORDER BY name)\n");
        output.Should().Contain("\nGROUP BY a");
    }

    [Theory]
    [InlineData("select 'oops")]
    [InlineData("select /* unterminated")]
    [InlineData("select [bad")]
    public void FormatSql_rejects_unterminated_tokens(string sql) => Fail(new FormatSqlTransform(), sql);

    // Encoding

    [Theory]
    [InlineData("Hello, wörld!", "SGVsbG8sIHfDtnJsZCE=")]
    [InlineData("a", "YQ==")]
    public void Base64_round_trips_utf8(string text, string base64)
    {
        Ok(new Base64EncodeTransform(), text).Should().Be(base64);
        Ok(new Base64DecodeTransform(), base64).Should().Be(text);
    }

    [Fact]
    public void Base64Decode_accepts_url_safe_alphabet_missing_padding_and_line_breaks()
    {
        Ok(new Base64DecodeTransform(), "SGVsbG8s\r\nIHfDtnJsZCE").Should().Be("Hello, wörld!");
        Ok(new Base64DecodeTransform(), "aGk_").Should().Be("hi?"); // URL-safe "_" for "/", padding omitted
    }

    [Theory]
    [InlineData("not base64!!")]
    [InlineData("////")] // valid Base64 but not UTF-8 text
    public void Base64Decode_rejects_invalid_input(string input) => Fail(new Base64DecodeTransform(), input);

    [Fact]
    public void Url_round_trips()
    {
        var encoded = Ok(new UrlEncodeTransform(), "a b&c=ü/?");
        encoded.Should().Be("a%20b%26c%3D%C3%BC%2F%3F");
        Ok(new UrlDecodeTransform(), encoded).Should().Be("a b&c=ü/?");
    }

    [Fact]
    public void UrlDecode_treats_plus_as_space()
    {
        Ok(new UrlDecodeTransform(), "q=hello+world").Should().Be("q=hello world");
    }

    [Theory]
    [InlineData("100%")]
    [InlineData("%zz")]
    [InlineData("%C3")] // truncated UTF-8 sequence
    public void UrlDecode_rejects_invalid_escapes(string input) => Fail(new UrlDecodeTransform(), input);

    // Case and whitespace

    [Fact]
    public void Case_transforms()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            Ok(new UpperCaseTransform(), "Hello World").Should().Be("HELLO WORLD");
            Ok(new LowerCaseTransform(), "Hello World").Should().Be("hello world");
            Ok(new TitleCaseTransform(), "the QUICK brown fox").Should().Be("The Quick Brown Fox");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void TrimWhitespace_collapses_spaces_and_blank_lines_and_keeps_crlf()
    {
        Ok(new TrimWhitespaceTransform(), "\r\n  a   b\t\tc  \r\n\r\n\r\n   d \r\n\r\n").Should().Be("a b c\r\n\r\nd");
    }

    [Fact]
    public void TrimWhitespace_keeps_lf_line_endings()
    {
        Ok(new TrimWhitespaceTransform(), " x \n y ").Should().Be("x\ny");
    }

    [Fact]
    public void PlainText_returns_the_text_unchanged() =>
        Ok(new PlainTextTransform(), "  keep  me ").Should().Be("  keep  me ");

    [Fact]
    public void NewGuid_ignores_input_and_returns_a_fresh_guid()
    {
        var first = Ok(new NewGuidTransform(), string.Empty);
        var second = Ok(new NewGuidTransform(), "anything");

        Guid.TryParseExact(first, "D", out _).Should().BeTrue();
        first.Should().NotBe(second);
    }

    [Fact]
    public void Failure_messages_never_contain_the_input()
    {
        const string secret = "s3cr3t-p@ss";

        Fail(new FormatJsonTransform(), secret).Should().NotContain(secret);
        Fail(new Base64DecodeTransform(), secret + "!").Should().NotContain(secret);
        Fail(new UrlDecodeTransform(), secret + "%").Should().NotContain(secret);
    }

    [Theory]
    [InlineData("1\r\n2\r\n3\r\n", "IN (1, 2, 3)")]
    [InlineData("10\n10\n 2.5 ", "IN (10, 2.5)")] // duplicates and blanks dropped
    [InlineData("Alice\nO'Brien\n", "IN ('Alice', 'O''Brien')")]
    [InlineData("'a', 'b'", "IN ('a', 'b')")] // an existing list is re-quoted, not double-quoted
    [InlineData("1\nabc", "IN ('1', 'abc')")] // mixed values are all quoted
    [InlineData("CustomerNo\r\n101\r\n102\r\n", "IN (101, 102)")] // a header row copied with the grid is dropped
    [InlineData("101\r\nNULL\r\n102", "IN (101, 102)")] // NULL cells are not values
    public void In_list_quotes_text_and_keeps_numbers(string input, string expected) =>
        Ok(new SqlInListTransform(), input).Should().Be(expected);

    [Fact]
    public void In_list_needs_values() => Fail(new SqlInListTransform(), " \n\t ").Should().NotBeEmpty();

    [Fact]
    public void Comment_toggles_line_comments_and_keeps_blank_lines()
    {
        var sql = "SELECT *\r\n\r\n  FROM dbo.Orders";

        var commented = Ok(new SqlCommentTransform(), sql);
        commented.Should().Be("-- SELECT *\r\n\r\n--   FROM dbo.Orders");
        Ok(new SqlCommentTransform(), commented).Should().Be(sql);
    }

    [Fact]
    public void Comment_comments_a_partly_commented_block() =>
        Ok(new SqlCommentTransform(), "-- a\nb").Should().Be("-- -- a\n-- b");
}
