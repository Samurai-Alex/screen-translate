using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScreenTranslate
{
    /// Back and Forward match the Windows numbers of the side buttons (XBUTTON1, XBUTTON2).
    public enum TriggerButton { None = 0, Back = 1, Forward = 2, Middle = 3 }

    [Flags]
    public enum KeyModifiers { None = 0, Ctrl = 1, Alt = 2, Shift = 4 }

    public static class VirtualKeys
    {
        public const int Escape = 0x1B;
        const int Shift = 0x10, Control = 0x11, Menu = 0x12;
        const int LeftShift = 0xA0, RightShift = 0xA1, LeftControl = 0xA2, RightControl = 0xA3, LeftMenu = 0xA4, RightMenu = 0xA5;
        const int LeftWin = 0x5B, RightWin = 0x5C;
        const int FirstKeyboardKey = 0x08;
        const int Last = 0xFE;

        /// The modifier a key stands for, either side of the keyboard; None for every other key.
        public static KeyModifiers ModifierOf(int key)
        {
            switch (key)
            {
                case Shift: case LeftShift: case RightShift: return KeyModifiers.Shift;
                case Control: case LeftControl: case RightControl: return KeyModifiers.Ctrl;
                case Menu: case LeftMenu: case RightMenu: return KeyModifiers.Alt;
                default: return KeyModifiers.None;
            }
        }

        /// Keys that can be held to select: not a modifier, not a Windows key (it opens Start),
        /// not Esc (it closes the translation) and not a mouse button code.
        public static bool CanBeTrigger(int key)
        {
            return key >= FirstKeyboardKey && key <= Last && ModifierOf(key) == KeyModifiers.None
                && key != LeftWin && key != RightWin && key != Escape;
        }
    }

    /// What the user holds to select an area: a mouse button, a key with optional modifiers, or modifiers alone.
    public struct Trigger : IEquatable<Trigger>
    {
        /// One modifier alone is held all the time in normal work (Ctrl+click, Shift+arrows), so it cannot be a trigger.
        public const int MinModifiersAlone = 2;
        const char Separator = '+';

        public static readonly Trigger Default = new Trigger(TriggerButton.Back);

        public readonly TriggerButton Button;
        public readonly int Key;
        public readonly KeyModifiers Modifiers;

        public Trigger(TriggerButton button)
        {
            Button = button;
            Key = 0;
            Modifiers = KeyModifiers.None;
        }

        public Trigger(int key, KeyModifiers modifiers)
        {
            Button = TriggerButton.None;
            Key = key;
            Modifiers = modifiers;
        }

        public bool IsMouse { get { return Button != TriggerButton.None; } }

        public bool IsValid
        {
            get
            {
                if (IsMouse) return Enum.IsDefined(typeof(TriggerButton), Button);
                if (Key != 0) return VirtualKeys.CanBeTrigger(Key);
                return CountOf(Modifiers) >= MinModifiersAlone;
            }
        }

        static int CountOf(KeyModifiers modifiers)
        {
            int count = 0;
            foreach (KeyModifiers one in AllModifiers) if ((modifiers & one) != 0) count++;
            return count;
        }

        public static readonly KeyModifiers[] AllModifiers = { KeyModifiers.Ctrl, KeyModifiers.Alt, KeyModifiers.Shift };

        /// "back", "middle", "ctrl+alt", "ctrl+81" (the number is the Windows key code).
        public override string ToString()
        {
            if (IsMouse) return Button.ToString().ToLowerInvariant();
            var parts = new List<string>();
            foreach (KeyModifiers one in AllModifiers)
                if ((Modifiers & one) != 0) parts.Add(one.ToString().ToLowerInvariant());
            if (Key != 0) parts.Add(Key.ToString(CultureInfo.InvariantCulture));
            return string.Join(Separator.ToString(), parts);
        }

        public static bool TryParse(string text, out Trigger trigger)
        {
            trigger = Default;
            TriggerButton button;
            // Comparing the name back rejects the lists ("back, forward") that Enum.TryParse would also accept.
            if (!IsNumber(text) && Enum.TryParse(text, true, out button) && button != TriggerButton.None
                && string.Equals(button.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                trigger = new Trigger(button);
                return true;
            }
            int key = 0;
            KeyModifiers modifiers = KeyModifiers.None;
            foreach (string part in text.Split(Separator))
            {
                KeyModifiers one;
                int number;
                if (IsNumber(part) && key == 0 && int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out number)) key = number;
                else if (!IsNumber(part) && Enum.TryParse(part, true, out one) && Array.IndexOf(AllModifiers, one) >= 0) modifiers |= one;
                else return false;
            }
            var parsed = new Trigger(key, modifiers);
            if (!parsed.IsValid) return false;
            trigger = parsed;
            return true;
        }

        /// Enum.TryParse also accepts numbers, which would let "3" mean a button or "2" mean Alt.
        static bool IsNumber(string text)
        {
            return text.Length > 0 && char.IsDigit(text[0]);
        }

        public bool Equals(Trigger other)
        {
            return Button == other.Button && Key == other.Key && Modifiers == other.Modifiers;
        }

        public override bool Equals(object other)
        {
            return other is Trigger && Equals((Trigger)other);
        }

        public override int GetHashCode()
        {
            return ((int)Button << 16) ^ (Key << 4) ^ (int)Modifiers;
        }
    }

    public enum KeySignal { None, TriggerDown, TriggerUp, Cancel }

    public struct KeyResult
    {
        public readonly bool Swallow;
        public readonly KeySignal Signal;

        public KeyResult(bool swallow, KeySignal signal)
        {
            Swallow = swallow;
            Signal = signal;
        }
    }

    /// Turns key presses into "trigger held" and "trigger released" for a keyboard trigger.
    public sealed class KeyTriggerLogic
    {
        static readonly KeyResult Pass = new KeyResult(false, KeySignal.None);

        readonly Trigger trigger;
        bool held;
        // The gesture was dropped while the keys are still down: nothing more happens until they are released.
        bool cancelled;

        public KeyTriggerLogic(Trigger trigger)
        {
            this.trigger = trigger;
        }

        /// modifiersBefore: the modifiers held just before this key went down.
        public KeyResult Down(int key, KeyModifiers modifiersBefore)
        {
            if (trigger.Key != 0)
            {
                if (key != trigger.Key) return Pass;
                // Repeats of the held key stay hidden too, or they would type into the program below.
                if (held) return new KeyResult(true, KeySignal.None);
                if (modifiersBefore != trigger.Modifiers) return Pass;
                held = true;
                return new KeyResult(true, KeySignal.TriggerDown);
            }

            KeyModifiers pressed = VirtualKeys.ModifierOf(key);
            bool completesTrigger = pressed != KeyModifiers.None && (modifiersBefore | pressed) == trigger.Modifiers;
            if (held)
            {
                if (cancelled || completesTrigger) return Pass;
                // Another key with the modifiers is an ordinary shortcut (Ctrl+Alt+Del), not a selection.
                cancelled = true;
                return new KeyResult(false, KeySignal.Cancel);
            }
            if (!completesTrigger || modifiersBefore == trigger.Modifiers) return Pass;
            held = true;
            return new KeyResult(false, KeySignal.TriggerDown);
        }

        public KeyResult Up(int key)
        {
            if (!held) return Pass;
            bool endsTrigger = trigger.Key != 0 ? key == trigger.Key : (VirtualKeys.ModifierOf(key) & trigger.Modifiers) != 0;
            if (!endsTrigger) return Pass;
            var result = new KeyResult(trigger.Key != 0, cancelled ? KeySignal.None : KeySignal.TriggerUp);
            held = cancelled = false;
            return result;
        }

        /// Drops the current gesture; the keys still held do nothing until released.
        public void Cancel()
        {
            cancelled = held;
        }
    }
}
