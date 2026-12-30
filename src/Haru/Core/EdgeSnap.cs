using System;
using System.Drawing;

namespace Haru.Core
{
    /// <summary>드래그를 놓은 위치가 화면 가장자리 근처면 딱 붙인다. 좌표는 물리 픽셀.</summary>
    public static class EdgeSnap
    {
        /// <param name="window">창 전체 영역 (그림자 여백 포함)</param>
        /// <param name="area">모니터의 작업 영역</param>
        /// <param name="margin">창 테두리와 눈에 보이는 카드 사이의 투명 여백</param>
        /// <param name="distance">이 거리 안이면 붙인다</param>
        /// <returns>창의 새 왼쪽 위 좌표</returns>
        public static Point Apply(Rectangle window, Rectangle area, int margin, int distance)
        {
            var card = Rectangle.Inflate(window, -margin, -margin);
            int x = window.X, y = window.Y;

            if (Math.Abs(card.Right - area.Right) <= distance) x += area.Right - card.Right;
            else if (Math.Abs(card.Left - area.Left) <= distance) x += area.Left - card.Left;

            if (Math.Abs(card.Top - area.Top) <= distance) y += area.Top - card.Top;
            else if (Math.Abs(card.Bottom - area.Bottom) <= distance) y += area.Bottom - card.Bottom;

            return new Point(x, y);
        }

        /// <summary>
        /// 다른 창(달력)의 좌우 가장자리 근처에 놓으면 맞닿게 붙이고 위/아래 선을 맞춘다.
        /// 붙일 대상이 아니면 null. 두 창의 그림자 여백은 같다.
        /// </summary>
        public static Point? ToNeighbor(Rectangle window, Rectangle neighbor, int margin, int distance)
        {
            var card = Rectangle.Inflate(window, -margin, -margin);
            var other = Rectangle.Inflate(neighbor, -margin, -margin);
            int x = window.X, y = window.Y;

            // 세로로 겹치지 않으면 옆에 붙은 것이 아니다
            if (card.Bottom <= other.Top || card.Top >= other.Bottom) return null;

            if (Math.Abs(card.Right - other.Left) <= distance) x += other.Left - card.Right;
            else if (Math.Abs(card.Left - other.Right) <= distance) x += other.Right - card.Left;
            else return null;

            if (Math.Abs(card.Top - other.Top) <= distance) y += other.Top - card.Top;
            else if (Math.Abs(card.Bottom - other.Bottom) <= distance) y += other.Bottom - card.Bottom;

            return new Point(x, y);
        }
    }
}
