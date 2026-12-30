using System.Linq;
using Haru.Core;
using Xunit;

namespace Haru.Tests
{
    public class MarkdownTests
    {
        /// <summary>"글자:서식" 목록으로 요약. b i u s c(코드) p(스포일러) l(링크)</summary>
        private static string Inline(string text)
        {
            return string.Join("|", Markdown.ParseInline(text).Select(s =>
            {
                var flags = (s.Bold ? "b" : "") + (s.Italic ? "i" : "") + (s.Underline ? "u" : "")
                          + (s.Strike ? "s" : "") + (s.Code ? "c" : "") + (s.Spoiler ? "p" : "") + (s.Url != null ? "l" : "");
                return flags.Length == 0 ? s.Text : s.Text + ":" + flags;
            }));
        }

        [Theory]
        [InlineData("a **b** c", "a |b:b| c")]
        [InlineData("*b* _c_", "b:i| |c:i")]
        [InlineData("***x***", "x:bi")]
        [InlineData("**a *b***", "a :b|b:bi")]
        [InlineData("*a **b** c*", "a :i|b:bi| c:i")]
        [InlineData("__u__ ~~s~~ ||p||", "u:u| |s:s| |p:p")]
        [InlineData("`**raw**`", "**raw**:c")]
        public void Formats(string text, string expected)
        {
            Assert.Equal(expected, Inline(text));
        }

        [Theory]
        [InlineData("snake_case_name")]
        [InlineData("2 * 3 * 4")]
        [InlineData("닫히지 않은 **굵게")]
        [InlineData("a ` b")]
        public void LeavesPlainText(string text)
        {
            Assert.Equal(text, Inline(text));
        }

        [Fact]
        public void Escapes()
        {
            Assert.Equal("*x*", Inline(@"\*x\*"));
        }

        [Fact]
        public void KoreanTextAroundMarkers()
        {
            Assert.Equal("이건 |중요:b|한 일", Inline("이건 **중요**한 일"));
        }

        [Fact]
        public void Links_OnlyHttp()
        {
            Assert.Equal("https://a.com/x_y:l|.", Inline("https://a.com/x_y."));
            var masked = Assert.Single(Markdown.ParseInline("[문서](https://a.com)"));
            Assert.Equal(("문서", "https://a.com"), (masked.Text, masked.Url));

            // 실행 파일이나 다른 프로토콜은 링크가 되지 않는다
            Assert.All(Markdown.ParseInline("[x](file:///C:/a.exe) [y](javascript:alert(1))"), s => Assert.Null(s.Url));
        }

        [Fact]
        public void Blocks()
        {
            var blocks = Markdown.Parse("# 제목\n## 소제목\n-# 작게\n- 하나\n  - 둘\n3. 셋\n\n> 인용\n본문");
            Assert.Equal(new[]
            {
                BlockKind.Heading, BlockKind.Heading, BlockKind.Subtext, BlockKind.ListItem, BlockKind.ListItem,
                BlockKind.ListItem, BlockKind.Blank, BlockKind.Paragraph, BlockKind.Paragraph,
            }, blocks.Select(b => b.Kind));
            Assert.Equal(2, blocks[1].Level);
            Assert.Equal((1, "•"), (blocks[4].Level, blocks[4].Marker));
            Assert.Equal("3.", blocks[5].Marker);
            Assert.True(blocks[7].Quoted);
            Assert.False(blocks[8].Quoted);
        }

        [Fact]
        public void MultiLineQuote_RunsToEnd()
        {
            Assert.All(Markdown.Parse(">>> a\nb\nc"), b => Assert.True(b.Quoted));
        }

        [Fact]
        public void CodeFence()
        {
            var block = Assert.Single(Markdown.Parse("```cs\nvar x = 1;\n**그대로**\n```"));
            Assert.Equal((BlockKind.Code, "var x = 1;\n**그대로**"), (block.Kind, block.Code));
            Assert.Equal("hi", Assert.Single(Markdown.Parse("```hi```")).Code);
        }

        [Fact]
        public void UnclosedFence_StaysText()
        {
            var blocks = Markdown.Parse("```\nabc");
            Assert.All(blocks, b => Assert.Equal(BlockKind.Paragraph, b.Kind));
            Assert.Equal(2, blocks.Count);
        }

        [Theory]
        [InlineData("# **장보기** 목록\n우유", "장보기 목록")]
        [InlineData("\n- ||비밀||", "■■")]
        [InlineData("", "")]
        public void FirstLine_StripsMarkers(string text, string expected)
        {
            Assert.Equal(expected, Markdown.FirstLine(text));
        }
    }
}
