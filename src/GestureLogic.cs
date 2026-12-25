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
}
