using UnityEngine;

namespace MossBot
{
    /// <summary>Legacy Input Manager wrapper (BuildTools.Setup sets Active Input Handling = Input Manager).</summary>
    public static class InputWrap
    {
        public static bool Enabled = true;

        public static Vector2 Move
        {
            get
            {
                if (!Enabled) return Vector2.zero;
                float x = 0f, y = 0f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
                var v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        public static Vector2 Look => Enabled ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) : Vector2.zero;
        static bool ZoomModifier => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        /// <summary>Ctrl + wheel (or -/= keys) zooms the camera.</summary>
        public static float Zoom
        {
            get
            {
                if (!Enabled) return 0f;
                float z = ZoomModifier ? Input.mouseScrollDelta.y : 0f;
                if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus)) z += 0.15f;
                if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) z -= 0.15f;
                return z;
            }
        }

        /// <summary>Plain wheel cycles the multitool mode (+1 / -1).</summary>
        public static int ToolCycle
        {
            get
            {
                if (!Enabled || ZoomModifier) return 0;
                float s = Input.mouseScrollDelta.y;
                if (s > 0.01f) return -1;
                if (s < -0.01f) return 1;
                return 0;
            }
        }

        public static int ToolKey
        {
            get
            {
                if (!Enabled) return 0;
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) return 1;
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) return 2;
                if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) return 3;
                return 0;
            }
        }

        public static bool Jump => Enabled && Input.GetKeyDown(KeyCode.Space);
        public static bool JumpHeld => Enabled && Input.GetKey(KeyCode.Space);
        public static bool Dash => Enabled && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        public static bool Fire => Enabled && Input.GetMouseButton(0);
        public static bool FireDown => Enabled && Input.GetMouseButtonDown(0);
        public static bool CancelDown => Enabled && Input.GetMouseButtonDown(1);
        public static bool Interact => Enabled && Input.GetKeyDown(KeyCode.E);
        public static bool Inventory => Input.GetKeyDown(KeyCode.Tab);
        public static bool Journal => Input.GetKeyDown(KeyCode.J);
        public static bool Pause => Input.GetKeyDown(KeyCode.Escape);
        public static bool Help => Input.GetKeyDown(KeyCode.F1);
        public static bool AnyStart => Input.anyKeyDown;
    }
}
