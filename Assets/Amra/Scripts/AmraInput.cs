using UnityEngine;
using UnityEngine.InputSystem;

namespace Amra
{
    /// <summary>
    /// Central input reader (keyboard/mouse + gamepad) on the new Input System.
    /// Keeping all bindings here makes it easy to remap controls later.
    /// </summary>
    public static class AmraInput
    {
        static Keyboard K => Keyboard.current;
        static Mouse Ms => Mouse.current;
        static Gamepad G => Gamepad.current;

        public static Vector2 Move
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (K != null)
                {
                    if (K.wKey.isPressed || K.upArrowKey.isPressed) v.y += 1f;
                    if (K.sKey.isPressed || K.downArrowKey.isPressed) v.y -= 1f;
                    if (K.dKey.isPressed || K.rightArrowKey.isPressed) v.x += 1f;
                    if (K.aKey.isPressed || K.leftArrowKey.isPressed) v.x -= 1f;
                }
                if (G != null)
                {
                    Vector2 s = G.leftStick.ReadValue();
                    float trig = G.rightTrigger.ReadValue() - G.leftTrigger.ReadValue();
                    if (Mathf.Abs(trig) > Mathf.Abs(s.y)) s.y = trig;
                    if (s.sqrMagnitude > v.sqrMagnitude) v = s;
                }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (Ms != null && Cursor.lockState == CursorLockMode.Locked) v += Ms.delta.ReadValue() * 0.12f;
                if (G != null) v += G.rightStick.ReadValue() * 3f;
                return v;
            }
        }

        public static float Zoom => Ms != null ? Ms.scroll.ReadValue().y : 0f;
        public static bool Sprint => (K != null && K.leftShiftKey.isPressed) || (G != null && G.leftStickButton.isPressed);
        public static bool JumpPressed => (K != null && K.spaceKey.wasPressedThisFrame) || (G != null && G.buttonSouth.wasPressedThisFrame);
        public static bool Brake => (K != null && K.spaceKey.isPressed) || (G != null && G.buttonSouth.isPressed);
        public static bool InteractPressed => (K != null && K.fKey.wasPressedThisFrame) || (G != null && G.buttonNorth.wasPressedThisFrame);
        public static bool ResetPressed => (K != null && K.rKey.wasPressedThisFrame) || (G != null && G.selectButton.wasPressedThisFrame);
        public static bool TimeOfDayPressed => (K != null && K.tKey.wasPressedThisFrame) || (G != null && G.dpad.up.wasPressedThisFrame);
        public static bool LeaveBuildPressed => (K != null && K.xKey.wasPressedThisFrame) || (G != null && G.dpad.left.wasPressedThisFrame);
        public static bool BuildPressed => (K != null && K.cKey.wasPressedThisFrame) || (G != null && G.rightStickButton.wasPressedThisFrame);
        public static bool WorkHeld => (K != null && K.eKey.isPressed) || (G != null && G.buttonEast.isPressed);
        public static bool WorkPressed => (K != null && K.eKey.wasPressedThisFrame) || (G != null && G.buttonEast.wasPressedThisFrame);
        public static bool HideHelpPressed => K != null && K.hKey.wasPressedThisFrame;
        public static bool MissionPressed => (K != null && K.mKey.wasPressedThisFrame) || (G != null && G.buttonWest.wasPressedThisFrame);
        public static bool EngineerTogglePressed => (K != null && K.tabKey.wasPressedThisFrame) || (G != null && G.startButton.wasPressedThisFrame);
        public static bool LayerKeyPressed(int index) => K != null && index >= 0 && index < 9 && K[Key.Digit1 + index].wasPressedThisFrame;

        /// <summary>Vertical fly input for the engineer drone: +1 up, -1 down.</summary>
        public static float FlyAxis
        {
            get
            {
                float v = 0f;
                if (K != null)
                {
                    if (K.spaceKey.isPressed || K.eKey.isPressed) v += 1f;
                    if (K.leftCtrlKey.isPressed || K.qKey.isPressed) v -= 1f;
                }
                if (G != null)
                {
                    if (G.rightShoulder.isPressed) v += 1f;
                    if (G.leftShoulder.isPressed) v -= 1f;
                }
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        public static bool EraPressed => (K != null && K.yKey.wasPressedThisFrame) || (G != null && G.dpad.down.wasPressedThisFrame);
        public static bool SitePressed => (K != null && K.bKey.wasPressedThisFrame) || (G != null && G.dpad.right.wasPressedThisFrame);

        public static bool LanguagePressed => K != null && K.lKey.wasPressedThisFrame;
        public static bool EscapePressed => K != null && K.escapeKey.wasPressedThisFrame;
        public static bool ClickPressed => Ms != null && Ms.leftButton.wasPressedThisFrame;
    }
}
