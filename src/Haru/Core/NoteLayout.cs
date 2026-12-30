using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Haru.Core
{
    /// <summary>
    /// 스티커 메모의 배치 계산. 사각형은 그림자 여백(margin)을 포함한 창 전체이며
    /// 눈에 보이는 카드끼리 맞닿게 한다.
    /// </summary>
    public static class NoteLayout
    {
        public const float DefaultWidth = 274;
        private const float Tolerance = 1.5f;

        /// <summary>달력 왼쪽에 도킹. 왼쪽에 자리가 없으면 오른쪽.</summary>
        public static RectangleF Dock(RectangleF calendar, float width, float height, float margin, float screenLeft)
        {
            float left = calendar.Left + margin * 2 - width;
            if (left + margin < screenLeft) left = calendar.Right - margin * 2;
            return new RectangleF(left, calendar.Top, width, height);
        }

        /// <summary>카드가 달력의 좌우에 맞닿고 윗선이 같으면 도킹 상태.</summary>
        public static bool IsDocked(RectangleF note, RectangleF calendar, float margin)
        {
            bool onLeft = Math.Abs((note.Right - margin) - (calendar.Left + margin)) <= Tolerance;
            bool onRight = Math.Abs((note.Left + margin) - (calendar.Right - margin)) <= Tolerance;
            return (onLeft || onRight) && Math.Abs(note.Top - calendar.Top) <= Tolerance;
        }

        /// <summary>
        /// 달력이 from 에서 to 로 바뀌었을 때 메모의 새 자리. 메모는 자기 쪽 달력 가장자리, 달력 윗선과의
        /// 간격을 유지한다. 달력과 높이가 같던 메모는 높이도 따라간다.
        /// </summary>
        public static RectangleF Follow(RectangleF note, RectangleF from, RectangleF to)
        {
            bool leftSide = note.Left + note.Width / 2 < from.Left + from.Width / 2;
            float dx = leftSide ? to.Left - from.Left : to.Right - from.Right;
            float height = Math.Abs(note.Height - from.Height) <= Tolerance ? to.Height : note.Height;
            return new RectangleF(note.X + dx, note.Y + to.Top - from.Top, note.Width, height);
        }

        /// <summary>
        /// 따라 움직인 메모가 화면 밖으로 나가면 달력 반대편으로 넘기고, 그래도 넘치면 화면 안으로 당긴다.
        /// 달력 자체가 화면 밖에 걸친 만큼은 허용해 나란한 줄을 유지한다.
        /// </summary>
        public static RectangleF KeepOnScreen(RectangleF note, RectangleF calendar, RectangleF screen, float margin)
        {
            var allowed = RectangleF.Union(screen, RectangleF.Inflate(calendar, -margin, -margin));
            var card = RectangleF.Inflate(note, -margin, -margin);
            if (allowed.Contains(card)) return note;

            float x = note.X;
            if (card.Left < allowed.Left || card.Right > allowed.Right)
            {
                // 달력 중심을 축으로 뒤집으면 간격과 이어 붙인 순서가 그대로 유지된다
                float mirrored = calendar.Left + calendar.Right - note.Right;
                if (mirrored + margin >= screen.Left && mirrored + note.Width - margin <= screen.Right) x = mirrored;
            }
            x = Math.Max(allowed.Left - margin, Math.Min(x, allowed.Right - note.Width + margin));
            float y = Math.Max(allowed.Top - margin, Math.Min(note.Y, allowed.Bottom - note.Height + margin));
            return new RectangleF(x, y, note.Width, note.Height);
        }

        /// <summary>열린 메모를 가리지 않게 그 왼쪽에 이어 붙인다. 자리가 없으면 계단식.</summary>
        public static RectangleF AvoidOverlap(RectangleF target, IList<RectangleF> open, float margin, float screenLeft)
        {
            var result = target;
            for (int i = 0; i < open.Count && Covers(result, open, margin); i++)
            {
                float left = result.Left - result.Width + margin * 2;
                if (left + margin < screenLeft) break;
                result.X = left;
            }
            if (!Covers(result, open, margin)) return result;

            result = target;
            for (int i = 0; i < 12 && open.Any(o => Math.Abs(o.Left - result.Left) < 8 && Math.Abs(o.Top - result.Top) < 8); i++)
                result.Offset(28, 28);
            return result;
        }

        /// <summary>카드 면적의 절반 이상이 다른 메모에 가려지는가.</summary>
        private static bool Covers(RectangleF target, IList<RectangleF> open, float margin)
        {
            var card = RectangleF.Inflate(target, -margin, -margin);
            return open.Any(o =>
            {
                var overlap = RectangleF.Intersect(card, RectangleF.Inflate(o, -margin, -margin));
                return overlap.Width * overlap.Height > card.Width * card.Height / 2;
            });
        }
    }
}
