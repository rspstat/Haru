using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Haru.Core
{
    public enum BlockKind { Paragraph, Heading, Subtext, ListItem, Code, Blank }

    /// <summary>같은 서식이 적용되는 글자 묶음.</summary>
    public sealed class Span
    {
        public string Text = "";
        public bool Bold, Italic, Underline, Strike, Code, Spoiler;
        public string Url;

        internal Span Clone() { return (Span)MemberwiseClone(); }
    }

    public sealed class Block
    {
        public BlockKind Kind;
        public int Level;               // 제목 단계(1~3) 또는 목록 들여쓰기
        public string Marker;           // 목록 기호: "•" 또는 "3."
        public bool Quoted;
        public string Code;             // 코드 블록 내용
        public List<Span> Spans = new List<Span>();
    }

    /// <summary>
    /// 디스코드 메시지 방식의 마크다운. 줄바꿈은 그대로 유지한다.
    /// 지원: # ## ###, -#, **굵게**, *기울임*, __밑줄__, ~~취소선~~, ||스포일러||,
    /// `코드`, ``` 코드 블록, &gt; 인용, &gt;&gt;&gt; 여러 줄 인용, 목록, [링크](url), URL, \ 이스케이프
    /// </summary>
    public static class Markdown
    {
        private static readonly Regex Heading = new Regex(@"^(#{1,3}) +(\S.*)$");
        private static readonly Regex Subtext = new Regex(@"^-# +(\S.*)$");
        private static readonly Regex ListLine = new Regex(@"^( *)([-*]|\d{1,9}\.) +(.*)$");
        private static readonly Regex Language = new Regex(@"^[A-Za-z0-9+#\-]+$");
        private static readonly string[] Delimiters = { "||", "***", "**", "__", "~~", "*", "_" };

        public static List<Block> Parse(string text)
        {
            var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var blocks = new List<Block>();
            bool quoteRest = false;

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                bool quoted = quoteRest;
                if (!quoteRest)
                {
                    if (line.StartsWith(">>> ", StringComparison.Ordinal)) { quoteRest = quoted = true; line = line.Substring(4); }
                    else if (line.StartsWith("> ", StringComparison.Ordinal)) { quoted = true; line = line.Substring(2); }
                }

                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    string code;
                    int last;
                    if (TryReadFence(lines, i, line.Substring(3), quoted && !quoteRest, out code, out last))
                    {
                        blocks.Add(new Block { Kind = BlockKind.Code, Code = code, Quoted = quoted });
                        i = last;
                        continue;
                    }
                }

                var block = ParseLine(line);
                block.Quoted = quoted;
                blocks.Add(block);
            }
            return blocks;
        }

        /// <summary>서식 기호를 뺀 첫 줄 (메모 목록의 제목용).</summary>
        public static string FirstLine(string text)
        {
            foreach (var block in Parse(text))
            {
                var plain = block.Kind == BlockKind.Code
                    ? block.Code.Split('\n')[0]
                    : string.Concat(block.Spans.Select(s => s.Spoiler ? "■■" : s.Text));
                if (plain.Trim().Length > 0) return plain.Trim();
            }
            return "";
        }

        public static List<Span> ParseInline(string text)
        {
            var output = new List<Span>();
            Inline(text ?? "", new Span(), output);
            return output;
        }

        private static bool TryReadFence(string[] lines, int start, string first, bool quoteLines,
                                         out string code, out int last)
        {
            code = null;
            last = start;

            // 한 줄짜리: ```코드```
            if (first.TrimEnd().EndsWith("```", StringComparison.Ordinal))
            {
                var inner = first.TrimEnd();
                code = inner.Substring(0, inner.Length - 3);
                return code.Length > 0;
            }

            var body = new List<string>();
            if (first.Length > 0 && !Language.IsMatch(first.Trim())) body.Add(first);

            for (int i = start + 1; i < lines.Length; i++)
            {
                var line = lines[i];
                if (quoteLines)
                {
                    if (!line.StartsWith("> ", StringComparison.Ordinal)) return false;
                    line = line.Substring(2);
                }

                var trimmed = line.TrimEnd();
                if (trimmed.EndsWith("```", StringComparison.Ordinal))
                {
                    var rest = trimmed.Substring(0, trimmed.Length - 3);
                    if (rest.Length > 0) body.Add(rest);
                    code = string.Join("\n", body);
                    last = i;
                    return true;
                }
                body.Add(line);
            }
            return false;   // 닫히지 않으면 글자 그대로
        }

        private static Block ParseLine(string line)
        {
            if (line.Trim().Length == 0) return new Block { Kind = BlockKind.Blank };

            var match = Heading.Match(line);
            if (match.Success)
                return Text(BlockKind.Heading, match.Groups[2].Value, match.Groups[1].Length);

            match = Subtext.Match(line);
            if (match.Success) return Text(BlockKind.Subtext, match.Groups[1].Value, 0);

            match = ListLine.Match(line);
            if (match.Success)
            {
                var marker = match.Groups[2].Value;
                var item = Text(BlockKind.ListItem, match.Groups[3].Value, Math.Min(match.Groups[1].Length / 2, 4));
                item.Marker = char.IsDigit(marker[0]) ? marker : "•";
                return item;
            }

            return Text(BlockKind.Paragraph, line, 0);
        }

        private static Block Text(BlockKind kind, string content, int level)
        {
            return new Block { Kind = kind, Level = level, Spans = ParseInline(content) };
        }

        private static void Inline(string s, Span style, List<Span> output)
        {
            var plain = new StringBuilder();
            Action flush = () =>
            {
                if (plain.Length == 0) return;
                var span = style.Clone();
                span.Text = plain.ToString();
                output.Add(span);
                plain.Clear();
            };

            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];

                if (c == '\\' && i + 1 < s.Length && (char.IsPunctuation(s[i + 1]) || char.IsSymbol(s[i + 1])))
                {
                    plain.Append(s[i + 1]);
                    i += 2;
                    continue;
                }

                if (c == '`')
                {
                    int ticks = i + 1 < s.Length && s[i + 1] == '`' ? 2 : 1;
                    int close = s.IndexOf(new string('`', ticks), i + ticks, StringComparison.Ordinal);
                    if (close > i + ticks)
                    {
                        flush();
                        var span = style.Clone();
                        span.Code = true;
                        span.Text = s.Substring(i + ticks, close - i - ticks);
                        output.Add(span);
                        i = close + ticks;
                    }
                    else
                    {
                        plain.Append('`', ticks);
                        i += ticks;
                    }
                    continue;
                }

                if (style.Url == null && (At(s, i, "http://") || At(s, i, "https://")))
                {
                    int end = i;
                    while (end < s.Length && !char.IsWhiteSpace(s[end]) && s[end] != '<') end++;
                    var url = s.Substring(i, end - i).TrimEnd('.', ',', ':', ';', '!', '?', '\'', '"', ')', ']', '*', '_', '~', '|');
                    if (IsWebUrl(url))
                    {
                        flush();
                        var span = style.Clone();
                        span.Url = url;
                        span.Text = url;
                        output.Add(span);
                        i += url.Length;
                        continue;
                    }
                }

                if (c == '[' && style.Url == null)
                {
                    int middle = s.IndexOf("](", i + 1, StringComparison.Ordinal);
                    int end = middle < 0 ? -1 : s.IndexOf(')', middle + 2);
                    if (middle > i + 1 && end > middle)
                    {
                        var url = s.Substring(middle + 2, end - middle - 2).Trim();
                        if (IsWebUrl(url))
                        {
                            flush();
                            var linked = style.Clone();
                            linked.Url = url;
                            Inline(s.Substring(i + 1, middle - i - 1), linked, output);
                            i = end + 1;
                            continue;
                        }
                    }
                }

                var delimiter = Delimiters.FirstOrDefault(d => At(s, i, d));
                if (delimiter != null)
                {
                    int start = i + delimiter.Length;
                    int close = CanOpen(s, i, delimiter) ? FindClose(s, start, delimiter) : -1;
                    if (close > start && CanClose(s, close, delimiter))
                    {
                        flush();
                        var child = style.Clone();
                        Apply(child, delimiter);
                        Inline(s.Substring(start, close - start), child, output);
                        i = close + delimiter.Length;
                        continue;
                    }
                    // '***' 는 '**' 로 다시 시도할 수 있게 한 글자만 넘긴다
                    int skip = delimiter == "***" ? 1 : delimiter.Length;
                    plain.Append(s, i, skip);
                    i += skip;
                    continue;
                }

                plain.Append(c);
                i++;
            }
            flush();
        }

        private static void Apply(Span span, string delimiter)
        {
            switch (delimiter)
            {
                case "||": span.Spoiler = true; break;
                case "***": span.Bold = span.Italic = true; break;
                case "**": span.Bold = true; break;
                case "__": span.Underline = true; break;
                case "~~": span.Strike = true; break;
                default: span.Italic = true; break;
            }
        }

        private static bool CanOpen(string s, int i, string delimiter)
        {
            if (delimiter.Length > 1) return true;
            if (i + 1 >= s.Length || char.IsWhiteSpace(s[i + 1])) return false;
            // snake_case 는 기울임이 아니다
            return delimiter != "_" || i == 0 || !char.IsLetterOrDigit(s[i - 1]);
        }

        private static bool CanClose(string s, int close, string delimiter)
        {
            if (delimiter == "*") return !char.IsWhiteSpace(s[close - 1]);
            if (delimiter == "_") return close + 1 >= s.Length || !char.IsLetterOrDigit(s[close + 1]);
            return true;
        }

        private static int FindClose(string s, int from, string delimiter)
        {
            int j = from;
            while (j < s.Length)
            {
                if (s[j] == '\\') { j += 2; continue; }
                if (s[j] == '`')
                {
                    int code = s.IndexOf('`', j + 1);
                    if (code >= 0) { j = code + 1; continue; }
                }
                if (At(s, j, delimiter))
                {
                    char d = delimiter[0];
                    // *기울임 **굵게** 기울임* : 안쪽의 '**' 는 건너뛴다
                    if (delimiter.Length == 1 && j + 1 < s.Length && s[j + 1] == d) { j += 2; continue; }
                    // **굵게 *기울임*** : 뒤쪽 두 개가 닫는 기호
                    if (delimiter.Length == 2 && j + 2 < s.Length && s[j + 2] == d) { j++; continue; }
                    if (j > from) return j;
                }
                j++;
            }
            return -1;
        }

        private static bool At(string s, int i, string value)
        {
            return string.CompareOrdinal(s, i, value, 0, value.Length) == 0;
        }

        /// <summary>메모의 링크로 실행 파일이나 임의 프로토콜을 열지 않도록 http/https 만 허용.</summary>
        public static bool IsWebUrl(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri)
                   && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
