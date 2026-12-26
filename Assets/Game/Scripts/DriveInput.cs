using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// Keyboard, gamepad and touch driving controls. Steer +1 is left.
/// Touch, two ways: buttons (the left part of the screen steers, the right part has brake and gas), or
/// tilt (the phone is turned like a steering wheel; the left half of the screen is the brake, the right half the gas).
public static class DriveInput
{
    /// tilt: steer comes from turning the phone, so it is gradual already. any: a control is pressed; tilt does not count.
    public struct State { public float steer, gas, brake; public bool any, tilt; }

    // Fractions of the screen, measured from the bottom left. Hud draws the same areas.
    public static readonly Rect Left = new(0, 0, .17f, .6f), Right = new(.17f, 0, .17f, .6f), Brake = new(.66f, 0, .17f, .6f), Gas = new(.83f, 0, .17f, .6f);
    const float PedalTop = .86f; // with tilt, the pedals reach up to the buttons at the top

    // ---- tilt
    public static readonly string[] SteeringNames = { "Buttons", "Tilt" };
    const float Dead = 1.5f, MaxCentre = 20; // degrees: still part in the middle, and how crooked "straight ahead" may be
    /// Adjusted in the menu, remembered. Full: degrees of turn for full steering. Middle, Fast: 0-6, how calm the steering is near the middle and at high speed.
    public static int Full { get => full; set => PlayerPrefs.SetInt("tiltFull", full = Mathf.Clamp(value, 11, 45)); }
    public static int Middle { get => middle; set => PlayerPrefs.SetInt("tiltMiddle", middle = Mathf.Clamp(value, 0, 6)); }
    public static int Fast { get => fast; set => PlayerPrefs.SetInt("tiltFast", fast = Mathf.Clamp(value, 0, 6)); }
    static int full, middle, fast;
    public static void Normal() { Full = 17; Middle = 2; Fast = 0; }
    /// Part of the steering that is left at a speed in m/s.
    public static float AtSpeed(float speed) => 1 - .1f * fast * Mathf.InverseLerp(15, 45, speed);
    static int steering, frame = -1; static float angle, centre, reach; static bool fresh = true, held;

    /// Index in SteeringNames. Remembered.
    public static int Steering { get => steering; set { steering = Mathf.Clamp(value, 0, SteeringNames.Length - 1); PlayerPrefs.SetInt("steering", steering); fresh = true; if (steering == 0 && Sensor is { enabled: true } s) InputSystem.DisableDevice(s); } }
    static Sensor Sensor => GravitySensor.current != null ? GravitySensor.current : Accelerometer.current;
    /// Without a motion sensor the buttons stay.
    public static bool Tilting => steering > 0 && Sensor != null;
    /// Degrees the phone is turned from straight ahead, + is left.
    public static float Turned { get { Sense(); return angle - centre; } }

    // Angle of the phone's long edge against the horizon. Works upright and lying back.
    static void Sense()
    {
        if (frame == Time.frameCount || !Tilting) return;
        frame = Time.frameCount;
        var s = Sensor; if (!s.enabled) { InputSystem.EnableDevice(s); s.samplingFrequency = 60; fresh = true; return; }
        bool gravity = s is GravitySensor; var g = gravity ? ((GravitySensor)s).gravity.ReadValue() : ((Accelerometer)s).acceleration.ReadValue();
        if (g.sqrMagnitude < .01f) return; // nothing measured yet
        float now = -Mathf.Asin(Mathf.Clamp(g.normalized.x, -1, 1)) * Mathf.Rad2Deg;
        angle = fresh ? now : Mathf.Lerp(angle, now, 1 - Mathf.Exp(-Time.deltaTime / (gravity ? .04f : .1f))); // the accelerometer also feels shaking
        fresh = false;
        // Turned further than needed: remember how far, so that turning back takes steering off at once and not only below Full.
        float t = angle - centre, size = Mathf.Abs(t);
        if (size < Dead || t * reach < 0) reach = 0;
        else if (size > Mathf.Abs(reach)) reach = t;
        else reach = Mathf.Sign(t) * Mathf.MoveTowards(Mathf.Abs(reach), size, 10 * Time.deltaTime);
    }

    /// The way the phone is held now is straight ahead. With dt it moves there gradually (during the countdown).
    public static void Centre(float dt = 1)
    {
        Sense(); centre = Mathf.Lerp(centre, Mathf.Clamp(angle, -MaxCentre, MaxCentre), dt >= 1 ? 1 : 1 - Mathf.Exp(-dt / .25f));
    }

    /// Turn in degrees to steering, -1 to 1: nothing in the middle, finer near it.
    public static float Steer(float turned, float reach = 0) => Mathf.Sign(turned) * Mathf.Pow(Mathf.InverseLerp(Dead, Mathf.Max(Full, Mathf.Abs(reach)), Mathf.Abs(turned)), 1 + .15f * middle);

    /// While driving with tilt the picture must not flip to the other landscape direction.
    public static void Hold(bool driving)
    {
        bool want = driving && Tilting; if (want == held) return;
        held = want; Screen.orientation = want ? Screen.orientation : ScreenOrientation.AutoRotation;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        steering = Mathf.Clamp(PlayerPrefs.GetInt("steering", 0), 0, SteeringNames.Length - 1); Full = PlayerPrefs.GetInt("tiltFull", 17); Middle = PlayerPrefs.GetInt("tiltMiddle", 2); Fast = PlayerPrefs.GetInt("tiltFast", 0); frame = -1; angle = centre = reach = 0; fresh = true; held = false;
    }

    public static State Read()
    {
        State s = default; bool tilt = Tilting;
        foreach (var t in Touch.activeTouches)
        {
            // With tilt a thumb keeps the pedal it was put down on, even if it slides over the middle.
            var at = tilt ? t.startScreenPosition : t.screenPosition; var p = new Vector2(at.x / Screen.width, at.y / Screen.height);
            if (tilt) { if (p.y < PedalTop) { if (p.x < .5f) s.brake = 1; else s.gas = 1; } continue; }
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
        if (tilt && s.steer == 0) { s.steer = Steer(Turned, reach); s.tilt = true; }
        return s;
    }
}
