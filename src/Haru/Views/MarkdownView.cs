using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Haru.Core;
using Block = Haru.Core.Block;
using Span = Haru.Core.Span;

namespace Haru.Views
{
    /// <summary>파싱한 마크다운을 디스코드 메시지처럼 그린다.</summary>
    internal static class MarkdownView
    {
        private static readonly FontFamily Mono = new FontFamily("Consolas, Malgun Gothic");

        public static FrameworkElement Build(string markdown, double size)
        {
            var root = new StackPanel();
            StackPanel quote = null;    // 연속한 인용 줄은 막대 하나로 묶는다

            foreach (var block in Markdown.Parse(markdown))
            {
                var element = Element(block, size);
                if (!block.Quoted)
                {
                    quote = null;
                    root.Children.Add(element);
                    continue;
                }
                if (quote == null)
                {
                    quote = new StackPanel();
                    var bar = new Border
                    {
                        BorderThickness = new Thickness(3, 0, 0, 0),
                        Padding = new Thickness(9, 0, 0, 0),
                        Margin = new Thickness(0, 2, 0, 2),
                        Child = quote,
                    };
                    bar.SetResourceReference(Border.BorderBrushProperty, "TextMuted");
                    root.Children.Add(bar);
                }
                quote.Children.Add(element);
            }
            return root;
        }

        private static FrameworkElement Element(Block block, double size)
        {
            switch (block.Kind)
            {
                case BlockKind.Blank:
                    return new Border { Height = size * 0.8 };

                case BlockKind.Code:
                    var code = new TextBlock
                    {
                        Text = block.Code, FontFamily = Mono, FontSize = size * 0.92, TextWrapping = TextWrapping.Wrap,
                    };
                    var box = new Border { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 3, 0, 3), Child = code };
                    box.SetResourceReference(Border.BackgroundProperty, "CodeBg");
                    box.SetResourceReference(Border.CornerRadiusProperty, "ItemRadius");
                    return box;

                case BlockKind.Heading:
                    double scale = block.Level == 1 ? 1.55 : block.Level == 2 ? 1.32 : 1.14;
                    var heading = Line(block, size * scale);
                    heading.FontWeight = FontWeights.Bold;
                    heading.Margin = new Thickness(0, 4, 0, 3);
                    return heading;

                case BlockKind.Subtext:
                    var sub = Line(block, size * 0.82);
                    sub.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                    return sub;

                case BlockKind.ListItem:
                    var grid = new Grid { Margin = new Thickness(2 + block.Level * 16, 0, 0, 0) };
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    grid.ColumnDefinitions.Add(new ColumnDefinition());
                    grid.Children.Add(new TextBlock { Text = block.Marker, FontSize = size, MinWidth = 14, Margin = new Thickness(0, 0, 4, 0) });
                    var content = Line(block, size);
                    Grid.SetColumn(content, 1);
                    grid.Children.Add(content);
                    return grid;

                default:
                    return Line(block, size);
            }
        }

        private static TextBlock Line(Block block, double size)
        {
            var text = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap };
            foreach (var span in block.Spans) text.Inlines.Add(ToInline(span));
            return text;
        }

        private static Inline ToInline(Span span)
        {
            var run = new Run(span.Text);
            if (span.Bold) run.FontWeight = FontWeights.Bold;
            if (span.Italic) run.FontStyle = FontStyles.Italic;

            var decorations = new TextDecorationCollection();
            if (span.Underline) decorations.Add(TextDecorations.Underline);
            if (span.Strike) decorations.Add(TextDecorations.Strikethrough);
            if (decorations.Count > 0) run.TextDecorations = decorations;

            if (span.Code)
            {
                run.FontFamily = Mono;
                run.SetResourceReference(TextElement.BackgroundProperty, "CodeBg");
            }

            if (span.Spoiler)
            {
                // 글자색과 배경색을 같게 해서 가리고, 누르면 드러낸다
                run.SetResourceReference(TextElement.BackgroundProperty, "TextMuted");
                run.SetResourceReference(TextElement.ForegroundProperty, "TextMuted");
                run.Cursor = System.Windows.Input.Cursors.Hand;
                bool hidden = true;
                run.MouseLeftButtonUp += (s, e) =>
                {
                    if (!hidden) return;
                    hidden = false;
                    e.Handled = true;
                    run.SetResourceReference(TextElement.BackgroundProperty, "CodeBg");
                    run.ClearValue(TextElement.ForegroundProperty);
                };
                return run;
            }

            if (span.Url == null) return run;

            var link = new Hyperlink(run) { ToolTip = span.Url };
            link.SetResourceReference(TextElement.ForegroundProperty, "Accent");
            var url = span.Url;
            link.Click += (s, e) =>
            {
                if (Markdown.IsWebUrl(url)) Process.Start(url);
            };
            return link;
        }
    }
}
