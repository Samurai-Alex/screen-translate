using System;
using System.Drawing;

namespace ScreenTranslate
{
    public enum GestureSignal { None, Begin, Update, Complete, Cancel, ReplayClick }

    public struct GestureResult
    {
        public readonly bool Swallow;
        public readonly GestureSignal Signal;

        public GestureResult(bool swallow, GestureSignal signal)
        {
            Swallow = swallow;
            Signal = signal;
        }
    }

    /// Turns presses of the trigger and mouse moves into "plain click" or "area selected".
    public sealed class GestureLogic
    {
        public const int DragThresholdPx = 6;
        public const int MinSelectionPx = 8;

        enum State { Idle, Armed, Selecting }

        static readonly GestureResult Pass = new GestureResult(false, GestureSignal.None);

        State state = State.Idle;
        Point anchor;
        Point current;

        /// True from the press of the trigger until its release.
        public bool Active { get { return state != State.Idle; } }

        public Rectangle Selection
        {
            get
            {
                return Rectangle.FromLTRB(
                    Math.Min(anchor.X, current.X), Math.Min(anchor.Y, current.Y),
                    Math.Max(anchor.X, current.X), Math.Max(anchor.Y, current.Y));
            }
        }

        public GestureResult TriggerDown(Point position)
        {
            state = State.Armed;
            anchor = current = position;
            return new GestureResult(true, GestureSignal.None);
        }

        public GestureResult Move(Point position)
        {
            if (state == State.Idle) return Pass;
            current = position;
            if (state == State.Selecting) return new GestureResult(false, GestureSignal.Update);
            bool dragged = Math.Abs(position.X - anchor.X) > DragThresholdPx || Math.Abs(position.Y - anchor.Y) > DragThresholdPx;
            if (!dragged) return Pass;
            state = State.Selecting;
            return new GestureResult(false, GestureSignal.Begin);
        }

        public GestureResult TriggerUp(Point position)
        {
            if (state == State.Idle) return Pass;
            bool wasSelecting = state == State.Selecting;
            state = State.Idle;
            // The press was swallowed, so a plain click has to be sent again as a whole.
            if (!wasSelecting) return new GestureResult(true, GestureSignal.ReplayClick);
            current = position;
            Rectangle area = Selection;
            bool bigEnough = area.Width >= MinSelectionPx && area.Height >= MinSelectionPx;
            return new GestureResult(true, bigEnough ? GestureSignal.Complete : GestureSignal.Cancel);
        }

        public void Reset()
        {
            state = State.Idle;
        }
    }

    /// The look of the rectangle that is dragged out, as far as it is plain geometry.
    public static class SelectionShape
    {
        /// The four strips of an outline that lies along the edges inside a rectangle of the given size;
        /// the whole rectangle when it is too small to have a middle.
        public static Rectangle[] OutlineStrips(Size size, int thickness)
        {
            if (size.Width <= 2 * thickness || size.Height <= 2 * thickness) return new[] { new Rectangle(Point.Empty, size) };
            int between = size.Height - 2 * thickness;
            return new[]
            {
                new Rectangle(0, 0, size.Width, thickness),
                new Rectangle(0, size.Height - thickness, size.Width, thickness),
                new Rectangle(0, thickness, thickness, between),
                new Rectangle(size.Width - thickness, thickness, thickness, between),
            };
        }
    }
}
