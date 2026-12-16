#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using MOZA;
#endif
using ThrustmasterT16000M;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedForFish
{
    [DefaultExecutionOrder(-100)]
    public class GameInput : MonoBehaviour
    {
        public static GameInput I { get; private set; }

        [Tooltip("Wheel angle (degrees) that gives full rudder.")]
        public float steeringLockDeg = 270f;
        [Tooltip("Invert stick pull.")]
        public bool invertPull;
        [Tooltip("Stick travel (0..1) needed for a strike.")]
        public float strikeDelta = 0.55f;
        public float strikeWindow = 0.25f;

        public float Steering { get; private set; }
        public float WheelAngle { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Pedal { get; private set; }
        public Vector2 Stick { get; private set; }
        public float Pull => Mathf.Max(0f, invertPull ? Stick.y : -Stick.y);
        public bool RightPaddleDown { get; private set; }
        public bool LeftPaddleDown { get; private set; }
        public bool ConfirmDown { get; private set; }
        public bool StrikeDown { get; private set; }
        public bool TriggerDown { get; private set; }

        public bool MenuDown { get; private set; }
        public bool RecenterDown { get; private set; }
        public bool RadioDown { get; private set; }
        public bool NavUp { get; private set; }
        public bool NavDown { get; private set; }
        public bool NavLeft { get; private set; }
        public bool NavRight { get; private set; }
        public bool SelectDown { get; private set; }
        public bool BackDown { get; private set; }

        public static bool Blocked;
        Vector2 navPrev; T16000MHatPrev hatPrev;
        enum T16000MHatPrev { None, Up, Down, Left, Right }

        public static bool OverrideActive;
        public static float OSteer, OThrottle, OBrake, OPedal;
        public static Vector2 OStick;
        public static bool ORight, OLeft, OStrike;

        InputAction leftStick, rightStick, rightTrigger, leftTrigger, btnB, btnY, btnRightStick, btnMenu, btnLeftStick;
        readonly float[] pullHist = new float[32];
        readonly float[] pullTime = new float[32];
        int histHead;
        float keyRamp;

        void Awake()
        {
            I = this;
            leftStick = Vec("<XRController>{LeftHand}/thumbstick", "<Gamepad>/leftStick");
            rightStick = Vec("<XRController>{RightHand}/thumbstick", "<Gamepad>/rightStick");
            rightTrigger = Axis("<XRController>{RightHand}/trigger", "<Gamepad>/rightTrigger");
            leftTrigger = Axis("<XRController>{LeftHand}/trigger", "<Gamepad>/leftTrigger");
            btnB = Btn("<XRController>{RightHand}/secondaryButton", "<Gamepad>/rightShoulder");
            btnY = Btn("<XRController>{LeftHand}/secondaryButton", "<Gamepad>/leftShoulder");
            btnRightStick = Btn("<XRController>{RightHand}/thumbstickClicked", "<Gamepad>/rightStickPress");
            btnMenu = Btn("<XRController>{LeftHand}/menu", "<Gamepad>/start");
            btnLeftStick = Btn("<XRController>{LeftHand}/thumbstickClicked", "<Gamepad>/leftStickPress");
        }

        static InputAction Vec(string a, string b) { var x = new InputAction(type: InputActionType.Value, binding: a, expectedControlType: "Vector2"); x.AddBinding(b); x.Enable(); return x; }
        static InputAction Axis(string a, string b) { var x = new InputAction(type: InputActionType.Value, binding: a, expectedControlType: "Axis"); x.AddBinding(b); x.Enable(); return x; }
        static InputAction Btn(string a, string b) { var x = new InputAction(type: InputActionType.Button, binding: a); x.AddBinding(b); x.Enable(); return x; }

        void OnDestroy()
        {
            foreach (var a in new[] { leftStick, rightStick, rightTrigger, leftTrigger, btnB, btnY, btnRightStick, btnMenu, btnLeftStick }) a?.Dispose();
            if (I == this) I = null;
        }

        void Update()
        {
            float steer = 0, wheel = float.NaN, thr = 0, brk = 0, pedal = 0;
            Vector2 stick = Vector2.zero;
            bool right = false, left = false, confirm = false, strikeBtn = false;
            bool menu = false, recenter = false, radio = false, up = false, down = false, lft = false, rgt = false, back = false;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (MozaWheelInput.IsConnected)
            {
                wheel = MozaWheelInput.SteeringAngleDegrees;
                steer = Mathf.Clamp(wheel / steeringLockDeg, -1f, 1f);
                thr = MozaWheelInput.Throttle; brk = MozaWheelInput.Brake; pedal = thr;
                right |= MozaWheelInput.GetButtonDown(MozaButton.RightPaddle);
                left |= MozaWheelInput.GetButtonDown(MozaButton.LeftPaddle);
                menu |= MozaWheelInput.GetButtonDown(MozaButton.Menu) || MozaWheelInput.GetButtonDown(MozaButton.Start);
                recenter |= MozaWheelInput.GetButtonDown(MozaButton.Home);
                radio |= MozaWheelInput.GetButtonDown(MozaButton.Radio);
                up |= MozaWheelInput.GetButtonDown(MozaButton.DpadUp); down |= MozaWheelInput.GetButtonDown(MozaButton.DpadDown);
                lft |= MozaWheelInput.GetButtonDown(MozaButton.DpadLeft); rgt |= MozaWheelInput.GetButtonDown(MozaButton.DpadRight);
            }
#endif
            if (T16000MInput.IsConnected)
            {
                stick = new Vector2(T16000MInput.StickX, T16000MInput.StickY);
                strikeBtn |= T16000MInput.GetButtonDown(T16000MButton.Trigger);
                menu |= T16000MInput.GetButtonDown(T16000MButton.HeadLeft);
                recenter |= T16000MInput.GetButtonDown(T16000MButton.HeadRight);
                var hat = T16000MInput.Hat;
                var hNow = hat == HatDirection.Up ? T16000MHatPrev.Up : hat == HatDirection.Down ? T16000MHatPrev.Down : hat == HatDirection.Left ? T16000MHatPrev.Left : hat == HatDirection.Right ? T16000MHatPrev.Right : T16000MHatPrev.None;
                if (hNow != hatPrev) { up |= hNow == T16000MHatPrev.Up; down |= hNow == T16000MHatPrev.Down; lft |= hNow == T16000MHatPrev.Left; rgt |= hNow == T16000MHatPrev.Right; }
                hatPrev = hNow;
            }

            var ls = leftStick.ReadValue<Vector2>();
            var rs = rightStick.ReadValue<Vector2>();
            if (Mathf.Abs(ls.x) > Mathf.Abs(steer) + 0.05f) steer = ls.x;
            thr = Mathf.Max(thr, ls.y);
            brk = Mathf.Max(brk, Mathf.Max(-ls.y, leftTrigger.ReadValue<float>()));
            if (rs.sqrMagnitude > stick.sqrMagnitude) stick = rs;
            pedal = Mathf.Max(pedal, rightTrigger.ReadValue<float>());
            right |= btnB.WasPressedThisFrame(); left |= btnY.WasPressedThisFrame();
            strikeBtn |= btnRightStick.WasPressedThisFrame();
            menu |= btnMenu.WasPressedThisFrame(); recenter |= btnLeftStick.WasPressedThisFrame();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed) steer = -1f;
                if (kb.dKey.isPressed) steer = 1f;
                if (kb.wKey.isPressed) thr = 1f;
                if (kb.sKey.isPressed) brk = 1f;
                var ks = new Vector2((kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0),
                                     (kb.upArrowKey.isPressed ? 1 : 0) - (kb.downArrowKey.isPressed ? 1 : 0));
                if (ks.sqrMagnitude > stick.sqrMagnitude) stick = ks;
                keyRamp = kb.spaceKey.isPressed ? keyRamp + Time.deltaTime * 0.7f : 0f;
                pedal = Mathf.Max(pedal, Mathf.Min(1f, keyRamp));
                right |= kb.eKey.wasPressedThisFrame; left |= kb.qKey.wasPressedThisFrame;
                confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                strikeBtn |= kb.fKey.wasPressedThisFrame;
                menu |= kb.escapeKey.wasPressedThisFrame; recenter |= kb.rKey.wasPressedThisFrame; back |= kb.backspaceKey.wasPressedThisFrame;
                up |= kb.upArrowKey.wasPressedThisFrame; down |= kb.downArrowKey.wasPressedThisFrame;
                lft |= kb.leftArrowKey.wasPressedThisFrame; rgt |= kb.rightArrowKey.wasPressedThisFrame;
            }

            var navStick = rs.sqrMagnitude > ls.sqrMagnitude ? rs : ls;
            if (T16000MInput.IsConnected && new Vector2(T16000MInput.StickX, T16000MInput.StickY).sqrMagnitude > navStick.sqrMagnitude) navStick = new Vector2(T16000MInput.StickX, T16000MInput.StickY);
            if (Mathf.Abs(navPrev.y) < 0.5f && Mathf.Abs(navStick.y) >= 0.7f) { up |= navStick.y > 0; down |= navStick.y < 0; }
            if (Mathf.Abs(navPrev.x) < 0.5f && Mathf.Abs(navStick.x) >= 0.7f) { lft |= navStick.x < 0; rgt |= navStick.x > 0; }
            navPrev = navStick;

            MenuDown = menu; RecenterDown = recenter; RadioDown = radio;
            NavUp = up; NavDown = down; NavLeft = lft; NavRight = rgt;
            SelectDown = confirm || right; BackDown = back || left;
            if (OverrideActive)
            {
                steer = OSteer; thr = OThrottle; brk = OBrake; pedal = OPedal; stick = OStick;
                wheel = float.NaN;
                right = ORight; left = OLeft; confirm = false; strikeBtn = OStrike;
                ORight = OLeft = OStrike = false;
            }

            if (Blocked && !OverrideActive)
            {
                steer = 0f; thr = 0f; brk = 0f; pedal = 0f; stick = Vector2.zero; right = left = confirm = strikeBtn = false; radio = false; RadioDown = false;
            }

            Steering = Mathf.Clamp(steer, -1f, 1f);
            WheelAngle = float.IsNaN(wheel) ? Steering * steeringLockDeg : wheel;
            Throttle = Mathf.Clamp01(thr); Brake = Mathf.Clamp01(brk); Pedal = Mathf.Clamp01(pedal);
            Stick = Vector2.ClampMagnitude(stick, 1f);
            RightPaddleDown = right; LeftPaddleDown = left; ConfirmDown = confirm || right; TriggerDown = strikeBtn;

            float now = Time.time, pull = Pull, minRecent = pull;
            pullHist[histHead] = pull; pullTime[histHead] = now; histHead = (histHead + 1) % pullHist.Length;
            for (int i = 0; i < pullHist.Length; i++)
                if (now - pullTime[i] <= strikeWindow) minRecent = Mathf.Min(minRecent, pullHist[i]);
            StrikeDown = strikeBtn || (!Blocked && pull - minRecent > strikeDelta);
        }
    }
}
