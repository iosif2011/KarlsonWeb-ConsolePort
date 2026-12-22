using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

// ---------------------------------------------------------------------------
// ControllerSupport.cs  -  the ONLY controller script you need.
// Unity 2019.2.x, legacy Input Manager, Windows. Put it anywhere in Assets.
//
//  * Xbox and PlayStation pads (up to 4, even mixed) each use their own layout.
//  * The pad is translated into real keyboard/mouse events, so your other
//    scripts need no changes:
//        Square / X   (hold) -> key E          Triangle / Y (hold) -> key Q
//        R1 / RB (R2 on PS)  -> left mouse button (hold)
//        Right stick         -> mouse movement (camera)
//  * Left stick, Cross/A (jump + confirm), Circle/B (crouch + back) and
//    Options/Start (pause) go through the ControllerSupport.* API your game
//    already uses (Move, JumpHeld, CrouchDown ...), so they are NOT faked as keys.
//  * In the Unity editor the script creates the Input Manager axes it needs
//    (Pad1Axis1 ... Pad4Axis8) automatically. Menu: Tools > Controller > Create Input Axes.
//
// DELETE the old ControllerInputSetup.cs and ControllerKeyboardBridge.cs if you
// still have them; everything is in this file now.
//
// Still needed in the Input Manager: remove the joystick entries from the default
// Submit, Cancel, Horizontal and Vertical, or menus can double-fire.
// ---------------------------------------------------------------------------

public enum ControllerKind { None, Xbox, PlayStation, Generic }

// Platform integrations can supply this interface using their licensed SDK.
public interface IControllerSource
{
    bool Connected { get; }
    Vector2 Move { get; }           // +Y = stick up / forward
    bool ConfirmDown { get; }
    bool BackDown { get; }
    bool MenuDown { get; }
    bool JumpHeld { get; }
    bool CrouchHeld { get; }
    string DisplayName { get; }
    void SetVibration(float lowFrequency, float highFrequency, float duration);
}

// Extra gameplay inputs. Separate from IControllerSource so existing
// platform implementations keep compiling.
public interface IControllerActions
{
    bool InteractHeld { get; }
    bool DropHeld { get; }
    Vector2 Look { get; }        // right stick, +X right, +Y up (same sign as Mouse X / Mouse Y)
    bool InteractDown { get; }
    bool DropDown { get; }
    bool FireDown { get; }
    bool FireHeld { get; }
    bool FireUp { get; }
}

// Reads an Input Manager axis without throwing when it is not defined.
public static class SafeInput
{
    static readonly HashSet<string> missing = new HashSet<string>();

    public static bool TryAxis(string axis, out float value)
    {
        value = 0f;
        if (missing.Contains(axis)) return false;
        try { value = Input.GetAxisRaw(axis); return true; }
        catch (ArgumentException) { missing.Add(axis); return false; }
    }

    public static float Axis(string axis, bool warn)
    {
        float value;
        if (TryAxis(axis, out value)) return value;
        // No logging on purpose: projects that define their own "Debug" class break on it.
        return 0f;
    }
}

// XInput rumble. Works ONLY for XInput devices (Xbox pads, or a PlayStation pad
// presented as XInput by Steam Input / DS4Windows). A PlayStation pad read
// natively through HID has no rumble here; that needs a platform SDK or plugin.
internal static class XInputRumble
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential)]
    struct XInputVibration { public ushort left; public ushort right; }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputState
    {
        public uint packet;
        public ushort buttons;
        public byte leftTrigger;
        public byte rightTrigger;
        public short thumbLX, thumbLY, thumbRX, thumbRY;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    static extern uint GetState(uint userIndex, ref XInputState state);

    [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
    static extern uint SetState(uint userIndex, ref XInputVibration vibration);

    public static bool RightTriggerPressed(int userIndex)
    {
        if (broken) return false;
        try { var state = new XInputState(); return GetState((uint)userIndex, ref state) == 0 && state.rightTrigger > 30; }
        catch (DllNotFoundException) { broken = true; return false; }
        catch (EntryPointNotFoundException) { broken = true; return false; }
    }

    static bool broken;
    static int slot = -1;
    static float nextScan;

    public static bool Set(float low, float high)
    {
        if (broken) return false;
        try
        {
            if (slot < 0)
            {
                if (Time.realtimeSinceStartup < nextScan) return false;
                nextScan = Time.realtimeSinceStartup + 1f;
                for (int i = 0; i < 4; i++)
                {
                    var state = new XInputState();
                    if (GetState((uint)i, ref state) == 0) { slot = i; break; }
                }
                if (slot < 0) return false;
            }
            var vibration = new XInputVibration
            {
                left = (ushort)(Mathf.Clamp01(low) * 65535f),
                right = (ushort)(Mathf.Clamp01(high) * 65535f)
            };
            if (SetState((uint)slot, ref vibration) != 0) { slot = -1; return false; }
            return true;
        }
        catch (DllNotFoundException) { broken = true; return false; }
        catch (EntryPointNotFoundException) { broken = true; return false; }
    }
#else
    public static bool Set(float low, float high) { return false; }
    public static bool RightTriggerPressed(int userIndex) { return false; }
#endif
}

public sealed class LegacyControllerSource : IControllerSource, IControllerActions
{
    public const int MaxSlots = 4;

    // Fallback axes (all joysticks) used only if the per-slot axes do not exist.
    public const string MoveXAxis = "PadMoveX";
    public const string MoveYAxis = "PadMoveY";
    public const string LookXAxis = "PadLookX";
    public const string LookYAxis = "PadLookY";
    public const string LookXAxisPS = "PadLookPSX";
    public const string LookYAxisPS = "PadLookPSY";

    // Set true if you ticked "Invert" on the Y axes in the Input Manager.
    public static bool MoveYInvertedInInputManager = false;
    public static bool LookYInvertedInInputManager = false;
    // Flip if your D-pad up/down is reversed.
    public static bool DPadYUpIsPositive = true;

    // -1 = choose automatically from the controller name. Otherwise a raw
    // joystick button index to force for every pad.
    public static int ConfirmButtonOverride = -1;
    public static int BackButtonOverride = -1;
    public static int MenuButtonOverride = -1;

    // True if the last SetVibration call reached a real motor.
    public bool VibrationWorking { get; private set; }

    static readonly string[,] slotAxisNames = BuildNames();
    static string[,] BuildNames()
    {
        var n = new string[MaxSlots + 1, 11];
        for (int s = 1; s <= MaxSlots; s++)
            for (int a = 1; a <= 10; a++)
                n[s, a] = "Pad" + s + "Axis" + a;
        return n;
    }
    static bool SlotAxis(int slot, int axis, out float value)
    {
        if (slot < 1 || slot > MaxSlots || axis < 1 || axis > 10) { value = 0f; return false; }
        return SafeInput.TryAxis(slotAxisNames[slot, axis], out value);
    }

    readonly string[] names = new string[MaxSlots + 1];
    readonly ControllerKind[] kinds = new ControllerKind[MaxSlots + 1];
    int activeSlot;
    float nextRefresh;

    public static ControllerKind Classify(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return ControllerKind.None;
        string n = rawName.ToLowerInvariant();
        // Xbox first: "Xbox Wireless Controller" also contains "wireless controller".
        if (n.Contains("xbox") || n.Contains("x-box") || n.Contains("xinput")) return ControllerKind.Xbox;
        if (n.Contains("dualshock") || n.Contains("dualsense") || n.Contains("playstation") ||
            n.Contains("ps4") || n.Contains("ps5") || n.Contains("sony") || n.Contains("wireless controller"))
            return ControllerKind.PlayStation;
        return ControllerKind.Generic;
    }

    // Joystick number N (1-based) is entry N-1 of Input.GetJoystickNames().
    void Refresh()
    {
        if (Time.realtimeSinceStartup < nextRefresh) return;
        nextRefresh = Time.realtimeSinceStartup + 0.5f;
        string[] joys = Input.GetJoystickNames();
        for (int s = 1; s <= MaxSlots; s++)
        {
            string n = (s - 1 < joys.Length && joys[s - 1] != null) ? joys[s - 1] : "";
            names[s] = n;
            kinds[s] = Classify(n);
        }
        if (activeSlot < 1 || activeSlot > MaxSlots || kinds[activeSlot] == ControllerKind.None)
        {
            activeSlot = 0;
            for (int s = 1; s <= MaxSlots; s++)
                if (kinds[s] != ControllerKind.None) { activeSlot = s; break; }
        }
    }

    public ControllerKind Kind { get { Refresh(); return activeSlot > 0 ? kinds[activeSlot] : ControllerKind.None; } }
    public bool Connected { get { Refresh(); return activeSlot > 0; } }
    public string DisplayName { get { Refresh(); return activeSlot > 0 ? names[activeSlot] : ""; } }

    static KeyCode Pad(int slot, int button)
    {
        // Joystick1Button0 = 350, Joystick2Button0 = 370, ... (20 per joystick)
        return (KeyCode)((int)KeyCode.Joystick1Button0 + (slot - 1) * 20 + button);
    }

    enum Act { Confirm, Back, Menu, Interact, Drop, Fire, Fire2 }

    // Windows legacy joystick mapping:
    //   Xbox/XInput : A=0 B=1 X=2 Y=3 LB=4 RB=5 Back=6 Start=7 L3=8 R3=9 (triggers are AXES)
    //   DS4/DualSense (HID): Square=0 Cross=1 Circle=2 Triangle=3 L1=4 R1=5 L2=6 R2=7
    //                        Share/Create=8 Options=9 L3=10 R3=11 PS=12 Touchpad=13
    static int ButtonIndex(Act act, ControllerKind kind)
    {
        bool ps = kind == ControllerKind.PlayStation;
        switch (act)
        {
            case Act.Confirm: return ConfirmButtonOverride >= 0 ? ConfirmButtonOverride : (ps ? 1 : 0);
            case Act.Back: return BackButtonOverride >= 0 ? BackButtonOverride : (ps ? 2 : 1);
            case Act.Menu: return MenuButtonOverride >= 0 ? MenuButtonOverride : (ps ? 9 : 7);
            case Act.Interact: return ps ? 0 : 2;     // X / Square
            case Act.Drop: return 3;                  // Y / Triangle
            case Act.Fire: return 5;                  // RB / R1
            case Act.Fire2: return ps ? 7 : -1;       // R2 on PlayStation only
        }
        return -1;
    }

    // mode: 0 = pressed this frame, 1 = held, 2 = released this frame. True if ANY pad matches.
    bool AnyKey(Act act, int mode)
    {
        Refresh();
        for (int s = 1; s <= MaxSlots; s++)
        {
            if (kinds[s] == ControllerKind.None) continue;
            int b = ButtonIndex(act, kinds[s]);
            if (b < 0) continue;
            KeyCode key = Pad(s, b);
            bool hit = mode == 0 ? Input.GetKeyDown(key) : (mode == 1 ? Input.GetKey(key) : Input.GetKeyUp(key));
            if (hit) return true;
        }
        return false;
    }

    public bool ConfirmDown { get { return AnyKey(Act.Confirm, 0); } }
    public bool BackDown { get { return AnyKey(Act.Back, 0); } }
    public bool MenuDown { get { return AnyKey(Act.Menu, 0); } }
    public bool JumpHeld { get { return AnyKey(Act.Confirm, 1); } }
    public bool CrouchHeld { get { return AnyKey(Act.Back, 1); } }
    public bool InteractDown { get { return AnyKey(Act.Interact, 0); } }
    public bool DropDown { get { return AnyKey(Act.Drop, 0); } }
    public bool InteractHeld { get { return AnyKey(Act.Interact, 1); } }
    public bool DropHeld { get { return AnyKey(Act.Drop, 1); } }
    // Xbox right trigger is an AXIS, not a button. Xbox One / newer drivers: 10th axis (0..1).
    // Xbox 360 / older drivers: LT and RT share the 3rd axis (RT goes negative).
    readonly bool[] triggerNow = new bool[MaxSlots + 1];
    readonly bool[] triggerPrev = new bool[MaxSlots + 1];

    bool ReadXboxRightTrigger(int s)
    {
        if (XInputRumble.RightTriggerPressed(s - 1)) return true;
        float v;
        if (SlotAxis(s, 10, out v) && v > 0.5f) return true;
        if (SlotAxis(s, 9, out v) && v > 0.5f) return true;
        if (SlotAxis(s, 3, out v) && v < -0.5f) return true;
        return false;
    }

    void UpdateTriggers()
    {
        for (int s = 1; s <= MaxSlots; s++)
        {
            triggerPrev[s] = triggerNow[s];
            triggerNow[s] = kinds[s] == ControllerKind.Xbox && ReadXboxRightTrigger(s);
        }
    }

    // mode: 0 = pressed this frame, 1 = held, 2 = released this frame.
    bool AnyTrigger(int mode)
    {
        for (int s = 1; s <= MaxSlots; s++)
        {
            if (mode == 0 && triggerNow[s] && !triggerPrev[s]) return true;
            if (mode == 1 && triggerNow[s]) return true;
            if (mode == 2 && !triggerNow[s] && triggerPrev[s]) return true;
        }
        return false;
    }

    public bool FireDown { get { return AnyKey(Act.Fire, 0) || AnyKey(Act.Fire2, 0) || AnyTrigger(0); } }
    public bool FireHeld { get { return AnyKey(Act.Fire, 1) || AnyKey(Act.Fire2, 1) || AnyTrigger(1); } }
    public bool FireUp { get { return AnyKey(Act.Fire, 2) || AnyKey(Act.Fire2, 2) || AnyTrigger(2); } }

    // Left stick (+ D-pad when the stick is idle) of one pad. Up = +Y.
    bool SlotMove(int s, out Vector2 v)
    {
        v = Vector2.zero;
        float x = 0f, y = 0f;
        if (!SlotAxis(s, 1, out x)) return false;
        if (!SlotAxis(s, 2, out y)) return false;
        // Unity reports stick-UP as negative unless the axis is inverted in the Input Manager.
        if (!MoveYInvertedInInputManager) y = -y;

        // D-pad hat axes: Xbox 6th/7th, DS4/DualSense 7th/8th. The D-pad wins over the stick.
        int ax = kinds[s] == ControllerKind.PlayStation ? 7 : 6;
        float dx = 0f, dy = 0f;
        if (SlotAxis(s, ax, out dx) && SlotAxis(s, ax + 1, out dy) &&
            (Mathf.Abs(dx) > 0.5f || Mathf.Abs(dy) > 0.5f))
        {
            if (!DPadYUpIsPositive) dy = -dy;
            x = Mathf.Abs(dx) > 0.5f ? Mathf.Sign(dx) : 0f;
            y = Mathf.Abs(dy) > 0.5f ? Mathf.Sign(dy) : 0f;
        }
        v = new Vector2(x, y);
        return true;
    }

    // Right stick of one pad. Xbox 4th/5th axis, DS4/DualSense 3rd/6th axis. Up = +Y.
    bool SlotLook(int s, out Vector2 v)
    {
        v = Vector2.zero;
        bool ps = kinds[s] == ControllerKind.PlayStation;
        float x = 0f, y = 0f;
        if (!SlotAxis(s, ps ? 3 : 4, out x)) return false;
        if (!SlotAxis(s, ps ? 6 : 5, out y)) return false;
        if (!LookYInvertedInInputManager) y = -y;
        v = new Vector2(x, y);
        return true;
    }

    public Vector2 Move
    {
        get
        {
            Refresh();
            Vector2 best = Vector2.zero;
            bool any = false;
            for (int s = 1; s <= MaxSlots; s++)
            {
                if (kinds[s] == ControllerKind.None) continue;
                Vector2 v;
                if (!SlotMove(s, out v)) continue;
                any = true;
                if (v.sqrMagnitude > best.sqrMagnitude) best = v;
            }
            if (any || activeSlot == 0) return best;
            // Fallback: shared "all joysticks" axes.
            float fx = SafeInput.Axis(MoveXAxis, true);
            float fy = SafeInput.Axis(MoveYAxis, true);
            if (!MoveYInvertedInInputManager) fy = -fy;
            return new Vector2(fx, fy);
        }
    }

    public Vector2 Look
    {
        get
        {
            Refresh();
            Vector2 best = Vector2.zero;
            bool any = false;
            for (int s = 1; s <= MaxSlots; s++)
            {
                if (kinds[s] == ControllerKind.None) continue;
                Vector2 v;
                if (!SlotLook(s, out v)) continue;
                any = true;
                if (v.sqrMagnitude > best.sqrMagnitude) best = v;
            }
            if (any || activeSlot == 0) return best;
            bool ps = kinds[activeSlot] == ControllerKind.PlayStation;
            float fx = SafeInput.Axis(ps ? LookXAxisPS : LookXAxis, true);
            float fy = SafeInput.Axis(ps ? LookYAxisPS : LookYAxis, true);
            if (!LookYInvertedInInputManager) fy = -fy;
            return new Vector2(fx, fy);
        }
    }

    // Called once per frame by ControllerSupport: the pad that was last
    // pushed or pressed becomes the "active" one (used for on-screen hints).
    public void Tick()
    {
        Refresh();
        UpdateTriggers();
        for (int s = 1; s <= MaxSlots; s++)
        {
            if (kinds[s] == ControllerKind.None) continue;
            bool active = false;
            Vector2 m;
            if (SlotMove(s, out m) && m.sqrMagnitude > 0.25f) active = true;
            for (int b = 0; b < 16 && !active; b++)
                if (Input.GetKeyDown(Pad(s, b))) active = true;
            if (active) activeSlot = s;
        }
    }

    public void SetVibration(float lowFrequency, float highFrequency, float duration)
    {
        VibrationWorking = false;
    }
}

[DefaultExecutionOrder(-1000)]
public sealed class ControllerSupport : MonoBehaviour
{
    public static IControllerSource Source = new LegacyControllerSource();
    public static float DeadZone = 0.2f;
    public static bool JumpHeld { get; private set; }
    public static bool CrouchHeld { get; private set; }
    public static bool CrouchDown { get; private set; }
    public static bool CrouchUp { get; private set; }
    public static bool ControllerActive { get; private set; }
    public static ControllerKind Kind { get; private set; }
    public static string ControllerName { get; private set; }

    // True only if the most recent rumble command reached a motor.
    public static bool VibrationWorking
    {
        get
        {
            var legacy = Source as LegacyControllerSource;
            return legacy != null && legacy.VibrationWorking;
        }
    }

    public static bool VibrationEnabled
    {
        get { return PlayerPrefs.GetInt("ControllerVibration", 1) != 0; }
        set { PlayerPrefs.SetInt("ControllerVibration", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static void Vibrate(float low, float high, float duration)
    {
        if (instance == null || !VibrationEnabled || Source == null || !Source.Connected) return;
        instance.rumbleLow = low;
        instance.rumbleHigh = high;
        instance.rumbleUntil = Time.unscaledTime + duration;
    }

    public static Vector2 Move
    {
        get
        {
            if (Source == null) return Vector2.zero;
            Vector2 value = Source.Move;
            return value.magnitude < DeadZone ? Vector2.zero : Vector2.ClampMagnitude(value, 1f);
        }
    }

    // ---- Gameplay inputs (all safe when no pad is present) ----
    public static float LookDeadZone = 0.15f;
    public static float LookSensitivity
    {
        get { return PlayerPrefs.GetFloat("ControllerLookSensitivity", 1f); }
        set { PlayerPrefs.SetFloat("ControllerLookSensitivity", Mathf.Clamp(value, 0.1f, 5f)); PlayerPrefs.Save(); }
    }

    static IControllerActions Actions { get { return Source as IControllerActions; } }

    // Right stick, -1..1.
    public static Vector2 Look
    {
        get
        {
            var a = Actions;
            if (a == null) return Vector2.zero;
            Vector2 v = a.Look;
            return v.magnitude < LookDeadZone ? Vector2.zero : Vector2.ClampMagnitude(v * LookSensitivity, 1f);
        }
    }
    public static bool InteractDown { get { var a = Actions; return a != null && a.InteractDown; } }
    public static bool DropDown { get { var a = Actions; return a != null && a.DropDown; } }
    public static bool InteractHeld { get { var a = Actions; return a != null && a.InteractHeld; } }
    public static bool DropHeld { get { var a = Actions; return a != null && a.DropHeld; } }
    public static bool FireDown { get { var a = Actions; return a != null && a.FireDown; } }
    public static bool FireHeld { get { var a = Actions; return a != null && a.FireHeld; } }
    public static bool FireUp { get { var a = Actions; return a != null && a.FireUp; } }

    // True in the main menu, pause menu, death screen and end screen.
    public static bool InMenuNow { get { return InMenu(PlayerMovement.Instance); } }

    // Set while the pad is sending fake key/mouse events, so they are not
    // mistaken for the player switching back to keyboard and mouse.
    public static float IgnoreKeyboardUntil;

    public static void ExplosionFeedback() { Vibrate(0.8f, 0.95f, 0.22f); }
    public static void SpeedFeedback(float speed) { if (speed > 18f) Vibrate(0.12f, 0.22f, 0.1f); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var host = new GameObject("Controller support");
        DontDestroyOnLoad(host);
        host.AddComponent<ControllerSupport>();
    }

    // Keyboard and mouse KeyCodes only (everything below JoystickButton0).
    // Input.anyKeyDown also fires for pad buttons, so it can't be used alone.
    static readonly KeyCode[] keyboardMouseKeys = Enum.GetValues(typeof(KeyCode))
        .Cast<KeyCode>()
        .Where(k => k != KeyCode.None && (int)k < (int)KeyCode.JoystickButton0)
        .Distinct()
        .ToArray();

    static ControllerSupport instance;

    Selectable hovered;
    float nextRepeat;
    Vector2 lastDirection;
    float nextConnectionCheck;
    bool connected;
    bool controllerActive;
    bool preview;
    Slider lockedSlider;   // set by A, cleared by B
    float sliderHoldTime;
    float sliderStepBuffer;
    EventSystem blockedEvents;

    // Slider speed, as a fraction of the whole bar per second.
    public static float SliderStartSpeed = 0.03f;
    public static float SliderMaxSpeed = 0.6f;
    public static float SliderRampSeconds = 2.5f;
    GUIStyle hintStyle;
    float rumbleUntil;
    float rumbleLow, rumbleHigh;
    bool rumbling;
    Vector3 lastMouse;
    string lastName = "";

    void Awake()
    {
        instance = this;
        lastMouse = Input.mousePosition;
    }

    void OnEnable() { SceneManager.sceneLoaded += SceneLoaded; }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        StopRumble();
        BridgeReleaseAll();
        BlockUnityNavigation(false);
    }

    void OnDestroy() { if (instance == this) instance = null; BridgeReleaseAll(); }
    void OnApplicationQuit() { StopRumble(); BridgeReleaseAll(); }
    void OnApplicationFocus(bool focus) { if (!focus) { StopRumble(); BridgeReleaseAll(); } }

    void StopRumble()
    {
        rumbleUntil = 0f;
        if (rumbling && Source != null) Source.SetVibration(0f, 0f, 0f);
        rumbling = false;
    }

    void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hovered = null;
        lockedSlider = null;
        lastDirection = Vector2.zero;
        nextRepeat = 0f;
        StopRumble();
    }

    // ---------------- Pad -> keyboard/mouse translation (Windows only) ----------------
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public static bool TranslateToKeyboardMouse = true;
    // Camera speed at full right-stick push, in mouse pixels per second.
    public static float LookPixelsPerSecond = 900f;
    // If false, the mouse is moved even when the cursor is not locked.
    public static bool RequireCursorLock = true;
    // Windows virtual-key codes: E = 0x45, Q = 0x51.
    public static byte InteractVirtualKey = 0x45;
    public static byte DropVirtualKey = 0x51;

    [DllImport("user32.dll")]
    static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")]
    static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint code, uint mapType);

    const uint KeyUpFlag = 0x0002;
    const uint MouseMoveFlag = 0x0001;
    const uint LeftDownFlag = 0x0002;
    const uint LeftUpFlag = 0x0004;

    bool bridgeInteract, bridgeDrop, bridgeFire, bridgeBroken;
    float remX, remY;

    void BridgeKey(byte vk, bool down)
    {
        keybd_event(vk, (byte)MapVirtualKey(vk, 0), down ? 0u : KeyUpFlag, UIntPtr.Zero);
        IgnoreKeyboardUntil = Time.unscaledTime + 0.2f;
    }

    void BridgeMouse(bool down)
    {
        mouse_event(down ? LeftDownFlag : LeftUpFlag, 0, 0, 0, UIntPtr.Zero);
        IgnoreKeyboardUntil = Time.unscaledTime + 0.2f;
    }

    void BridgeReleaseAll()
    {
        if (bridgeBroken) return;
        try
        {
            if (bridgeInteract) { BridgeKey(InteractVirtualKey, false); bridgeInteract = false; }
            if (bridgeDrop) { BridgeKey(DropVirtualKey, false); bridgeDrop = false; }
            if (bridgeFire) { BridgeMouse(false); bridgeFire = false; }
        }
        catch (DllNotFoundException) { bridgeBroken = true; }
        catch (EntryPointNotFoundException) { bridgeBroken = true; }
    }

    void RunBridge(bool menu)
    {
        if (bridgeBroken) return;
        try
        {
            bool allow = TranslateToKeyboardMouse && Application.isFocused && !menu;

            bool wantInteract = allow && InteractHeld;
            bool wantDrop = allow && DropHeld;
            bool wantFire = allow && FireHeld;

            if (wantInteract != bridgeInteract) { BridgeKey(InteractVirtualKey, wantInteract); bridgeInteract = wantInteract; }
            if (wantDrop != bridgeDrop) { BridgeKey(DropVirtualKey, wantDrop); bridgeDrop = wantDrop; }
            if (wantFire != bridgeFire) { BridgeMouse(wantFire); bridgeFire = wantFire; }

            if (allow && (!RequireCursorLock || Cursor.lockState == CursorLockMode.Locked))
            {
                Vector2 look = Look;
                if (look.sqrMagnitude > 0f)
                {
                    // Stick-up is +Y, but mouse-down is +Y on screen, so flip.
                    remX += look.x * LookPixelsPerSecond * Time.unscaledDeltaTime;
                    remY += -look.y * LookPixelsPerSecond * Time.unscaledDeltaTime;
                    int dx = (int)remX;
                    int dy = (int)remY;
                    remX -= dx;
                    remY -= dy;
                    if (dx != 0 || dy != 0)
                    {
                        mouse_event(MouseMoveFlag, dx, dy, 0, UIntPtr.Zero);
                        IgnoreKeyboardUntil = Time.unscaledTime + 0.2f;
                    }
                }
                else { remX = 0f; remY = 0f; }
            }
        }
        catch (DllNotFoundException) { bridgeBroken = true; }
        catch (EntryPointNotFoundException) { bridgeBroken = true; }
    }
#else
    void BridgeReleaseAll() { }
    void RunBridge(bool menu) { }
#endif

    bool KeyboardOrMouseUsed()
    {
        if (Time.unscaledTime < IgnoreKeyboardUntil)
        {
            lastMouse = Input.mousePosition;
            return false;
        }
        bool used = false;
        if (Input.anyKeyDown)
        {
            for (int i = 0; i < keyboardMouseKeys.Length; i++)
            {
                if (Input.GetKeyDown(keyboardMouseKeys[i])) { used = true; break; }
            }
        }
        Vector3 mouse = Input.mousePosition;
        if ((mouse - lastMouse).sqrMagnitude > 4f) used = true;
        lastMouse = mouse;
        float mx, my;
        SafeInput.TryAxis("Mouse X", out mx);
        SafeInput.TryAxis("Mouse Y", out my);
        if (Mathf.Abs(mx) > 0.01f || Mathf.Abs(my) > 0.01f) used = true;
        return used;
    }

    static bool InMenu(PlayerMovement player)
    {
        return SceneManager.GetActiveScene().name == "MainMenu" ||
            (player != null && (player.paused || player.IsDead() || (Game.Instance != null && Game.Instance.done)));
    }

    void Update()
    {
        var legacy = Source as LegacyControllerSource;
        if (legacy != null) legacy.Tick();

        if (Time.unscaledTime >= nextConnectionCheck)
        {
            connected = Source != null && Source.Connected;
            nextConnectionCheck = Time.unscaledTime + 1f;
        }
        string name = (Source != null && connected) ? Source.DisplayName : "";
        if (name != lastName)
        {
            lastName = name;
            ControllerName = name;
            Kind = LegacyControllerSource.Classify(name);
        }

        // Which device did the player touch last?
        if (KeyboardOrMouseUsed()) controllerActive = false;
        bool controllerInput = Source != null && Source.Connected &&
            (Move.sqrMagnitude > 0f || Source.ConfirmDown || Source.BackDown || Source.MenuDown ||
             Source.JumpHeld || Source.CrouchHeld ||
             (Actions != null && (Actions.FireDown || Actions.FireHeld || Actions.InteractDown ||
                                  Actions.InteractHeld || Actions.DropDown || Actions.DropHeld)));
        if (controllerInput) controllerActive = true;
        ControllerActive = controllerActive;

        JumpHeld = Source != null && Source.JumpHeld;
        bool crouch = Source != null && Source.CrouchHeld;
        CrouchDown = crouch && !CrouchHeld;
        CrouchUp = !crouch && CrouchHeld;
        CrouchHeld = crouch;

        if (Input.GetKeyDown(KeyCode.F8)) preview = !preview;

        rumbling = false;

        var player = PlayerMovement.Instance;
        if (Source != null && Source.MenuDown && player != null && !player.IsDead()
            && Game.Instance != null && !Game.Instance.done)
            player.ToggleControllerPause();

        bool menu = InMenu(player);
        if (!menu) lockedSlider = null;
        RunBridge(menu);
        BlockUnityNavigation(menu && controllerActive);
        if (!menu || EventSystem.current == null || Source == null || !controllerActive) return;

        Vector2 direction = Move;
        if (direction.sqrMagnitude > 0.25f)
        {
            direction = Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
                ? new Vector2(Mathf.Sign(direction.x), 0f)
                : new Vector2(0f, Mathf.Sign(direction.y));
        }
        else direction = Vector2.zero;

        var focused = EventSystem.current.currentSelectedGameObject;
        var focusedSlider = focused != null ? focused.GetComponent<Slider>() : null;

        // The lock only lasts while that same slider stays selected.
        if (lockedSlider != focusedSlider) lockedSlider = null;

        if (lockedSlider != null && direction.x != 0f)
        {
            if (direction != lastDirection) { sliderHoldTime = 0f; sliderStepBuffer = 0f; }
            AdjustSlider(focusedSlider, direction.x);
        }
        else
        {
            sliderHoldTime = 0f;
            sliderStepBuffer = 0f;
            // While locked, the selection cannot move.
            if (lockedSlider == null && direction != Vector2.zero && (direction != lastDirection || Time.unscaledTime >= nextRepeat))
            {
                Navigate(direction);
                nextRepeat = Time.unscaledTime + (direction == lastDirection ? 0.13f : 0.35f);
            }
        }
        lastDirection = direction;

        if (Source.ConfirmDown)
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null) SelectFirst();
            else if (selected.GetComponent<Slider>() != null) lockedSlider = selected.GetComponent<Slider>();
            else
            {
                var previousCanvas = selected.GetComponentInParent<Canvas>();
                ExecuteEvents.Execute(selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                var pageSelection = Selectable.allSelectablesArray.FirstOrDefault(s => s != null &&
                    s.IsActive() && s.IsInteractable() &&
                    !string.Equals(s.name, "Back", StringComparison.OrdinalIgnoreCase) &&
                    s.GetComponentInParent<Canvas>() != previousCanvas);
                if (pageSelection != null) SetSelection(pageSelection);
            }
        }
        if (Source.BackDown)
        {
            // First B press only releases the slider; it stays selected.
            if (lockedSlider != null)
            {
                lockedSlider = null;
                return;
            }
            // Close every currently active page. Some menu panels can overlap,
            // so invoking only the first Back button leaves the other page up.
            var backs = Selectable.allSelectablesArray.Where(s =>
                s != null && s.IsActive() && s.IsInteractable() &&
                string.Equals(s.name, "Back", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (var backButton in backs)
                ExecuteEvents.Execute(backButton.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        }
    }

    void SelectFirst()
    {
        var available = Selectable.allSelectablesArray.Where(s => s != null && s.IsActive() && s.IsInteractable()).ToArray();
        var first = available.FirstOrDefault(s => string.Equals(s.name, "Play", StringComparison.OrdinalIgnoreCase))
            ?? available.FirstOrDefault();
        SetSelection(first);
    }

    void SetSelection(Selectable selection)
    {
        if (selection == null || EventSystem.current == null) return;
        var data = new PointerEventData(EventSystem.current);
        if (hovered != null && hovered != selection)
            ExecuteEvents.Execute(hovered.gameObject, data, ExecuteEvents.pointerExitHandler);
        EventSystem.current.SetSelectedGameObject(selection.gameObject);
        if (hovered != selection)
            ExecuteEvents.Execute(selection.gameObject, data, ExecuteEvents.pointerEnterHandler);
        hovered = selection;
    }

    void BlockUnityNavigation(bool block)
    {
        var events = block ? EventSystem.current : null;
        if (blockedEvents == events) return;
        if (blockedEvents != null) blockedEvents.sendNavigationEvents = true;
        if (events != null) events.sendNavigationEvents = false;
        blockedEvents = events;
    }

    static Vector2 ScreenCenter(Selectable item)
    {
        var rect = item.transform as RectTransform;
        if (rect == null) return item.transform.position;
        var canvas = item.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
    }

    // Up/down only goes to things above/below. Left/right only goes along the same row.
    void Navigate(Vector2 direction)
    {
        var selected = EventSystem.current.currentSelectedGameObject;
        var current = selected != null ? selected.GetComponent<Selectable>() : null;
        if (current == null || !current.IsActive() || !current.IsInteractable()) { SelectFirst(); return; }

        Vector2 from = ScreenCenter(current);
        bool vertical = direction.y != 0f;
        Selectable best = null;
        float bestScore = float.MaxValue;
        foreach (var item in Selectable.allSelectablesArray)
        {
            if (item == null || item == current || !item.IsActive() || !item.IsInteractable()) continue;
            Vector2 offset = ScreenCenter(item) - from;
            float ahead = Vector2.Dot(offset, direction);
            float side = Mathf.Abs(vertical ? offset.x : offset.y);
            if (ahead < 5f) continue;
            if (!vertical && side > ahead * 0.5f) continue;
            // Closest row first for up/down, closest neighbour for left/right.
            float score = ahead + side * 0.25f;
            if (score < bestScore) { bestScore = score; best = item; }
        }
        if (best != null) SetSelection(best);
    }

    void AdjustSlider(Slider slider, float direction)
    {
        sliderHoldTime += Time.unscaledDeltaTime;
        float ramp = Mathf.Clamp01(sliderHoldTime / SliderRampSeconds);
        float speed = Mathf.Lerp(SliderStartSpeed, SliderMaxSpeed, ramp * ramp);
        float step = (slider.maxValue - slider.minValue) * speed * Time.unscaledDeltaTime;
        if (slider.wholeNumbers)
        {
            // Save up tiny steps until they make a whole number.
            sliderStepBuffer += step;
            step = Mathf.Floor(sliderStepBuffer);
            sliderStepBuffer -= step;
        }
        slider.value += direction * step;
    }

    void OnGUI()
    {
        var player = PlayerMovement.Instance;
        if (connected && controllerActive && InMenu(player)) DrawSelectionOutline();
        if ((!connected || !controllerActive) && !preview) return;

        string device = string.IsNullOrEmpty(ControllerName) ? "CONTROLLER" : ControllerName;
        var style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleRight;
        style.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 85f), 11, 16);
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(Screen.width - 250f, Screen.height - 56f, 230f, 24f), device, style);
    }
    void DrawSelectionOutline()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null) return;
        var rect = EventSystem.current.currentSelectedGameObject.GetComponent<RectTransform>();
        if (rect == null) return;
        var corners = new Vector3[4]; rect.GetWorldCorners(corners);
        var canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        Vector2 c = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        Rect r = Rect.MinMaxRect(a.x - 5, Screen.height - c.y - 5, c.x + 5, Screen.height - a.y + 5);
        Color old = GUI.color; GUI.color = lockedSlider != null ? new Color(1f, 0.8f, 0.1f, 1f) : new Color(0.16f, 0.74f, 0.96f, 0.95f);
        GUI.Box(new Rect(r.x, r.y, r.width, 2), GUIContent.none);
        GUI.Box(new Rect(r.x, r.yMax - 2, r.width, 2), GUIContent.none);
        GUI.Box(new Rect(r.x, r.y, 2, r.height), GUIContent.none);
        GUI.Box(new Rect(r.xMax - 2, r.y, 2, r.height), GUIContent.none); GUI.color = old;
    }
}

#if UNITY_EDITOR
// Creates the Input Manager axes this script reads (Pad1Axis1 ... Pad4Axis8),
// automatically when Unity loads, and on demand via Tools > Controller > Create Input Axes.
// Existing axes with the same name are left alone. Editor only; not part of the game build.
[UnityEditor.InitializeOnLoad]
public static class ControllerSupportEditorSetup
{
    const int Slots = 4;
    const int AxesPerSlot = 10;

    static ControllerSupportEditorSetup()
    {
        UnityEditor.EditorApplication.delayCall += AutoCreate;
    }

    static void AutoCreate()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
        Create(false);
    }

    [UnityEditor.MenuItem("Tools/Controller/Create Input Axes")]
    static void MenuCreate() { Create(true); }

    static void Create(bool showDialog)
    {
        UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
        if (assets == null || assets.Length == 0)
        {
            if (showDialog) UnityEditor.EditorUtility.DisplayDialog("Controller axes", "Could not load ProjectSettings/InputManager.asset", "OK");
            return;
        }
        var manager = new UnityEditor.SerializedObject(assets[0]);
        UnityEditor.SerializedProperty axes = manager.FindProperty("m_Axes");
        int added = 0;
        for (int slot = 1; slot <= Slots; slot++)
        {
            for (int axis = 1; axis <= AxesPerSlot; axis++)
            {
                string name = "Pad" + slot + "Axis" + axis;
                if (Exists(axes, name)) continue;
                Add(axes, name, axis, slot);
                added++;
            }
        }
        if (added > 0)
        {
            manager.ApplyModifiedProperties();
            UnityEditor.AssetDatabase.SaveAssets();
        }
        if (showDialog)
            UnityEditor.EditorUtility.DisplayDialog("Controller axes", "Added " + added + " axes (" + (Slots * AxesPerSlot - added) + " already existed).", "OK");
    }

    static bool Exists(UnityEditor.SerializedProperty axes, string name)
    {
        for (int i = 0; i < axes.arraySize; i++)
        {
            if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == name)
                return true;
        }
        return false;
    }

    static void Add(UnityEditor.SerializedProperty axes, string name, int joystickAxis, int joyNum)
    {
        axes.arraySize++;
        UnityEditor.SerializedProperty a = axes.GetArrayElementAtIndex(axes.arraySize - 1);
        a.FindPropertyRelative("m_Name").stringValue = name;
        a.FindPropertyRelative("descriptiveName").stringValue = "";
        a.FindPropertyRelative("descriptiveNegativeName").stringValue = "";
        a.FindPropertyRelative("negativeButton").stringValue = "";
        a.FindPropertyRelative("positiveButton").stringValue = "";
        a.FindPropertyRelative("altNegativeButton").stringValue = "";
        a.FindPropertyRelative("altPositiveButton").stringValue = "";
        a.FindPropertyRelative("gravity").floatValue = 0f;
        a.FindPropertyRelative("dead").floatValue = 0.19f;
        a.FindPropertyRelative("sensitivity").floatValue = 1f;
        a.FindPropertyRelative("snap").boolValue = false;
        a.FindPropertyRelative("invert").boolValue = false;
        a.FindPropertyRelative("type").intValue = 2;                  // Joystick Axis
        a.FindPropertyRelative("axis").intValue = joystickAxis - 1;   // 0 = X axis, 1 = Y axis, 2 = 3rd axis ...
        a.FindPropertyRelative("joyNum").intValue = joyNum;           // 1..4 = that joystick only
    }
}
#endif



