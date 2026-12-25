using System.Drawing;
using System.Linq;

namespace ScreenTranslate.Tests
{
    public static class SelectionShapeTests
    {
        static int Area(Rectangle r)
        {
            return r.Width * r.Height;
        }

        public static void OutlineIsFourStripsAlongTheEdges()
        {
            Rectangle[] strips = SelectionShape.OutlineStrips(new Size(100, 60), 3);
            Check.Equal(4, strips.Length);
            var whole = new Rectangle(0, 0, 100, 60);
            Check.True(strips.All(whole.Contains), "inside the rectangle");
            Check.True(strips.Any(s => s.Contains(0, 0)) && strips.Any(s => s.Contains(99, 59)) && strips.Any(s => s.Contains(0, 59)) && strips.Any(s => s.Contains(99, 0)), "all corners");
            Check.True(!strips.Any(s => s.Contains(50, 30)) && !strips.Any(s => s.Contains(3, 3)), "the middle stays free");
            Check.True(strips.Any(s => s.Contains(2, 30)) && strips.Any(s => s.Contains(50, 2)) && strips.Any(s => s.Contains(97, 30)) && strips.Any(s => s.Contains(50, 57)), "three pixels thick on every side");
        }

        public static void StripsDoNotOverlap()
        {
            Rectangle[] strips = SelectionShape.OutlineStrips(new Size(100, 60), 3);
            Check.Equal(100 * 60 - 94 * 54, strips.Sum(Area), "outline area");
        }

        public static void RectangleTooSmallForAMiddleIsFilledWhole()
        {
            Rectangle[] strips = SelectionShape.OutlineStrips(new Size(5, 40), 3);
            Check.Equal(1, strips.Length);
            Check.Equal(new Rectangle(0, 0, 5, 40), strips[0]);
        }
    }
}
