#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using ShortcutKey = UnityEngine.InputSystem.Key;
#else
using UnityEngine;
using ShortcutKey = UnityEngine.KeyCode;
#endif

namespace DepotUI
{
    internal static class DepotKeys
    {
#if ENABLE_INPUT_SYSTEM
        const ShortcutKey FirstDigit = ShortcutKey.Digit1;
        const ShortcutKey FirstPad = ShortcutKey.Numpad1;
#else
        const ShortcutKey FirstDigit = ShortcutKey.Alpha1;
        const ShortcutKey FirstPad = ShortcutKey.Keypad1;
#endif
        static bool Down(ShortcutKey key)
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        internal static bool Guide => Down(ShortcutKey.F1);
        internal static bool Settings => Down(ShortcutKey.Escape);
        internal static bool DemoNotice => Down(ShortcutKey.F6);
        internal static bool DemoParcel => Down(ShortcutKey.F7);
        internal static bool DemoResult => Down(ShortcutKey.F8);

        internal static int PressedParcelSlot()
        {
            for (int slot = 0; slot < 3; slot++)
            {
                if (Down(FirstDigit + slot) || Down(FirstPad + slot)) return slot;
            }
            return -1;
        }
    }
}

