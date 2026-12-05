using UnityEngine;
using UnityEngine.InputSystem;
using WeirdWar.Screen;

namespace WeirdWar.Unity
{
    /// <summary>Reads the keys and mouse through the Input System (TEC-020). What they do is OfficerControls'.</summary>
    public static class OfficerInputReader
    {
        public static OfficerInput Read(Keyboard keys, Mouse mouse, Vector2 view)
        {
            var input = new OfficerInput();
            if (keys != null)
            {
                input.Forward = keys.wKey.isPressed;
                input.Back = keys.sKey.isPressed;
                input.Left = keys.aKey.isPressed;
                input.Right = keys.dKey.isPressed;
                input.Sprint = keys.leftShiftKey.isPressed;
                input.Free = keys.escapeKey.wasPressedThisFrame;
                input.SwitchView = keys.tabKey.wasPressedThisFrame;
                input.StopOrder = keys.xKey.wasPressedThisFrame;
                input.ClearOrder = keys.cKey.wasPressedThisFrame;
                input.FallBackOrder = keys.fKey.wasPressedThisFrame;
                input.TargetGroundOrder = keys.gKey.wasPressedThisFrame;
                input.ProtectOrder = keys.pKey.wasPressedThisFrame;
                input.ToggleTime = keys.spaceKey.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                input.LookX = mouse.delta.ReadValue().x;
                input.Click = mouse.leftButton.wasPressedThisFrame;
                input.Deselect = mouse.rightButton.wasPressedThisFrame;
                var at = mouse.position.ReadValue();
                input.PointerX = at.x / view.x;
                input.PointerY = at.y / view.y;
            }
            return input;
        }
    }
}
