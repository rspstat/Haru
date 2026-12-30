using System.Drawing;
using Haru.Core;
using Xunit;

namespace Haru.Tests
{
    public class EdgeSnapTests
    {
        private static readonly Rectangle Area = new Rectangle(0, 0, 1920, 1032);

        private static Point Snap(int x, int y)
        {
            return EdgeSnap.Apply(new Rectangle(x, y, 800, 600), Area, 14, 24);
        }

        [Fact]
        public void NearTopRight_SticksCardToCorner()
        {
            // 드래그로 도달 가능한 한계(y = 0)에서 놓아도 카드가 모서리에 붙는다
            Assert.Equal(new Point(1920 - 800 + 14, -14), Snap(1110, 0));
        }

        [Fact]
        public void AwayFromEdges_StaysPut()
        {
            Assert.Equal(new Point(500, 200), Snap(500, 200));
        }

        [Fact]
        public void BottomLeft_AlsoSnaps()
        {
            Assert.Equal(new Point(-14, 1032 - 600 + 14), Snap(0, 430));
        }

        [Fact]
        public void SecondMonitorOffset_IsRespected()
        {
            var second = new Rectangle(1920, 0, 2560, 1400);
            var result = EdgeSnap.Apply(new Rectangle(3670, 5, 800, 600), second, 14, 24);
            Assert.Equal(new Point(1920 + 2560 - 800 + 14, -14), result);
        }
    }
}
