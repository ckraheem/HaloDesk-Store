using System.Text;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>
/// <c>clipboard.formatSql</c>: a small, dialect-neutral SQL formatter. Upper-cases keywords, starts each clause on its own line,
/// puts select-list items and AND/OR conditions on indented lines, and indents sub-queries. String literals, quoted identifiers
/// and comments are copied unchanged.
/// </summary>
public sealed class FormatSqlTransform : TextTransform
{
    /// <summary>Character used for indentation. Use ' ' with <see cref="IndentWidth"/> = 4 for four spaces.</summary>
    private const char IndentChar = '\t';

    /// <summary>Number of <see cref="IndentChar"/> characters per indentation level.</summary>
    private const int IndentWidth = 1;

    /// <summary>Column lists / VALUES rows longer than this are split one item per line.</summary>
    private const int MaxInlineListLength = 80;

    /// <summary>EXEC calls longer than this (or with 4+ arguments) put each argument on its own line.</summary>
    private const int MaxInlineExecLength = 100;

    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "DISTINCT", "TOP", "PERCENT", "TIES", "FROM", "WHERE", "AND", "OR", "NOT", "IN", "IS", "NULL", "LIKE",
        "BETWEEN", "EXISTS", "GROUP", "ORDER", "BY", "HAVING", "OFFSET", "FETCH", "NEXT", "ROWS", "ROW", "ONLY",
        "UNION", "ALL", "EXCEPT", "INTERSECT", "INSERT", "INTO", "VALUES", "UPDATE", "SET", "DELETE", "MERGE",
        "USING", "MATCHED", "TARGET", "SOURCE", "THEN", "WHEN", "CASE", "ELSE", "END", "JOIN", "INNER", "LEFT", "RIGHT",
        "FULL", "OUTER", "CROSS", "APPLY", "ON", "AS", "ASC", "DESC", "WITH", "OVER", "PARTITION", "CREATE", "ALTER",
        "DROP", "TRUNCATE", "TABLE", "VIEW", "INDEX", "PRIMARY", "KEY", "FOREIGN", "REFERENCES", "DEFAULT",
        "CONSTRAINT", "UNIQUE", "CLUSTERED", "NONCLUSTERED", "IDENTITY", "CHECK", "ADD", "COLUMN", "COUNT", "SUM",
        "MIN", "MAX", "AVG", "CAST", "CONVERT", "TRY_CAST", "TRY_CONVERT", "COALESCE", "ISNULL", "OUTPUT", "DECLARE",
        "BEGIN", "IF", "WHILE", "BREAK", "CONTINUE", "RETURN", "RETURNS", "EXEC", "EXECUTE", "PROC", "PROCEDURE",
        "FUNCTION", "TRIGGER", "PRINT", "RAISERROR", "THROW", "TRY", "CATCH", "TRAN", "TRANSACTION", "COMMIT",
        "ROLLBACK", "SAVE", "GO", "USE", "NOCOUNT", "XACT_ABORT", "ANSI_NULLS", "QUOTED_IDENTIFIER", "OFF", "CURSOR",
        "FOR", "OPEN", "CLOSE", "DEALLOCATE", "GOTO", "WAITFOR", "DELAY", "NOLOCK", "OPTION", "RECOMPILE", "AFTER",
        "INSTEAD", "OF", "READONLY", "OUT", "SCHEMABINDING", "ENCRYPTION", "ROLLUP", "CUBE", "ESCAPE", "COLLATE",
        "WITHIN",
    };

    /// <summary>Keywords used like functions: no space before their "(".</summary>
    private static readonly HashSet<string> TightKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "COUNT", "SUM", "MIN", "MAX", "AVG", "CAST", "CONVERT", "TRY_CAST", "TRY_CONVERT", "COALESCE", "ISNULL",
        "LEFT", "RIGHT",
    };

    /// <summary>Built-in functions: upper-cased only when directly followed by "(".</summary>
    private static readonly HashSet<string> BuiltInFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "GETDATE", "GETUTCDATE", "SYSDATETIME", "DATEADD", "DATEDIFF", "DATENAME", "DATEPART", "DAY", "MONTH", "YEAR",
        "EOMONTH", "DATEFROMPARTS", "FORMAT", "SCOPE_IDENTITY", "IDENT_CURRENT", "ROW_NUMBER", "RANK", "DENSE_RANK",
        "NTILE", "LAG", "LEAD", "NULLIF", "IIF", "CHOOSE", "LEN", "DATALENGTH", "LTRIM", "RTRIM", "TRIM", "UPPER",
        "LOWER", "SUBSTRING", "REPLACE", "CHARINDEX", "PATINDEX", "STUFF", "CONCAT", "CONCAT_WS", "STRING_AGG",
        "STRING_SPLIT", "REPLICATE", "REVERSE", "ABS", "ROUND", "FLOOR", "CEILING", "POWER", "SQRT", "NEWID",
        "OBJECT_ID", "DB_NAME", "ERROR_MESSAGE", "ERROR_NUMBER", "ERROR_LINE", "ERROR_SEVERITY", "ERROR_STATE",
        "ERROR_PROCEDURE", "ISNUMERIC", "ISDATE", "TRY_PARSE", "PARSE", "STR", "CHAR", "NCHAR", "ASCII", "UNICODE",
    };

    /// <summary>Data types: upper-cased only where a type is expected, so columns named "Date" are left alone.</summary>
    private static readonly HashSet<string> TypeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "INT", "BIGINT", "SMALLINT", "TINYINT", "BIT", "DECIMAL", "NUMERIC", "FLOAT", "REAL", "MONEY", "SMALLMONEY",
        "CHAR", "NCHAR", "VARCHAR", "NVARCHAR", "TEXT", "NTEXT", "DATE", "TIME", "DATETIME", "DATETIME2",
        "SMALLDATETIME", "DATETIMEOFFSET", "UNIQUEIDENTIFIER", "BINARY", "VARBINARY", "XML", "SQL_VARIANT", "IMAGE",
    };

    /// <summary>Words that can begin a statement (whether they do is decided in context).</summary>
    private static readonly HashSet<string> StatementStarters = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "DECLARE", "SET", "IF", "WHILE", "BEGIN", "EXEC", "EXECUTE",
        "RETURN", "PRINT", "RAISERROR", "THROW", "USE", "CREATE", "ALTER", "DROP", "TRUNCATE", "WITH", "BREAK",
        "CONTINUE", "GOTO", "OPEN", "CLOSE", "FETCH", "DEALLOCATE", "COMMIT", "ROLLBACK", "SAVE", "WAITFOR", "GRANT",
        "REVOKE", "DENY",
    };

    /// <summary>Clause keywords that start a new line inside a query.</summary>
    private static readonly HashSet<string> ClauseWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "FROM", "WHERE", "GROUP", "ORDER", "HAVING", "UNION", "EXCEPT", "INTERSECT", "VALUES", "OUTPUT",
        "OPTION", "OFFSET", "FETCH", "USING", "SET", "INSERT", "UPDATE", "DELETE", "WHEN", "EXEC", "EXECUTE", "INTO",
    };

    private static readonly HashSet<string> JoinWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS",
    };

    /// <summary>Clauses whose top-level commas put each item on its own line.</summary>
    private static readonly HashSet<string> ListClauses = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "SET", "GROUP", "ORDER", "VALUES", "OUTPUT", "DECLARE",
    };

    /// <summary>Clauses whose top-level AND / OR start a new line.</summary>
    private static readonly HashSet<string> ConditionClauses = new(StringComparer.OrdinalIgnoreCase)
    {
        "WHERE", "HAVING", "ON",
    };

    /// <summary>CREATE/ALTER objects whose header runs up to the AS keyword.</summary>
    private static readonly HashSet<string> HeaderObjects = new(StringComparer.OrdinalIgnoreCase)
    {
        "PROC", "PROCEDURE", "FUNCTION", "TRIGGER", "VIEW",
    };

    /// <summary>Words after WITH that mean an option or hint, not a CTE.</summary>
    private static readonly HashSet<string> WithOptionWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "TIES", "ROLLUP", "CUBE", "CHECK", "NOCHECK", "RECOMPILE", "ENCRYPTION", "SCHEMABINDING", "EXECUTE",
        "NATIVE_COMPILATION", "VIEW_METADATA", "RETURNS", "NOWAIT", "LOG", "SETERROR", "OVERRIDE",
    };

    /// <summary>Object words after which IF belongs to the statement (DROP TABLE IF EXISTS).</summary>
    private static readonly HashSet<string> ObjectWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "TABLE", "VIEW", "PROC", "PROCEDURE", "FUNCTION", "INDEX", "TRIGGER", "SCHEMA", "TYPE", "DATABASE",
        "SEQUENCE", "SYNONYM", "USER", "ROLE",
    };

    private enum Kind
    {
        Word,
        Literal,
        Number,
        LineComment,
        BlockComment,
        Symbol,
    }

    /// <inheritdoc />
    public override string Id => "clipboard.formatSql";

    /// <inheritdoc />
    public override string Title => "Format SQL";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var tokens = Tokenize(input);
        if (tokens is null)
        {
            return TransformResult.Fail("The SQL has an unterminated string, identifier or comment.");
        }

        return TransformResult.Ok(new Formatter(tokens).Format());
    }

    // ------------------------------------------------------------------ tokens

    private sealed class Token
    {
        public Token(Kind kind, string text, bool newlineBefore, bool blankBefore)
        {
            Kind = kind;
            Text = text;
            Upper = kind == Kind.Word ? text.ToUpperInvariant() : text;
            NewlineBefore = newlineBefore;
            BlankBefore = blankBefore;
        }

        public Kind Kind { get; }

        public string Text { get; }

        public string Upper { get; }

        /// <summary>The token was the first thing on its line in the source.</summary>
        public bool NewlineBefore { get; }

        /// <summary>An empty line preceded the token in the source.</summary>
        public bool BlankBefore { get; }

        public bool IsComment => Kind is Kind.LineComment or Kind.BlockComment;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '@' or '#' or '$';

    private static char Peek(string s, int index) => index < s.Length ? s[index] : '\0';

    private static List<Token>? Tokenize(string sql)
    {
        var tokens = new List<Token>();
        var newlines = 1; // the first token counts as starting a line
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (char.IsWhiteSpace(c))
            {
                if (c == '\n')
                {
                    newlines++;
                }

                i++;
                continue;
            }

            var newlineBefore = newlines > 0;
            var blankBefore = newlines > 1 && tokens.Count > 0;
            newlines = 0;
            var start = i;
            Kind kind;

            if (c == '-' && Peek(sql, i + 1) == '-')
            {
                var end = sql.IndexOf('\n', i);
                i = end < 0 ? sql.Length : end;
                tokens.Add(new Token(Kind.LineComment, sql[start..i].TrimEnd(), newlineBefore, blankBefore));
                continue;
            }

            if (c == '/' && Peek(sql, i + 1) == '*')
            {
                // T-SQL block comments nest.
                var depth = 0;
                while (true)
                {
                    if (i >= sql.Length)
                    {
                        return null;
                    }

                    if (sql[i] == '/' && Peek(sql, i + 1) == '*')
                    {
                        depth++;
                        i += 2;
                    }
                    else if (sql[i] == '*' && Peek(sql, i + 1) == '/')
                    {
                        depth--;
                        i += 2;
                        if (depth == 0)
                        {
                            break;
                        }
                    }
                    else
                    {
                        i++;
                    }
                }

                tokens.Add(new Token(Kind.BlockComment, sql[start..i], newlineBefore, blankBefore));
                continue;
            }

            // N'unicode' is one token: splitting it into N 'x' changes the meaning.
            var quoteAt = (c is 'N' or 'n') && Peek(sql, i + 1) == '\'' ? i + 1 : i;
            if (sql[quoteAt] is '\'' or '"' or '`' or '[')
            {
                var close = sql[quoteAt] == '[' ? ']' : sql[quoteAt];
                i = quoteAt + 1;
                while (true)
                {
                    if (i >= sql.Length)
                    {
                        return null;
                    }

                    if (sql[i] == close)
                    {
                        // '' "" `` and ]] are escaped closing characters.
                        if (Peek(sql, i + 1) == close)
                        {
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    i++;
                }

                tokens.Add(new Token(Kind.Literal, sql[start..i], newlineBefore, blankBefore));
                continue;
            }

            var startsNumber = char.IsDigit(c)
                || (c == '.' && char.IsDigit(Peek(sql, i + 1)) && (i == 0 || !(IsWordChar(sql[i - 1]) || sql[i - 1] is ']' or '"' or ')')));
            if (startsNumber)
            {
                while (i < sql.Length && char.IsDigit(sql[i]))
                {
                    i++;
                }

                if (Peek(sql, i) == '.' && char.IsDigit(Peek(sql, i + 1)))
                {
                    i++;
                }

                while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
                {
                    i++;
                }

                kind = Kind.Number;
            }
            else if (IsWordChar(c))
            {
                while (i < sql.Length && IsWordChar(sql[i]))
                {
                    i++;
                }

                kind = Kind.Word;
            }
            else
            {
                var two = i + 1 < sql.Length ? sql.Substring(i, 2) : string.Empty;
                i += two is "<=" or ">=" or "<>" or "!=" or "!<" or "!>" or "||" or "::"
                    or "+=" or "-=" or "*=" or "/=" or "%=" or "&=" or "|=" or "^=" ? 2 : 1;
                kind = Kind.Symbol;
            }

            tokens.Add(new Token(kind, sql[start..i], newlineBefore, blankBefore));
        }

        return tokens;
    }

    // --------------------------------------------------------------- formatter

    private enum ControlKind
    {
        Block,      // BEGIN ... END (contents one level deeper)
        Condition,  // IF / WHILE condition being written
        Body,       // body of IF / ELSE / WHILE
    }

    private sealed class Control
    {
        public Control(ControlKind kind, string owner, int level)
        {
            Kind = kind;
            Owner = owner;
            Level = level;
        }

        public ControlKind Kind { get; set; }

        public string Owner { get; }

        public int Level { get; }

        public bool Started { get; set; }

        /// <summary>A BEGIN block already holds a statement (no blank line before the first one).</summary>
        public bool HasContent { get; set; }
    }

    private sealed class Statement
    {
        public Statement(string kind, int level)
        {
            Kind = kind;
            Level = level;
        }

        public string Kind { get; set; }

        public int Level { get; }

        public string? ObjectType { get; set; }

        public bool InHeader { get; set; }

        public bool HeaderParams { get; set; }

        public bool HeaderListSeen { get; set; }

        public bool SetSeen { get; set; }

        public bool BodySeen { get; set; }

        public bool InsertListSeen { get; set; }

        public bool OffsetSeen { get; set; }

        public bool ExecBreak { get; set; }

        public bool ExecFirstParam { get; set; }
    }

    private sealed class Query
    {
        public Query(string? clause, int baseIndent, int depth)
        {
            Clause = clause;
            Base = baseIndent;
            Depth = depth;
        }

        public string? Clause { get; set; }

        public int Base { get; }

        /// <summary>Paren depth at which this query's clauses live.</summary>
        public int Depth { get; }
    }

    private enum ParenKind
    {
        Inline,    // function call or short expression
        Block,     // expression that wraps a sub-query: content on its own lines
        Subquery,  // ( SELECT ... )
        List,      // column list, VALUES row, parameter list
    }

    private sealed record Paren(ParenKind Kind, bool Multiline, int CloseIndent, int ContentIndent);

    private sealed record CaseFrame(int Depth, bool Multiline, int Indent);

    private sealed class Formatter
    {
        private readonly List<Token> t;
        private readonly int[] match;
        private readonly bool[] containsSubquery;
        private readonly StringBuilder sb = new();
        private readonly string nl = Environment.NewLine;
        private readonly List<Token> pending = new();
        private readonly List<Control> controls = new();
        private readonly Stack<Paren> parens = new();
        private readonly Stack<Query> queries = new();
        private readonly Stack<CaseFrame> cases = new();
        private Statement? stmt;
        private Token? prev;
        private Token? prevPrev;
        private string last = string.Empty;
        private int lineIndent;
        private bool atLineStart = true;
        private bool glueNext;
        private bool pendingBetween;
        private int pos;

        public Formatter(List<Token> tokens)
        {
            t = tokens;
            match = new int[t.Count];
            containsSubquery = new bool[t.Count];
            var open = new Stack<int>();
            for (var i = 0; i < t.Count; i++)
            {
                match[i] = -1;
                if (t[i].Kind != Kind.Symbol)
                {
                    continue;
                }

                if (t[i].Text == "(")
                {
                    open.Push(i);
                }
                else if (t[i].Text == ")" && open.Count > 0)
                {
                    var o = open.Pop();
                    match[o] = i;
                    match[i] = o;
                }
            }

            for (var i = 0; i < t.Count; i++)
            {
                if (t[i].Text != "(" || t[i].Kind != Kind.Symbol || match[i] < 0)
                {
                    continue;
                }

                for (var j = i + 1; j < match[i]; j++)
                {
                    if (t[j].Kind == Kind.Symbol && t[j].Text == "(" && NextSig(j)?.Upper == "SELECT")
                    {
                        containsSubquery[i] = true;
                        break;
                    }
                }
            }
        }

        public string Format()
        {
            for (pos = 0; pos < t.Count; pos++)
            {
                var tok = t[pos];
                switch (tok.Kind)
                {
                    case Kind.LineComment:
                        HandleLineComment(tok);
                        continue;
                    case Kind.BlockComment:
                        HandleBlockComment(tok);
                        continue;
                    case Kind.Word:
                        HandleWord(tok);
                        break;
                    case Kind.Symbol:
                        HandleSymbol(tok);
                        break;
                    default:
                        HandleValue(tok);
                        break;
                }

                prevPrev = prev;
                prev = t[pos];
            }

            if (pending.Count > 0)
            {
                NewLine(atLineStart ? lineIndent : CurrentLevel());
                FlushPendingAtLineStart();
            }

            return sb.ToString().TrimEnd();
        }

        // ---------------------------------------------------------- comments

        private void HandleLineComment(Token tok)
        {
            if (tok.NewlineBefore || sb.Length == 0)
            {
                pending.Add(tok); // placed above the next token, at its indentation
                return;
            }

            Write(tok.Text);
            NewLine(stmt is null ? lineIndent : lineIndent + 1); // nothing may follow "--" on the same line
        }

        private void HandleBlockComment(Token tok)
        {
            if (tok.NewlineBefore || sb.Length == 0)
            {
                pending.Add(tok);
            }
            else
            {
                Write(tok.Text);
            }
        }

        private void FlushPendingAtLineStart()
        {
            foreach (var c in pending)
            {
                AppendRaw(c.Text);
                NewLine(lineIndent);
            }

            pending.Clear();
            last = string.Empty;
        }

        // ------------------------------------------------------------- words

        private void HandleWord(Token tok)
        {
            var upper = tok.Upper;
            var topLevel = parens.Count == 0;
            var caseHere = cases.Count > 0 && cases.Peek().Depth == parens.Count;

            if (upper == "GO" && IsBatchSeparator())
            {
                DoGo(tok);
                return;
            }

            if (topLevel && !caseHere)
            {
                if (upper == "END")
                {
                    DoEnd(tok);
                    return;
                }

                if (upper == "ELSE")
                {
                    DoElse(tok);
                    return;
                }

                if (stmt is { InHeader: true } && upper == "AS" && HeaderEndsHere())
                {
                    NewLine(stmt.Level);
                    Write("AS");
                    FinishStatement();
                    return;
                }

                if (stmt is null || IsNewStatement(upper))
                {
                    StartStatement(tok, upper);
                    return;
                }
            }

            WordInStatement(tok, upper, caseHere);
        }

        private bool IsNewStatement(string upper)
        {
            if (stmt is null)
            {
                return true;
            }

            if (stmt.InHeader || !StatementStarters.Contains(upper))
            {
                return false;
            }

            var p = prev?.Upper ?? string.Empty;
            switch (upper)
            {
                case "SELECT":
                    if (p is "UNION" or "ALL" or "EXCEPT" or "INTERSECT")
                    {
                        return false;
                    }

                    if (stmt.Kind == "INSERT" && !stmt.BodySeen)
                    {
                        return false;
                    }

                    if (stmt.Kind == "WITH")
                    {
                        return false;
                    }

                    return !(stmt.Kind == "DECLARE" && p == "FOR");

                case "INSERT" or "UPDATE" or "DELETE" or "MERGE":
                    if (stmt.Kind == "WITH")
                    {
                        return false;
                    }

                    return !(stmt.Kind == "MERGE" && p == "THEN");

                case "SET":
                    if (stmt.Kind == "UPDATE" && !stmt.SetSeen)
                    {
                        return false;
                    }

                    return !(stmt.Kind == "MERGE" && p == "UPDATE");

                case "EXEC" or "EXECUTE":
                    return !(stmt.Kind == "INSERT" && !stmt.BodySeen);

                case "WITH":
                    return IsCteStart();

                case "FETCH":
                    return !(stmt.Kind == "SELECT" && stmt.OffsetSeen);

                case "IF":
                    return !ObjectWords.Contains(p); // DROP TABLE IF EXISTS

                case "ALTER":
                    return p != "OR"; // CREATE OR ALTER

                default:
                    return true;
            }
        }

        private bool IsCteStart()
        {
            var n = NextSigIndex(pos);
            if (n < 0 || t[n].Kind is not (Kind.Word or Kind.Literal) || WithOptionWords.Contains(t[n].Upper))
            {
                return false;
            }

            var after = NextSig(n);
            return after is not null && (after.Upper == "AS" || after.Text == "(");
        }

        private void StartStatement(Token tok, string upper)
        {
            var isBlockBegin = upper == "BEGIN" && IsBlockBegin();
            var (level, sameLine, allowBlank) = PrepareStatementLine(upper == "IF", isBlockBegin);
            if (!sameLine)
            {
                BreakForStatement(level, tok, allowBlank);
            }

            Write(Cased(tok));

            switch (upper)
            {
                case "IF" or "WHILE":
                    controls.Add(new Control(ControlKind.Condition, upper, level));
                    stmt = new Statement(upper, level);
                    queries.Push(new Query(upper, level, 0));
                    break;

                case "BEGIN" when isBlockBegin:
                    controls.Add(new Control(ControlKind.Block, "BEGIN", level));
                    var n = NextSigIndex(pos);
                    if (n >= 0 && t[n].Upper is "TRY" or "CATCH")
                    {
                        prev = t[pos];
                        pos = n;
                        Write(t[n].Upper);
                    }

                    break;

                default:
                    stmt = new Statement(upper, level);
                    queries.Push(new Query(upper, level, 0));
                    if (upper is "CREATE" or "ALTER")
                    {
                        var o = NextSigIndex(pos);
                        if (o >= 0 && t[o].Upper == "OR")
                        {
                            o = NextSigIndex(NextSigIndex(o));
                        }

                        stmt.ObjectType = o >= 0 ? t[o].Upper : null;
                        stmt.InHeader = stmt.ObjectType is not null && HeaderObjects.Contains(stmt.ObjectType);
                    }
                    else if (upper is "EXEC" or "EXECUTE")
                    {
                        stmt.ExecBreak = ComputeExecBreak();
                    }

                    break;
            }
        }

        /// <summary>Closes the previous statement, resolves IF/ELSE bodies and returns the new statement's indent.</summary>
        private (int Level, bool SameLine, bool AllowBlank) PrepareStatementLine(bool isIf, bool isBlockBegin)
        {
            FinishStatement();
            if (TopControl is { Kind: ControlKind.Condition } cond)
            {
                cond.Kind = ControlKind.Body;
            }

            while (TopControl is { Kind: ControlKind.Body, Started: true })
            {
                controls.RemoveAt(controls.Count - 1);
            }

            if (TopControl is { Kind: ControlKind.Body, Started: false } body)
            {
                if (isIf && body.Owner == "ELSE")
                {
                    controls.RemoveAt(controls.Count - 1); // ELSE IF stays on one line
                    return (body.Level, true, false);
                }

                body.Started = true;
                return (isBlockBegin ? body.Level : body.Level + 1, false, false);
            }

            if (TopControl is { Kind: ControlKind.Block } block)
            {
                var first = !block.HasContent;
                block.HasContent = true;
                return (block.Level + 1, false, !first);
            }

            return (CurrentLevel(), false, true);
        }

        private void DoElse(Token tok)
        {
            FinishStatement();
            if (TopControl is { Kind: ControlKind.Condition } cond)
            {
                cond.Kind = ControlKind.Body;
            }

            Control? owner = null;
            while (TopControl is { Kind: ControlKind.Body, Started: true } body)
            {
                controls.RemoveAt(controls.Count - 1);
                if (body.Owner == "IF")
                {
                    owner = body;
                    break;
                }
            }

            var level = owner?.Level ?? CurrentLevel();
            BreakForStatement(level, tok, allowBlank: false);
            Write("ELSE");
            controls.Add(new Control(ControlKind.Body, "ELSE", level));
        }

        private void DoEnd(Token tok)
        {
            FinishStatement();
            Control? block = null;
            while (controls.Count > 0)
            {
                var c = controls[^1];
                controls.RemoveAt(controls.Count - 1);
                if (c.Kind == ControlKind.Block)
                {
                    block = c;
                    break;
                }
            }

            var level = block?.Level ?? CurrentLevel();
            if (pending.Count > 0)
            {
                NewLine(level + 1);
                FlushPendingAtLineStart();
            }

            BreakForStatement(level, tok, allowBlank: false);
            Write("END");
            var n = NextSigIndex(pos);
            if (n >= 0 && t[n].Upper is "TRY" or "CATCH" && !t[n].NewlineBefore)
            {
                prev = t[pos];
                pos = n;
                Write(t[n].Upper);
            }
        }

        private void DoGo(Token tok)
        {
            FinishStatement();
            controls.Clear();
            BreakForStatement(0, tok, allowBlank: true);
            Write("GO");
            if (pos + 1 < t.Count && t[pos + 1].Kind == Kind.Number && !t[pos + 1].NewlineBefore)
            {
                pos++;
                Write(t[pos].Text);
            }
        }

        private bool IsBatchSeparator()
        {
            if (!t[pos].NewlineBefore || prev?.Text == ".")
            {
                return false;
            }

            var next = pos + 1 < t.Count ? t[pos + 1] : null;
            if (next is null || next.NewlineBefore || next.Kind == Kind.LineComment)
            {
                return true;
            }

            var after = pos + 2 < t.Count ? t[pos + 2] : null;
            return next.Kind == Kind.Number && (after is null || after.NewlineBefore);
        }

        private bool IsBlockBegin()
        {
            var n = NextSig(pos);
            return n is null || n.Upper is not ("TRAN" or "TRANSACTION" or "DISTRIBUTED" or "DIALOG" or "CONVERSATION");
        }

        private bool HeaderEndsHere()
        {
            var n = NextSig(pos);
            return n is null
                || (n.Kind == Kind.Word && (StatementStarters.Contains(n.Upper) || n.Upper is "BEGIN" or "RETURN" or "EXTERNAL"));
        }

        private bool ComputeExecBreak()
        {
            int depth = 0, commas = 0, length = 0;
            for (var j = pos + 1; j < t.Count; j++)
            {
                var tok = t[j];
                if (tok.IsComment)
                {
                    continue;
                }

                if (tok.Text == "(" && tok.Kind == Kind.Symbol)
                {
                    depth++;
                }
                else if (tok.Text == ")" && tok.Kind == Kind.Symbol && --depth < 0)
                {
                    break;
                }

                if (depth == 0)
                {
                    if (tok.Text == ";" || (tok.Kind == Kind.Word && (StatementStarters.Contains(tok.Upper) || tok.Upper is "END" or "ELSE" or "GO")))
                    {
                        break;
                    }

                    if (tok.Text == ",")
                    {
                        commas++;
                    }
                }

                length += tok.Text.Length + 1;
            }

            return commas >= 3 || (commas >= 1 && length > MaxInlineExecLength);
        }

        private void WordInStatement(Token tok, string upper, bool caseHere)
        {
            var q = CurrentQuery();
            var header = stmt?.InHeader == true;

            if (upper == "CASE")
            {
                var outerMulti = cases.Count == 0 || cases.Peek().Depth != parens.Count || cases.Peek().Multiline;
                var multi = q.Depth == parens.Count && !header && outerMulti;
                cases.Push(new CaseFrame(parens.Count, multi, lineIndent));
                Write("CASE");
                return;
            }

            if (caseHere)
            {
                var cf = cases.Peek();
                if (upper is "WHEN" or "ELSE" && cf.Multiline)
                {
                    NewLine(cf.Indent + 1);
                }
                else if (upper == "END")
                {
                    if (cf.Multiline)
                    {
                        NewLine(cf.Indent);
                    }

                    cases.Pop();
                }

                Write(Cased(tok));
                return;
            }

            var clauseLevel = q.Depth == parens.Count;
            if (clauseLevel && !header && stmt?.Kind is not ("EXEC" or "EXECUTE" or "FETCH"))
            {
                if (upper == "SET" && stmt?.Kind == "MERGE" && prev?.Upper == "UPDATE")
                {
                    q.Clause = "SET"; // WHEN MATCHED THEN UPDATE SET ... stays on one line
                }
                else if (IsClauseBreak(upper, q))
                {
                    NewLine(q.Base);
                    q.Clause = JoinWords.Contains(upper) ? "JOIN" : upper;
                    pendingBetween = false;
                    UpdateStatementFlags(upper);
                    Write(Cased(tok));
                    return;
                }

                if (upper == "ON" && q.Clause is "JOIN" or "USING" or "MERGE")
                {
                    q.Clause = "ON";
                }
                else if (upper is "AND" or "OR" && q.Clause is not null && ConditionClauses.Contains(q.Clause))
                {
                    if (pendingBetween && upper == "AND")
                    {
                        pendingBetween = false;
                    }
                    else
                    {
                        NewLine(q.Base + 1);
                    }
                }
                else if (upper == "BETWEEN")
                {
                    pendingBetween = true;
                }
            }

            if (header && parens.Count == 0 && stmt is not null)
            {
                if (upper == "RETURNS")
                {
                    NewLine(stmt.Level);
                }
                else if (tok.Text.StartsWith('@') && stmt.ObjectType is "PROC" or "PROCEDURE" && !stmt.HeaderParams && !stmt.HeaderListSeen)
                {
                    stmt.HeaderParams = true;
                    NewLine(stmt.Level + 1);
                }
            }

            CheckExecFirstParam(tok);
            Write(Cased(tok));
        }

        private bool IsClauseBreak(string upper, Query q)
        {
            var p = prev?.Upper ?? string.Empty;
            if (JoinWords.Contains(upper))
            {
                var prevIsJoinWord = prev is { Kind: Kind.Word } && JoinWords.Contains(prev.Upper);
                return !prevIsJoinWord && NextSig(pos)?.Text != "(";
            }

            if (!ClauseWords.Contains(upper))
            {
                return false;
            }

            return upper switch
            {
                "FROM" => p != "DELETE",
                "GROUP" => p != "WITHIN", // STRING_AGG(...) WITHIN GROUP (ORDER BY ...)
                "INTO" => q.Clause == "SELECT",
                "WHEN" => stmt?.Kind == "MERGE",
                "INSERT" or "UPDATE" or "DELETE" => p != "THEN",
                "OUTPUT" => stmt?.Kind is "INSERT" or "UPDATE" or "DELETE" or "MERGE",
                _ => true,
            };
        }

        private void UpdateStatementFlags(string upper)
        {
            if (stmt is null || parens.Count != 0)
            {
                return;
            }

            if (stmt.Kind == "WITH" && upper is "SELECT" or "INSERT" or "UPDATE" or "DELETE" or "MERGE")
            {
                stmt.Kind = upper;
            }

            switch (upper)
            {
                case "SET":
                    stmt.SetSeen = true;
                    break;
                case "VALUES" or "SELECT" or "EXEC" or "EXECUTE":
                    stmt.BodySeen = true;
                    break;
                case "OFFSET":
                    stmt.OffsetSeen = true;
                    break;
            }
        }

        private void CheckExecFirstParam(Token tok)
        {
            if (stmt is not { Kind: "EXEC" or "EXECUTE", ExecBreak: true, ExecFirstParam: false } || parens.Count != 0)
            {
                return;
            }

            var isParam = tok.Kind switch
            {
                Kind.Word => tok.Text.StartsWith('@'),
                Kind.Number => true,
                Kind.Literal => tok.Text[0] is '\'' or 'N' or 'n',
                _ => false,
            };
            if (!isParam || prev is null || prev.Text is "." or "=" || prev.Upper is "EXEC" or "EXECUTE")
            {
                return;
            }

            stmt.ExecFirstParam = true;
            NewLine(stmt.Level + 1);
        }

        /// <summary>Keyword casing; identifiers (after or before a dot) are left as typed.</summary>
        private string Cased(Token tok)
        {
            if (tok.Kind != Kind.Word)
            {
                return tok.Text;
            }

            var next = NextSig(pos);
            if (prev?.Text == "." || next?.Text == ".")
            {
                return tok.Text;
            }

            var u = tok.Upper;
            if (Keywords.Contains(u))
            {
                return u;
            }

            if (BuiltInFunctions.Contains(u) && next?.Text == "(")
            {
                return u;
            }

            if (TypeNames.Contains(u))
            {
                var typePosition = next?.Text == "("
                    || (prev is { Kind: Kind.Word } && prev.Text.StartsWith('@'))
                    || prev?.Upper is "AS" or "RETURNS"
                    || (prev?.Text == "(" && prevPrev?.Upper is "CONVERT" or "TRY_CONVERT");
                if (typePosition)
                {
                    return u;
                }
            }

            return tok.Text;
        }

        // ------------------------------------------------- literals, numbers

        private void HandleValue(Token tok)
        {
            if (stmt is null && parens.Count == 0)
            {
                BeginGenericStatement(tok);
            }

            CheckExecFirstParam(tok);
            Write(tok.Text);
        }

        private void BeginGenericStatement(Token tok)
        {
            var (level, _, allowBlank) = PrepareStatementLine(false, false);
            BreakForStatement(level, tok, allowBlank);
            stmt = new Statement("OTHER", level);
            queries.Push(new Query(null, level, 0));
        }

        // ----------------------------------------------------------- symbols

        private void HandleSymbol(Token tok)
        {
            var s = tok.Text;
            if (stmt is null && parens.Count == 0 && s is not (";" or ")" or ","))
            {
                BeginGenericStatement(tok);
            }

            switch (s)
            {
                case ",":
                    Comma();
                    break;
                case "(":
                    OpenParen();
                    break;
                case ")":
                    CloseParen();
                    break;
                case ";":
                    Write(";");
                    FinishStatement();
                    break;
                case ".":
                    Write(".", spaceBefore: false);
                    break;
                case "::":
                    Write("::", spaceBefore: false);
                    glueNext = true;
                    break;
                case "~":
                    Write(s);
                    glueNext = true;
                    break;
                case "-" or "+":
                    var unary = prev is null
                        || (prev.Kind == Kind.Symbol && prev.Text != ")")
                        || (prev.Kind == Kind.Word && Keywords.Contains(prev.Text) && prevPrev?.Text != ".");
                    Write(s);
                    glueNext = unary;
                    break;
                default:
                    Write(s);
                    break;
            }
        }

        private void Comma()
        {
            Write(",");
            if (parens.Count > 0 && parens.Peek() is { Kind: ParenKind.List, Multiline: true } list)
            {
                NewLine(list.ContentIndent);
                return;
            }

            var q = CurrentQuery();
            if (stmt is null || q.Depth != parens.Count || (cases.Count > 0 && cases.Peek().Depth == parens.Count))
            {
                return;
            }

            if (parens.Count == 0)
            {
                if (stmt.InHeader)
                {
                    if (stmt.ObjectType is "PROC" or "PROCEDURE")
                    {
                        NewLine(stmt.Level + 1);
                    }

                    return;
                }

                if (stmt.Kind is "EXEC" or "EXECUTE")
                {
                    if (stmt.ExecBreak)
                    {
                        NewLine(stmt.Level + 1);
                    }

                    return;
                }
            }

            if (q.Clause == "WITH")
            {
                NewLine(q.Base);
            }
            else if (q.Clause is not null && ListClauses.Contains(q.Clause))
            {
                NewLine(q.Base + 1);
            }
        }

        private void OpenParen()
        {
            var i = pos;
            var q = CurrentQuery();
            var p = prev;
            ParenKind kind;
            var multiline = false;
            var tight = false;

            if (NextSig(i)?.Upper == "SELECT")
            {
                kind = ParenKind.Subquery;
            }
            else if (IsListParen(q, out var forced))
            {
                kind = ParenKind.List;
                multiline = (forced && HasCommaInside(i)) || SpanLength(i) > MaxInlineListLength || HasCommentInside(i);
            }
            else if (p is { Kind: Kind.Word } && !p.Text.StartsWith('@')
                && (!Keywords.Contains(p.Text) || TightKeywords.Contains(p.Upper)))
            {
                kind = ParenKind.Inline; // function call or type size: name(...)
                tight = true;
            }
            else
            {
                kind = containsSubquery[i] ? ParenKind.Block : ParenKind.Inline;
            }

            Write("(", spaceBefore: !tight);
            var frame = new Paren(kind, multiline, lineIndent, lineIndent + 1);
            parens.Push(frame);

            if (kind == ParenKind.Subquery)
            {
                queries.Push(new Query(null, frame.ContentIndent, parens.Count));
                NewLine(frame.ContentIndent);
            }
            else if (kind == ParenKind.Block || multiline)
            {
                NewLine(frame.ContentIndent);
            }
        }

        private bool IsListParen(Query q, out bool forced)
        {
            forced = false;
            if (stmt is null)
            {
                return false;
            }

            var p = prev;
            var pu = p?.Upper ?? string.Empty;
            if (parens.Count == 0)
            {
                if (stmt.InHeader && stmt.ObjectType is "PROC" or "PROCEDURE" or "FUNCTION" && !stmt.HeaderListSeen && !stmt.HeaderParams)
                {
                    stmt.HeaderListSeen = true;
                    forced = true;
                    return true;
                }

                if (stmt.Kind == "CREATE" && stmt.ObjectType == "TABLE" && !stmt.HeaderListSeen)
                {
                    stmt.HeaderListSeen = true;
                    forced = true;
                    return true;
                }

                var nameBefore = p is not null
                    && ((p.Kind == Kind.Word && !Keywords.Contains(p.Text)) || (p.Kind == Kind.Literal && p.Text[0] is '[' or '"'));
                if (stmt.Kind == "INSERT" && !stmt.InsertListSeen && !stmt.BodySeen && q.Clause == "INSERT" && nameBefore)
                {
                    stmt.InsertListSeen = true;
                    return true;
                }

                if (stmt.Kind == "MERGE" && pu == "INSERT")
                {
                    return true;
                }
            }

            if (pu == "TABLE")
            {
                forced = true; // DECLARE @t TABLE (...)
                return true;
            }

            return q.Clause == "VALUES" && q.Depth == parens.Count && (pu == "VALUES" || p?.Text == ",");
        }

        private void CloseParen()
        {
            if (parens.Count == 0)
            {
                Write(")");
                return;
            }

            var f = parens.Pop();
            while (cases.Count > 0 && cases.Peek().Depth > parens.Count)
            {
                cases.Pop();
            }

            if (f.Kind == ParenKind.Subquery && queries.Count > 0 && queries.Peek().Depth == parens.Count + 1)
            {
                queries.Pop();
            }

            if (f.Kind is ParenKind.Subquery or ParenKind.Block || f.Multiline)
            {
                if (pending.Count > 0)
                {
                    NewLine(f.ContentIndent);
                    FlushPendingAtLineStart();
                }

                NewLine(f.CloseIndent);
            }

            Write(")");
        }

        private bool HasCommaInside(int open)
        {
            var close = match[open] < 0 ? t.Count : match[open];
            var depth = 0;
            for (var j = open + 1; j < close; j++)
            {
                if (t[j].Kind != Kind.Symbol)
                {
                    continue;
                }

                if (t[j].Text == "(")
                {
                    depth++;
                }
                else if (t[j].Text == ")")
                {
                    depth--;
                }
                else if (t[j].Text == "," && depth == 0)
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasCommentInside(int open)
        {
            var close = match[open] < 0 ? t.Count : match[open];
            for (var j = open + 1; j < close; j++)
            {
                if (t[j].Kind == Kind.LineComment)
                {
                    return true;
                }
            }

            return false;
        }

        private int SpanLength(int open)
        {
            var close = match[open] < 0 ? t.Count : match[open];
            var length = 0;
            for (var j = open + 1; j < close; j++)
            {
                length += t[j].Text.Length + 1;
            }

            return length;
        }

        // ------------------------------------------------------------- state

        private Control? TopControl => controls.Count > 0 ? controls[^1] : null;

        private int CurrentLevel() => TopControl?.Level + 1 ?? 0;

        private Query CurrentQuery() => queries.Count > 0 ? queries.Peek() : new Query(null, lineIndent, -1);

        private void FinishStatement()
        {
            stmt = null;
            queries.Clear();
            cases.Clear();
            parens.Clear();
            pendingBetween = false;
            glueNext = false;
        }

        private int NextSigIndex(int from)
        {
            for (var j = from + 1; j < t.Count; j++)
            {
                if (!t[j].IsComment)
                {
                    return j;
                }
            }

            return -1;
        }

        private Token? NextSig(int from)
        {
            var j = NextSigIndex(from);
            return j < 0 ? null : t[j];
        }

        // ------------------------------------------------------------ output

        /// <summary>Starts a statement line, keeping one blank line where the source had one, with leading comments above it.</summary>
        private void BreakForStatement(int level, Token tok, bool allowBlank)
        {
            var blank = allowBlank && sb.Length > 0 && (pending.Count > 0 ? pending[0].BlankBefore : tok.BlankBefore);
            NewLine(level, blank);
            for (var k = 0; k < pending.Count; k++)
            {
                if (k > 0 && pending[k].BlankBefore)
                {
                    NewLine(level, blank: true);
                }

                AppendRaw(pending[k].Text);
                NewLine(level);
            }

            if (pending.Count > 0 && tok.BlankBefore && allowBlank)
            {
                NewLine(level, blank: true);
            }

            pending.Clear();
            last = string.Empty;
        }

        private void NewLine(int indent, bool blank = false)
        {
            while (sb.Length > 0 && sb[^1] is ' ' or '\t')
            {
                sb.Length--;
            }

            if (sb.Length > 0)
            {
                if (sb[^1] != '\n')
                {
                    sb.Append(nl);
                }

                if (blank && !EndsWithBlankLine())
                {
                    sb.Append(nl);
                }
            }

            if (indent > 0)
            {
                sb.Append(IndentChar, indent * IndentWidth);
            }

            lineIndent = indent;
            atLineStart = true;
        }

        private bool EndsWithBlankLine()
        {
            var twice = nl + nl;
            if (sb.Length < twice.Length)
            {
                return true; // at the very top: no blank line needed
            }

            for (var k = 0; k < twice.Length; k++)
            {
                if (sb[sb.Length - twice.Length + k] != twice[k])
                {
                    return false;
                }
            }

            return true;
        }

        private void AppendRaw(string text)
        {
            sb.Append(text);
            atLineStart = false;
        }

        private void Write(string text, bool spaceBefore = true)
        {
            if (pending.Count > 0)
            {
                if (atLineStart)
                {
                    FlushPendingAtLineStart();
                }
                else
                {
                    var indent = lineIndent + 1;
                    NewLine(indent);
                    FlushPendingAtLineStart();
                }
            }

            if (!atLineStart && sb.Length > 0)
            {
                var space = spaceBefore && !glueNext
                    && last is not ("(" or "." or "::")
                    && text is not ("," or ")" or ";" or "." or "::");
                if (!space && MustSeparate(sb[^1], text[0]))
                {
                    space = true;
                }

                if (space)
                {
                    sb.Append(' ');
                }
            }

            sb.Append(text);
            atLineStart = false;
            last = text;
            glueNext = false;
        }

        /// <summary>Pairs that would change meaning if written without a space.</summary>
        private static bool MustSeparate(char a, char b) =>
            (IsWordChar(a) && (IsWordChar(b) || b is '\'' or '"' or '['))
            || (a == '-' && b == '-')
            || (a == '/' && b == '*')
            || (a == '*' && b == '/')
            || (a == '\'' && b == '\'');
    }
}
