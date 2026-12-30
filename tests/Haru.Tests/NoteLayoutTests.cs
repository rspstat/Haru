using System.Drawing;
using Haru.Core;
using Xunit;

namespace Haru.Tests
{
    public class NoteLayoutTests
    {
        // 화면 오른쪽 위에 붙은 달력 (그림자 여백 14 포함)
        private static readonly RectangleF Calendar = new RectangleF(908, -14, 1026, 715);
        private static readonly RectangleF[] None = new RectangleF[0];

        private static RectangleF Docked()
        {
            return NoteLayout.Dock(Calendar, NoteLayout.DefaultWidth, Calendar.Height, 14, 0);
        }

        [Fact]
        public void DocksLeftOfCalendar_WithSameHeight()
        {
            var note = Docked();
            Assert.Equal(Calendar.Left + 14, note.Right - 14);      // 카드끼리 맞닿음
            Assert.Equal((Calendar.Top, Calendar.Height), (note.Top, note.Height));
            Assert.True(NoteLayout.IsDocked(note, Calendar, 14));
        }

        [Fact]
        public void DocksRight_WhenNoRoomOnLeft()
        {
            var atLeftEdge = new RectangleF(-14, -14, 1026, 715);
            var note = NoteLayout.Dock(atLeftEdge, 274, 715, 14, 0);
            Assert.Equal(atLeftEdge.Right - 14, note.Left + 14);
            Assert.True(NoteLayout.IsDocked(note, atLeftEdge, 14));
        }

        [Fact]
        public void SecondNote_StacksFurtherLeft()
        {
            var first = Docked();
            var second = NoteLayout.AvoidOverlap(Docked(), new[] { first }, 14, 0);
            Assert.Equal(first.Left + 14, second.Right - 14);
            Assert.Equal(first.Top, second.Top);

            var third = NoteLayout.AvoidOverlap(Docked(), new[] { first, second }, 14, 0);
            Assert.Equal(second.Left + 14, third.Right - 14);
        }

        [Fact]
        public void Cascades_WhenScreenIsFull()
        {
            var target = new RectangleF(0, 0, 274, 400);
            var result = NoteLayout.AvoidOverlap(target, new[] { target }, 14, 0);
            Assert.Equal(new PointF(28, 28), result.Location);
        }

        [Fact]
        public void NoOpenNotes_KeepsTarget()
        {
            Assert.Equal(Docked(), NoteLayout.AvoidOverlap(Docked(), None, 14, 0));
        }

        [Fact]
        public void MovedAway_IsNotDocked()
        {
            var note = Docked();
            note.Offset(-100, 40);
            Assert.False(NoteLayout.IsDocked(note, Calendar, 14));
        }

        private static readonly RectangleF Screen = new RectangleF(0, 0, 1920, 1080);

        [Fact]
        public void CalendarMoved_EveryNoteKeepsItsOffset()
        {
            var to = Calendar;
            to.Offset(-300, 100);
            foreach (var note in new[] { Docked(), new RectangleF(100, 500, 300, 200), new RectangleF(1700, 750, 274, 270) })
            {
                var moved = NoteLayout.Follow(note, Calendar, to);
                Assert.Equal(new RectangleF(note.X - 300, note.Y + 100, note.Width, note.Height), moved);
            }
        }

        [Fact]
        public void CalendarResizedFromLeft_DockedNoteStaysAttached_WithSameHeight()
        {
            var to = new RectangleF(Calendar.X - 100, Calendar.Y, Calendar.Width + 100, Calendar.Height + 60);
            var note = NoteLayout.Follow(Docked(), Calendar, to);
            Assert.True(NoteLayout.IsDocked(note, to, 14));
            Assert.Equal(to.Height, note.Height);
        }

        [Fact]
        public void CalendarResizedFromRight_LeftNoteStays_AndOwnHeightIsKept()
        {
            var to = new RectangleF(Calendar.X, Calendar.Y, Calendar.Width - 200, Calendar.Height - 100);
            var note = new RectangleF(100, 100, 274, 300);
            Assert.Equal(note, NoteLayout.Follow(note, Calendar, to));
        }

        [Fact]
        public void CalendarAtLeftEdge_NotesFlipRight_InTheSameOrder()
        {
            var calendar = new RectangleF(-14, -14, 1026, 715);
            var first = new RectangleF(calendar.Left + 28 - 274, -14, 274, 715);
            var second = new RectangleF(first.Left + 28 - 274, -14, 274, 715);

            var a = NoteLayout.KeepOnScreen(first, calendar, Screen, 14);
            var b = NoteLayout.KeepOnScreen(second, calendar, Screen, 14);

            Assert.True(NoteLayout.IsDocked(a, calendar, 14));
            Assert.Equal(a.Right - 14, b.Left + 14);
        }

        [Fact]
        public void CalendarHangingOffBottom_NoteStaysAligned()
        {
            var calendar = new RectangleF(600, 600, 760, 600);
            var note = NoteLayout.Dock(calendar, 274, 600, 14, 0);
            Assert.Equal(note, NoteLayout.KeepOnScreen(note, calendar, Screen, 14));
        }

        [Fact]
        public void NoteLeftFarOutside_IsPulledBack()
        {
            var note = NoteLayout.KeepOnScreen(new RectangleF(-900, 2000, 274, 300), Calendar, Screen, 14);
            var card = RectangleF.Inflate(note, -14, -14);
            Assert.True(Screen.Contains(card));
        }

        [Fact]
        public void DragNearCalendar_Snaps()
        {
            var calendar = new Rectangle(908, -14, 1026, 715);
            var snapped = EdgeSnap.ToNeighbor(new Rectangle(650, 0, 274, 715), calendar, 14, 24);
            Assert.Equal(new Point(908 + 28 - 274, -14), snapped);
        }

        [Fact]
        public void DragFarFromCalendar_DoesNotSnap()
        {
            var calendar = new Rectangle(908, -14, 1026, 715);
            Assert.Null(EdgeSnap.ToNeighbor(new Rectangle(100, 0, 274, 400), calendar, 14, 24));
        }
    }
}
