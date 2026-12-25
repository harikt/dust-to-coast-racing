using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// Keyboard, gamepad and touch driving controls. Steer +1 is left.
/// Touch: the left part of the screen steers, the right part has brake and gas.
public static class DriveInput
{
    public struct State { public float steer, gas, brake; public bool any; }

    // Fractions of the screen, measured from the bottom left. Hud draws the same areas.
    public static readonly Rect Left = new(0, 0, .17f, .6f), Right = new(.17f, 0, .17f, .6f), Brake = new(.66f, 0, .17f, .6f), Gas = new(.83f, 0, .17f, .6f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() { if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable(); }

    public static State Read()
    {
        State s = default;
        foreach (var t in Touch.activeTouches)
        {
            var p = new Vector2(t.screenPosition.x / Screen.width, t.screenPosition.y / Screen.height);
            if (Left.Contains(p)) s.steer += 1;
            else if (Right.Contains(p)) s.steer -= 1;
            else if (Brake.Contains(p)) s.brake = 1;
            else if (Gas.Contains(p)) s.gas = 1;
        }
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) s.steer += 1;
            if (k.rightArrowKey.isPressed || k.dKey.isPressed) s.steer -= 1;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) s.gas = 1;
            if (k.downArrowKey.isPressed || k.sKey.isPressed || k.spaceKey.isPressed) s.brake = 1;
        }
        var g = Gamepad.current;
        if (g != null)
        {
            float x = g.leftStick.x.ReadValue();
            if (Mathf.Abs(x) > .08f) s.steer = -x;
            s.gas = Mathf.Max(s.gas, g.rightTrigger.ReadValue()); s.brake = Mathf.Max(s.brake, g.leftTrigger.ReadValue());
        }
        s.steer = Mathf.Clamp(s.steer, -1, 1);
        s.any = s.steer != 0 || s.gas > .1f || s.brake > .1f;
        return s;
    }
}
