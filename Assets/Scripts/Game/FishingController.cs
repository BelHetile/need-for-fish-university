using System;
using System.Collections.Generic;
using AKI.Water;
using UnityEngine;

namespace NeedForFish
{
    public enum FishState { Sailing, Aiming, Casting, Waiting, Bite, Fighting, Caught, Radio, Finished }

    public class FishingController : MonoBehaviour
    {
        [Header("Links")]
        public BoatController boat;
        public Transform xrOrigin;
        public Transform rod;
        public RadioSet radio;
        public float radioYaw = 15f;
        public GameObject bobberPrefab;
        public LipGrip lipGrip;
        public FishCatalog catalog;
        public GameHud hud;
        public PlatformController platform;
        public Terrain terrain;
        public Material lineMaterial, markerMaterial;

        [Header("Tuning")]
        public float viewBYaw = 70f;
        public float maxAimAngle = 45f, aimRate = 40f;
        public float minCast = 7f, maxCast = 16f;
        [Tooltip("Min bite distance from the boat, m.")]
        public float biteMinDistance = 6f;
        [Tooltip("Slack tension threshold.")]
        public float slackTension = 0.15f, slackEscape = 2.2f;
        [Tooltip("Drag slip tension.")]
        public float dragAt = 0.85f;
        [Tooltip("Line on the reel, m.")]
        public float maxLine = 40f;
        [Tooltip("Idle time before the fish shakes the hook, s.")]
        public float idleGrace = 3.5f;
        public float maxSpeedForRod = 1.2f;
        public float reelSpeed = 2.6f;
        public Vector3 handPos = new Vector3(0.26f, -0.4f, 0.22f);
        public float rodPitch = 35f;

        public static bool Demo;
        public FishState State { get; private set; } = FishState.Sailing;
        public event Action<FishState, FishState> StateChanged;
        public FishSpecies HookedSpecies { get; private set; }
        public float HookedKg { get; private set; }
        public float PullDir { get; private set; }
        public float Tension { get; private set; }
        public float Stamina01 { get; private set; }
        public float LineDistance => lineDist;
        public Transform HeldFish => State == FishState.Caught && fishGo ? fishGo.transform : null;
        public Transform HookedFish => State == FishState.Fighting && fishGo ? fishGo.transform : null;
        public float HeldLength { get; private set; }
        public float HeldMiddle { get; private set; }

        float stateTime, viewYaw, viewTarget, viewSwitchAt = -1f;
        float aimOffset, power, peakPedal, prevPedal, pedalDownTime;
        bool charging;
        Vector3 castFrom, castTo; float castDur;
        Vector3 lurePos; float lineDist; WaterProbe lureProbe;
        GameObject bobber; float biteAt, nibbleAt, bobberDip;
        float stamina, stamina0, runTimer, runPower, overTension, castAnim = -1f; float pullSmooth;
        FishSpot castSpot;
        GameObject fishGo; Animator fishAnim; string fishClip; float clipSince;

        public float waterAnimSpeed = 0.8f;
        float slackTime, idleT, wrongT, jumpT = -1f; bool jumpChecked, slackWarned, overWarned, lineWarned, idleWarned, wrongWarned; int earlyStrikes;
        Vector3 fishPos; float fishDepth, lastPull; int jumpSplash; WaterLife waterLife;
        AudioSource reelSrc, dragSrc, lineSrc; float prevLine, lineRate, heldPhase;

        FishTraits traits; bool falseBite; float biteT, takeAt, nextNibble; int nibblesLeft;
        float bobberLift, bobberTilt, bobberYaw, bobberShake; Vector3 slideDir;
        float sulkT, surgeT;

        public int spotStock = 2, openWaterStock = 0;
        [Tooltip("Extra fish per spot.")]
        public int openWaterToSpots = 2;
        readonly Dictionary<FishSpot, int> stock0 = new Dictionary<FishSpot, int>();
        public SessionDirector session;
        readonly Dictionary<FishSpot, int> stock = new Dictionary<FishSpot, int>(); int openStock;
        public int Stock(FishSpot spot) => spot == null ? openStock : stock.TryGetValue(spot, out int n) ? n : 0;
        public int StockLeft { get { int n = openStock; foreach (var v in stock.Values) n += v; return n; } }
        public bool BiteTaken => State == FishState.Bite && takeAt >= 0f;
        public bool IsFalseBite => falseBite;
        public float AimOffset => aimOffset;
        public int StockTotal { get { int n = openWaterStock; foreach (var v in stock0.Values) n += v; return n; } }
        Transform rodParent0; Vector3 rodPos0; Quaternion rodRot0;
        Transform[] rodBones; Quaternion[] rodBones0; Transform reelHandle; Quaternion reelHandle0; float reelSpin; Vector3 reelAxis = Vector3.right;
        LineRenderer line, marker;
        readonly System.Random rng = new System.Random();

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Start()
        {
            if (catalog)
            {
                foreach (var sp in catalog.spots) stock[sp] = spotStock;

                var byMatch = new List<FishSpot>(catalog.spots);
                int Match(FishSpot sp) { int m = 0; if (sp.species != null && catalog.openWater != null) foreach (var k in catalog.openWater) if (Array.IndexOf(sp.species, k) >= 0) m++; return m; }
                byMatch.Sort((a, b) => { int c = Match(b).CompareTo(Match(a)); return c != 0 ? c : catalog.spots.IndexOf(a).CompareTo(catalog.spots.IndexOf(b)); });
                for (int i = 0; i < openWaterToSpots && byMatch.Count > 0; i++) stock[byMatch[i % byMatch.Count]]++;
                foreach (var kv in stock) stock0[kv.Key] = kv.Value;
            }
            openStock = openWaterStock;
            if (boat) boat.Bumped += (speed, ob) => { platform?.Pulse(Mathf.Min(3.5f, 1f + speed), 0f, 0.9f, Mathf.Min(2f, speed * 0.7f), 0f, -Mathf.Min(2.5f, speed)); hud.Message($"Удар: {ob.label}!", 1.5f); };
            if (rod)
            {
                rodParent0 = rod.parent; rodPos0 = rod.localPosition; rodRot0 = rod.localRotation;
                rodBones = new Transform[8]; rodBones0 = new Quaternion[8];
                foreach (var t in rod.GetComponentsInChildren<Transform>())
                {
                    if (t.name.StartsWith("Rod_B") && int.TryParse(t.name.Substring(5), out int i) && i >= 1 && i <= 8) { rodBones[i - 1] = t; rodBones0[i - 1] = t.localRotation; }
                    if (t.name == "Reel_Handle") { reelHandle = t; reelHandle0 = t.localRotation; }
                }
                reelAxis = CrankAxis(rod, reelHandle);
            }
            line = MakeLine("FishingLine", lineMaterial, 0.0025f, 32);
            marker = MakeLine("AimMarker", markerMaterial, 0.06f, 33); marker.loop = true;
            line.enabled = false; marker.enabled = false;
            lureProbe = new WaterProbe(); WaterProbe.Register(lureProbe);
            Enter(FishState.Sailing);
        }

        void OnDestroy() { obTop.Clear(); if (lureProbe != null) WaterProbe.Unregister(lureProbe); Shader.SetGlobalVector(FishId, Vector4.zero); Shader.SetGlobalVector(FishAxisId, Vector4.zero); }

        void ClearWater()
        {
            bool on = State == FishState.Fighting && fishGo;
            var fwd = on ? fishGo.transform.forward : Vector3.forward;
            var v = on ? (Vector4)(fishGo.transform.position + fwd * HeldMiddle) : Vector4.zero;
            v.w = on ? HeldLength * 0.3f + 0.05f : 0f;
            Shader.SetGlobalVector(FishId, v);
            Shader.SetGlobalVector(FishAxisId, on ? (Vector4)(fwd * (HeldLength * 0.5f)) : Vector4.zero);
        }
        static readonly int FishId = Shader.PropertyToID("_NffFish"), FishAxisId = Shader.PropertyToID("_NffFishAxis");

        LineRenderer MakeLine(string name, Material m, float width, int n)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>(); lr.sharedMaterial = m; lr.widthMultiplier = width; lr.positionCount = n;
            lr.numCapVertices = 2; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; lr.useWorldSpace = true;
            return lr;
        }

        void Enter(FishState s)
        {
            var old = State; State = s; stateTime = 0f;
            if (s != FishState.Aiming) { charging = false; hud.Power(0, false); }
            bool view(FishState x) => x == FishState.Sailing || x == FishState.Aiming || x == FishState.Radio;
            if (view(s) && (view(old) || old == FishState.Caught) && old != s) Sfx.Ui("ui_switch", 0.3f);
            switch (s)
            {
                case FishState.Radio:
                    SetView(radioYaw); boat.throttleScale = 0f; boat.steerScale = 0f; platform?.Sustain(0, 0);
                    break;
                case FishState.Sailing:
                    SetView(0f); RodToHolder(); line.enabled = false; marker.enabled = false; ClearBobber(); ClearFish();
                    boat.throttleScale = 1f; boat.steerScale = 1f; platform?.Sustain(0, 0); hud.Card(null, null);
                    break;
                case FishState.Aiming:
                    SetView(viewBYaw); RodToHand(); line.enabled = false; ClearBobber(); ClearFish(); charging = false; power = 0f;
                    boat.throttleScale = 0f; boat.steerScale = 0f; platform?.Sustain(0, 0); hud.Card(null, null);
                    break;
                case FishState.Casting:
                    marker.enabled = false; boat.throttleScale = 0f; boat.steerScale = 0f; castAnim = 0f;
                    if (rod) Sfx.At("cast_whoosh", rod.position, 0.8f, 20f);
                    platform?.Pulse(4f, 1.5f, 0.55f, 0f, 3f, -1.2f);
                    break;
                case FishState.Waiting:
                    castSpot = catalog ? catalog.SpotAt(lurePos) : null;

                    biteAt = castSpot != null ? R(2.5f, 5.5f) : R(5f, 10f);
                    nibbleAt = R(2f, 5f);
                    break;
                case FishState.Bite:
                    HookedSpecies = PickSpecies(castSpot); traits = FishTraits.For(HookedSpecies.key);
                    HookedKg = rng.NextDouble() < (castSpot != null ? 0.35 : 0.2) ? HookedSpecies.bigKg : HookedSpecies.smallKg;
                    biteT = 0f; takeAt = -1f; nextNibble = R(0.2f, 0.7f); earlyStrikes = 0;
                    nibblesLeft = Mathf.RoundToInt(R(traits.nibbles.x, traits.nibbles.y + 0.49f));
                    slideDir = Quaternion.Euler(0, R(0f, 360f), 0) * Vector3.forward;
                    if (falseBite) break;
                    SpawnFish();
                    if (fishGo) { fishGo.transform.position = new Vector3(lurePos.x, Mathf.Max(lurePos.y - 0.45f, LakeGround.Height(lurePos) + HeldLength * 0.12f + 0.1f), lurePos.z); fishGo.transform.rotation = Quaternion.Euler(0, R(0f, 360f), 0); Play("A_Fish_Idle_Loop"); }
                    break;
                case FishState.Fighting:
                    float size = Mathf.InverseLerp(HookedSpecies.smallKg, HookedSpecies.bigKg, HookedKg);
                    stamina0 = stamina = HookedSpecies.stamina * (0.6f + 0.8f * size) * 1.3f;
                    Tension = 0.3f; overTension = 0f; runTimer = 0f; PullDir = rng.NextDouble() < 0.5 ? -1f : 1f; pullSmooth = 0f;
                    slackTime = 0f; idleT = 0f; wrongT = 0f; jumpT = -1f; lineWarned = idleWarned = wrongWarned = overWarned = false;
                    if (!fishGo) SpawnFish();
                    fishPos = fishGo ? fishGo.transform.position : lurePos; fishDepth = 0.45f; lastPull = PullDir;
                    ClearBobber();
                    hud.Message("Подсечка!", 1.2f);
                    Sfx.At("strike_whip", RodTip(), 0.8f, 20f); prevLine = lineDist;
                    break;
                case FishState.Caught:
                    Catch();
                    break;
                case FishState.Finished:
                    SetView(0f); RodToHolder(); line.enabled = false; marker.enabled = false; ClearBobber(); ClearFish();
                    boat.throttleScale = 0f; boat.steerScale = 0f; platform?.Sustain(0, 0); hud.Fight(0, 0, false); hud.Power(0, false);
                    break;
            }
            StateChanged?.Invoke(old, s);
            Debug.Log($"NFF game: {old} -> {s}");
        }

        void Update()
        {
            var gi = GameInput.I; if (!gi) return;
            float dt = Time.deltaTime; stateTime += dt;
            UpdateView(dt);
            switch (State)
            {
                case FishState.Sailing:
                    hud.Hint("Руль — курс, педали — ход. Ищи рыбу на эхолоте слева от руля.\nПравый лепесток — к удочке (на малом ходу), левый — радио");
                    if ((gi.LeftPaddleDown || gi.RadioDown) && radio)
                    {
                        if (Mathf.Abs(boat.Speed) <= maxSpeedForRod) { Enter(FishState.Radio); break; }
                        hud.Message("Сбавь ход, чтобы заняться магнитолой");
                    }
                    if (gi.RightPaddleDown)
                    {
                        if (Mathf.Abs(boat.Speed) <= maxSpeedForRod) Enter(FishState.Aiming);
                        else hud.Message("Сбавь ход, чтобы взять удочку");
                    }
                    break;

                case FishState.Aiming:
                    UpdateAiming(gi, dt);
                    break;

                case FishState.Radio:
                    UpdateRadio(gi, dt);
                    break;

                case FishState.Casting:
                    UpdateCasting(dt);
                    break;

                case FishState.Waiting:
                {
                    bool tooClose = lineDist < biteMinDistance;
                    hud.Hint(tooClose ? "Поплавок у самой лодки — здесь рыба не клюнет.\nРУД на себя — смотать и перебросить"
                                      : "Ждём поклёвку… Смотри на поплавок.\nРУД на себя — смотать леску");
                    if (gi.LeftPaddleDown) hud.Message("Сначала смотай леску");
                    FloatBobber(dt, 0f);
                    if (stateTime > nibbleAt && !tooClose) { bobberDip = 0.35f; nibbleAt = stateTime + R(3f, 7f); Sfx.At("bobber_plip", lurePos, 0.5f, 40f); }
                    if (gi.Pull > 0.2f && Reel(gi.Pull, dt)) { Enter(FishState.Aiming); break; }
                    if (stateTime > biteAt && tooClose) biteAt = stateTime + R(2f, 4f);
                    else if (stateTime > biteAt)
                    {
                        castSpot = catalog ? catalog.SpotAt(lurePos) : null;
                        int left = Stock(castSpot);
                        double real = left <= 0 ? 0.0 : castSpot != null ? 0.85 : 0.7;
                        falseBite = rng.NextDouble() >= real;
                        if (falseBite && rng.NextDouble() < (left <= 0 ? 0.5 : 0.2)) { biteAt = stateTime + (left <= 0 ? R(8f, 20f) : R(3f, 7f)); break; }
                        Enter(FishState.Bite);
                    }
                    break;
                }

                case FishState.Bite:
                    UpdateBite(gi, dt);
                    break;

                case FishState.Finished:
                    hud.Hint("Рыбалка окончена. Правый лепесток — начать заново");
                    if (gi.ConfirmDown && stateTime > 2f) GameMenu.Restart();
                    break;

                case FishState.Fighting:
                    UpdateFight(gi, dt);
                    break;

                case FishState.Caught:
                    if (fishAnim)
                    {
                        float ph = fishAnim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
                        if ((heldPhase < 0.3f && ph >= 0.3f) || (heldPhase < 0.72f && ph >= 0.72f)) Sfx.At("fish_flap", fishGo.transform.position, 0.7f, 10f);
                        heldPhase = ph;
                    }
                    hud.Hint("Правый лепесток — забросить снова. Левый лепесток — к рулю");
                    if (gi.LeftPaddleDown) { Enter(FishState.Sailing); break; }
                    if (gi.ConfirmDown || stateTime > 9f) Enter(FishState.Aiming);
                    break;
            }
            DrawLine();
            AnimateRod(dt);
            TackleSounds(gi, dt);
            ClearWater();
            KeepHudClear();
        }

        void KeepHudClear()
        {
            if (rod && rod.gameObject.activeInHierarchy)
            {
                var prev = rod.position - rod.forward * 0.45f;
                if (rodBones != null) foreach (var b in rodBones) if (b) { hud.KeepClear(prev, b.position); prev = b.position; }
                hud.KeepClear(prev, RodTip());
            }
            if (line.enabled) for (int i = 1; i < line.positionCount; i++) hud.KeepClear(line.GetPosition(i - 1), line.GetPosition(i));
            if (State == FishState.Caught && fishGo)
            {
                foreach (var r in fishGo.GetComponentsInChildren<Renderer>()) hud.KeepClear(r.bounds);
                if (lipGrip) foreach (var r in lipGrip.GetComponentsInChildren<Renderer>()) hud.KeepClear(r.bounds);
            }
        }

        void SetView(float yaw)
        {
            if (Mathf.Approximately(viewTarget, yaw)) return;
            viewTarget = yaw; viewSwitchAt = Time.unscaledTime; hud.FadeTo(1f);
        }

        void UpdateView(float dt)
        {
            if (viewSwitchAt >= 0f && (hud.Faded || Time.unscaledTime - viewSwitchAt > 0.6f))
            {
                viewYaw = viewTarget; viewSwitchAt = -1f; hud.FadeTo(0f);
                xrOrigin.localRotation = Quaternion.Euler(0, viewYaw, 0);
                hud.SetView(0f);
            }
        }

        void RodToHolder()
        {
            if (!rod) return;
            rod.SetParent(rodParent0, false); rod.localPosition = rodPos0; rod.localRotation = rodRot0;
        }

        void RodToHand()
        {
            if (!rod) return;
            rod.SetParent(xrOrigin, false);
            aimOffset = 0f; PlaceRodInHand(0f);
        }

        void PlaceRodInHand(float extraPitch)
        {
            if (!rod || rod.parent != xrOrigin) return;
            rod.localPosition = handPos;
            rod.localRotation = Quaternion.Euler(0, aimOffset, 0) * Quaternion.Euler(-rodPitch - extraPitch, 0, 0);
        }

        public static Vector3 CrankAxis(Transform rod, Transform handle)
        {
            if (!rod || !handle) return Vector3.right;
            Transform body = null; foreach (var t in rod.GetComponentsInChildren<Transform>(true)) if (t.name == "Reel_Body") body = t;
            var side = body ? handle.position - body.position : handle.right;
            Vector3 best = Vector3.right; float bd = 0f;
            foreach (var ax in new[] { Vector3.right, Vector3.up, Vector3.forward })
            { float d = Vector3.Dot(handle.rotation * ax, side.normalized); if (Mathf.Abs(d) > Mathf.Abs(bd)) { bd = d; best = ax; } }
            var away = body && Vector3.Dot(body.position - rod.position, rod.up) > 0f ? -rod.up : rod.up;
            var want = Vector3.Cross(away, rod.forward);
            return Vector3.Dot(handle.rotation * best, want) >= 0f ? best : -best;
        }

        Vector3 RodTip()
        {
            if (rodBones == null || rodBones[7] == null) return rod ? rod.position + rod.forward * 2.2f : Vector3.zero;
            var b7 = rodBones[6].position; var b8 = rodBones[7].position;
            return b8 + (b8 - b7);
        }

        void AnimateRod(float dt)
        {
            if (rodBones == null) return;
            float bend = State == FishState.Fighting ? Tension * 1.1f : State == FishState.Bite ? 0.35f : State == FishState.Waiting ? 0.05f : 0f;
            for (int i = 0; i < 8; i++)
                if (rodBones[i]) rodBones[i].localRotation = rodBones0[i] * Quaternion.Euler(-bend * (2f + i * 1.6f), 0, 0);
            if (reelHandle)
            {
                bool reeling = (State == FishState.Fighting || State == FishState.Waiting) && GameInput.I.Pull > 0.1f;
                if (reeling) reelSpin += GameInput.I.Pull * 900f * dt;
                reelHandle.localRotation = reelHandle0 * Quaternion.AngleAxis(reelSpin, reelAxis);
            }
        }

        void UpdateRadio(GameInput gi, float dt)
        {
            hud.Hint(radio.UserMusic
                ? "РУД влево/вправо или руль — трек назад/вперёд, курок РУДа — следующий трек, РУД вперёд/назад — громкость.\nПравый лепесток — вкл/выкл, левый — к рулю"
                : "Нет треков: положи песни в StreamingAssets/Radio.\nПравый лепесток — вкл/выкл, левый — к рулю");
            if (gi.LeftPaddleDown) { Enter(FishState.Sailing); return; }
            if (gi.ConfirmDown) { radio.TogglePower(); hud.Message(radio.Label, 1.8f); }
            if (gi.TriggerDown) radio.NextTrack();
            if (radio.Started != seenStart) { seenStart = radio.Started; if (radio.on) hud.Message(radio.Label, 2.5f); }

            float x = Mathf.Abs(gi.Stick.x) > Mathf.Abs(gi.Steering) ? gi.Stick.x : gi.Steering;
            if (stepArmed && Mathf.Abs(x) > 0.55f)
            {
                stepArmed = false;
                if (x > 0f) radio.Next(); else radio.Prev();
                if (radio.on) hud.Message(radio.Label, 1.8f);
            }
            else if (Mathf.Abs(x) < 0.25f) stepArmed = true;
            if (Mathf.Abs(gi.Stick.y) > 0.15f) { radio.Volume(gi.Stick.y * 0.45f * dt); volShowUntil = Time.time + 1f; }
            if (Time.time < volShowUntil && radio.on) hud.Message($"Громкость {Mathf.RoundToInt(radio.volume * 30)}", 0.3f);
        }
        bool stepArmed = true; float volShowUntil; int seenStart;

        void UpdateAiming(GameInput gi, float dt)
        {
            hud.Hint("РУД влево/вправо — поворачивает направление броска (остаётся, где отпустил). Педаль газа: дожми до нужной силы и отпусти — заброс (красные края полосы — недобор и перебор).\nЛевый лепесток — к рулю");
            if (gi.LeftPaddleDown) { Enter(FishState.Sailing); return; }
            if (Mathf.Abs(gi.Stick.x) > 0.12f) aimOffset = Mathf.Clamp(aimOffset + gi.Stick.x * aimRate * dt, -maxAimAngle, maxAimAngle);
            PlaceRodInHand(0f);
            float pedal = gi.Pedal;
            if (!charging && pedal > 0.12f) { charging = true; peakPedal = 0f; pedalDownTime = Time.time; power = 0f; }
            if (charging)
            {
                peakPedal = Mathf.Max(peakPedal, pedal);

                float want = Mathf.Pow(Mathf.Clamp01((pedal - 0.1f) / 0.9f), 1.25f);
                if (want > power) power = Mathf.MoveTowards(power, Mathf.Lerp(power, want, 1f - Mathf.Exp(-6f * dt)), dt * 0.95f);
                bool released = pedal < 0.06f || (prevPedal - pedal > 0.25f && pedal < peakPedal * 0.5f);
                if (released)
                {
                    charging = false;
                    if (Time.time - pedalDownTime > 0.15f) { BeginCast(power); prevPedal = pedal; return; }
                }
            }
            prevPedal = pedal;
            hud.Power(power, charging);
            var target = CastTarget(charging ? power : 0.45f, 0f, out bool castable);
            DrawMarker(target, !castable || charging && power < MinPower ? new Color(0.92f, 0.27f, 0.2f)
                             : !charging ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 0.85f, 0.2f));
        }

        public const float MinPower = 0.1f;
        const float ShortCast = 3f;

        Vector3 CastTarget(float p, float lateralError) => CastTarget(p, lateralError, out _);

        Vector3 CastTarget(float p, float lateralError, out bool ok)
        {
            var origin = xrOrigin.position;
            float yaw = xrOrigin.eulerAngles.y + aimOffset + lateralError;
            var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float dist = p < MinPower ? ShortCast : Mathf.Lerp(minCast, maxCast, Mathf.Pow(Mathf.InverseLerp(MinPower, 1f, p), 1.2f)) + Mathf.Max(0f, p - 1f) * 8f;
            var t = origin + dir * dist;

            float block = BlockedAlong(origin, t); if (block > 0f) { dist = Mathf.Max(2f, block - 1f); t = origin + dir * dist; }

            for (int i = 0; i < 80 && dist > 2f && !OpenWater(t, 0.5f, 0.45f); i++) { dist -= 0.5f; t = origin + dir * dist; }
            ok = dist >= (p < MinPower ? 2f : biteMinDistance) && OpenWater(t, 0.5f, 0.45f);
            t.y = 0f;
            return t;
        }

        void BeginCast(float p)
        {
            bool over = p > 0.97f;
            float err = over ? R(-6f, 6f) : R(-2f, 2f);

            CastTarget(p, 0f, out bool ok);
            castFrom = RodTip();
            if (ok) { castTo = CastTarget(over ? 1.1f : p, err, out bool spreadOk); if (!spreadOk) castTo = CastTarget(over ? 1.1f : p, 0f, out ok); }
            if (!ok)
            {
                hud.Power(0, false); charging = false;
                hud.Message("Сюда не забросить — мелко или мешает препятствие. Прицелься в другую сторону", 2.4f);
                return;
            }
            castDur = 0.6f + Vector3.Distance(castFrom, castTo) / 28f;
            hud.Power(0, false);
            if (over) hud.Message("Перебор — снасть улетела дальше", 2f);
            else if (p < MinPower) hud.Message("Недобор — снасть упала у борта. Смотай и перебрось", 2.2f);
            Enter(FishState.Casting);
        }

        void UpdateCasting(float dt)
        {
            hud.Hint("Заброс…");
            castAnim += dt;

            float back = castAnim < 0.3f ? Mathf.SmoothStep(0f, 55f, castAnim / 0.3f) : Mathf.Lerp(55f, -12f, Mathf.Clamp01((castAnim - 0.3f) / 0.18f));
            PlaceRodInHand(back);
            if (castAnim < 0.42f) { lurePos = RodTip(); return; }
            line.enabled = true;
            float t = Mathf.Clamp01((castAnim - 0.42f) / castDur);
            var p = Vector3.Lerp(castFrom, castTo, t); p.y += Mathf.Sin(t * Mathf.PI) * Vector3.Distance(castFrom, castTo) * 0.28f;
            lurePos = p;
            if (t >= 1f)
            {
                lurePos = castTo; lineDist = Vector3.Distance(Flat(xrOrigin.position), Flat(castTo));
                Sfx.At("lure_plop", castTo, 0.9f, 50f);
                SpawnBobber();
                Enter(FishState.Waiting);
            }
        }

        void SpawnBobber()
        {
            ClearBobber();
            if (bobberPrefab) { bobber = Instantiate(bobberPrefab); bobber.transform.position = lurePos; }
        }

        void ClearBobber() { if (bobber) Destroy(bobber); bobber = null; }

        void FloatBobber(float dt, float shake, bool hold = false)
        {
            lureProbe.position = lurePos;
            float h = lureProbe.HeightOr(0f);
            if (!hold)
            {
                bobberDip = Mathf.MoveTowards(bobberDip, 0f, dt * 1.2f); bobberLift = Mathf.MoveTowards(bobberLift, 0f, dt * 0.5f);
                bobberTilt = Mathf.MoveTowards(bobberTilt, 0f, dt * 70f); bobberShake = Mathf.MoveTowards(bobberShake, 0f, dt * 0.8f);
            }
            float sh = shake + bobberShake;
            lurePos.y = h - bobberDip * 0.12f + bobberLift * 0.035f + Mathf.Sin(Time.time * 30f) * sh * 0.01f;
            if (bobber) { bobber.transform.position = lurePos; bobber.transform.rotation = Quaternion.Euler(0f, bobberYaw, 0f) * Quaternion.Euler(bobberTilt, 0f, 0f); }
        }

        void Nibble(BiteStyle style)
        {
            switch (style)
            {
                case BiteStyle.Nibble: bobberDip = Mathf.Max(bobberDip, R(0.25f, 0.45f)); break;
                case BiteStyle.Jab: bobberDip = Mathf.Max(bobberDip, R(0.6f, 0.95f)); break;
                case BiteStyle.Lift: bobberLift = Mathf.Max(bobberLift, R(0.3f, 0.55f)); bobberTilt = Mathf.Max(bobberTilt, R(10f, 25f)); break;
                case BiteStyle.Drag: bobberShake = Mathf.Max(bobberShake, R(0.5f, 0.8f)); break;
                default: bobberDip = Mathf.Max(bobberDip, 0.3f); break;
            }
            if (style != BiteStyle.Drag) Sfx.At("bobber_plip", lurePos, 0.35f, 30f, 1.2f);
        }

        void UpdateBite(GameInput gi, float dt)
        {
            biteT += dt; var tr = traits;
            if (takeAt < 0f)
            {
                hud.Hint("Поклёвка… Жди, пока поплавок уйдёт под воду (или ляжет и поедет), — тогда резко РУД на себя.\nПодсечёшь рано — спугнёшь");
                if (biteT >= nextNibble)
                {
                    if (nibblesLeft > 0) { Nibble(tr.bite); nibblesLeft--; nextNibble = biteT + tr.nibbleGap * R(0.7f, 1.4f); }
                    else
                    {
                        takeAt = biteT; hud.Message("Клюёт!", HookedSpecies.biteWindow); platform?.Pulse(-2f, 1.5f, 0.2f, -1.5f);
                        Sfx.At(tr.bite == BiteStyle.Grab ? "lure_plop" : "bobber_plip", lurePos, 0.7f, 40f);
                    }
                }
                if (gi.StrikeDown)
                {
                    Sfx.At("strike_whip", RodTip(), 0.7f, 20f);

                    if (falseBite || ++earlyStrikes >= 2 || rng.NextDouble() < tr.spook)
                    {
                        hud.Message(falseBite ? "Пусто — это теребила мелочь" : "Рано! Рыба бросила наживку", 2f);
                        if (!falseBite) session?.Missed();
                        BackToWaiting(); return;
                    }
                    hud.Message("Рано подсёк — рыба насторожилась. Ещё раз — уйдёт", 1.8f);
                    nextNibble = biteT + R(1.5f, 3f); nibblesLeft = Mathf.Max(1, nibblesLeft);
                }
                FloatBobber(dt, 0f);
                return;
            }
            hud.Hint("Клюёт! Резко РУД на себя — подсечка");
            if (gi.StrikeDown)
            {
                if (falseBite) { Sfx.At("strike_whip", RodTip(), 0.7f, 20f); hud.Message("Пусто! Ложная поклёвка", 2f); session?.FalseBite(); BackToWaiting(); return; }
                platform?.Pulse(-4f, -1f, 0.3f, 1.2f, 0f, 1.5f); Enter(FishState.Fighting); return;
            }
            float s = biteT - takeAt;
            if (s > HookedSpecies.biteWindow)
            {
                if (falseBite) { hud.Message("Поплавок встал на место", 1.5f); BackToWaiting(); return; }
                session?.Missed(); Escape("Не успел подсечь — сошла"); return;
            }

            float slide = 0f;
            switch (tr.bite)
            {
                case BiteStyle.Nibble: bobberDip = Mathf.MoveTowards(bobberDip, 1.25f, dt * 6f); slide = 0.1f; break;
                case BiteStyle.Jab: bobberDip = Mathf.MoveTowards(bobberDip, 1.35f, dt * 12f); slide = 0.05f; break;
                case BiteStyle.Lift:
                    bobberLift = Mathf.MoveTowards(bobberLift, s < 0.9f ? 0.9f : 0f, dt * 1.2f);
                    bobberTilt = Mathf.MoveTowards(bobberTilt, 82f, dt * 140f);
                    if (s > 0.9f) { slide = 0.25f; bobberDip = Mathf.MoveTowards(bobberDip, 1.1f, dt * 0.5f); }
                    break;
                case BiteStyle.Drag: slide = 0.4f; bobberDip = Mathf.MoveTowards(bobberDip, 1.15f, dt * 0.45f); bobberTilt = Mathf.MoveTowards(bobberTilt, 20f, dt * 30f); break;
                case BiteStyle.Grab: slide = 1.2f; bobberDip = Mathf.MoveTowards(bobberDip, 1.7f, dt * 14f); break;
            }
            var slid = lurePos + slideDir * slide * dt;
            if (OpenWater(slid, 0.3f, 0.3f)) lurePos = slid;
            FloatBobber(dt, 0.15f, true);
        }

        void BackToWaiting()
        {
            ClearFish(); bobberDip = 0.2f; Enter(FishState.Waiting);
        }

        public void EndSession(string title, string body)
        {
            Enter(FishState.Finished);
            hud.Results(title, body);
        }

        bool Reel(float pull, float dt)
        {
            var target = Flat(xrOrigin.position);
            var flat = Flat(lurePos);
            flat = Vector3.MoveTowards(flat, target, pull * reelSpeed * dt);

            if (LakeGround.Height(flat) > 0.05f || ObstacleAt(flat, 0.2f)) { hud.Message("Снасть вытащена из воды — смотал", 1.6f); lineDist = 0f; return true; }
            lurePos = new Vector3(flat.x, lurePos.y, flat.z);
            lineDist = Vector3.Distance(flat, target);
            return lineDist < 2.5f;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        Vector3 OutOfHull(Vector3 p, float margin)
        {
            if (!boat) return p;
            var tr = boat.transform; var l = tr.InverseTransformPoint(p);
            float hx = Mathf.Max(Mathf.Abs(boat.portProbe.x), Mathf.Abs(boat.starboardProbe.x)) + 0.1f + margin;
            float front = boat.bowProbe.z + 0.2f + margin, back = Mathf.Min(boat.portProbe.z, boat.starboardProbe.z) - 0.6f - margin;
            if (Mathf.Abs(l.x) >= hx || l.z >= front || l.z <= back) return p;
            float side = hx - Mathf.Abs(l.x), ahead = front - l.z, astern = l.z - back;
            if (side <= ahead && side <= astern) l.x = l.x >= 0f ? hx : -hx;
            else if (ahead < astern) l.z = front; else l.z = back;
            var q = tr.TransformPoint(l); return new Vector3(q.x, p.y, q.z);
        }

        static readonly Collider[] obHits = new Collider[16];
        static readonly Dictionary<Obstacle, float> obTop = new Dictionary<Obstacle, float>();

        static float VisibleTop(Obstacle ob)
        {
            if (obTop.TryGetValue(ob, out float top)) return top;
            top = float.NegativeInfinity;
            foreach (var r in ob.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            obTop[ob] = top; return top;
        }

        bool ObstacleAt(Vector3 p, float clearance) => AnyObstacle(Physics.OverlapSphereNonAlloc(new Vector3(p.x, 0.1f, p.z), clearance, obHits, ~0, QueryTriggerInteraction.Ignore));

        const float LineClearance = 0.35f;
        float LineHeight => xrOrigin.position.y + 0.4f;

        bool ObstacleUnderLine(Vector3 p, float height)
        {
            var low = new Vector3(p.x, 0.1f, p.z); var high = new Vector3(p.x, Mathf.Max(0.1f, height), p.z);
            return AnyObstacle(Physics.OverlapCapsuleNonAlloc(low, high, LineClearance, obHits, ~0, QueryTriggerInteraction.Ignore));
        }

        bool AnyObstacle(int n)
        {
            for (int i = 0; i < n; i++)
            {
                var c = obHits[i]; if (boat && c.transform.IsChildOf(boat.transform)) continue;
                var ob = c.GetComponentInParent<Obstacle>();
                if (ob && VisibleTop(ob) > 0.02f) return true;
            }
            return false;
        }

        bool OpenWater(Vector3 p, float minDepth, float clearance) => LakeGround.Height(p) <= -minDepth && !ObstacleAt(p, clearance);

        float BlockedAlong(Vector3 a, Vector3 b, float from = 2f)
        {
            float len = Vector3.Distance(Flat(a), Flat(b)); var dir = (Flat(b) - Flat(a)) / Mathf.Max(len, 1e-4f);
            for (float d = from; d < len; d += 0.5f)
            {
                var q = Flat(a) + dir * d;
                if (LakeGround.Height(q) > 0.05f || ObstacleUnderLine(q, LineHeight * (1f - d / len))) return d;
            }
            return -1f;
        }

        FishSpecies PickSpecies(FishSpot spot)
        {
            var keys = spot != null && spot.species != null && spot.species.Length > 0 ? spot.species : catalog.openWater;
            var s = catalog.Get(keys[rng.Next(keys.Length)]);
            return s ? s : catalog.species[0];
        }

        void UpdateFight(GameInput gi, float dt)
        {
            var sp = HookedSpecies; var tr = traits ?? FishTraits.For(sp.key);
            hud.Hint(sulkT > 0f ? "Рыба легла на дно и упёрлась — держи натяжение, не дёргай, она сдвинется.\nРУД на себя — подкачивай понемногу"
                     : Stamina01 < 0.25f ? "Рыба выдохлась — подматывай её к лодке.\nРУД на себя — подмотка"
                                : "Рыба тянет — отклоняй РУД в противоположную сторону.\nРУД на себя — подмотка, следи за натяжением");
            float size = Mathf.InverseLerp(sp.smallKg, sp.bigKg, HookedKg);

            float vigor = 0.06f + 0.94f * Mathf.Pow(Mathf.Clamp01(stamina / stamina0), 0.8f);
            float strength = Mathf.Lerp(0.35f, 1f, sp.pull) * (0.6f + 0.6f * size) * vigor * 1.1f;
            float tired = 1f - Stamina01, near01 = Mathf.InverseLerp(9f, 2.5f, lineDist);

            runTimer -= dt; sulkT -= dt; surgeT -= dt;
            if (runTimer <= 0f)
            {
                PullDir = rng.NextDouble() < 0.6 ? -PullDir : PullDir;
                runTimer = R(tr.runEvery.x, tr.runEvery.y) * (1.2f - sp.pull * 0.4f) * (1f + 1.5f * (1f - vigor)); runPower = R(0.6f, 1f);
            }

            if (sulkT <= 0f && surgeT <= 0f && near01 < 0.5f && jumpT < 0f && rng.NextDouble() < tr.sulk * dt * vigor * vigor)
            { sulkT = R(2.5f, 5.5f); hud.Message("Упёрлась на дне!", 1.6f); }

            if (Stamina01 < 0.15f) sulkT = Mathf.Min(sulkT, 0f);
            if (surgeT <= 0f && sulkT <= 0f && near01 > 0.55f && Stamina01 > 0.15f && rng.NextDouble() < tr.surge * dt * vigor * vigor)
            { surgeT = R(1.2f, 2f); runTimer = surgeT; runPower = 1.25f; hud.Message("Рывок у самой лодки!", 1.4f); Sfx.At("splash_small", lurePos, 0.6f, 40f); }
            bool sulking = sulkT > 0f, surging = surgeT > 0f;
            pullSmooth = Mathf.MoveTowards(pullSmooth, sulking ? 0f : PullDir, dt * 0.9f);
            float runShape = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(1f - runTimer / 3.5f) * Mathf.PI) + 0.35f);
            float pullNow = sulking ? strength * 0.65f : strength * runPower * (surging ? 1.2f : runShape);
            float counter = Mathf.Clamp01(-PullDir * gi.Stick.x) * (sulking ? 0.3f : 1f);
            float wrong = Mathf.Clamp01(PullDir * gi.Stick.x);
            float reel = gi.Pull;

            float take = sulking ? 0f : pullNow * (1f - counter) * 1.6f * tr.run * (surging ? 1.8f : 1f) * (1f + wrong);
            lineDist += (take - reel * reelSpeed * 0.85f * (1f - 0.55f * pullNow) * (sulking ? 0.2f : 1f) * (1f - 0.6f * wrong)) * dt;
            lineDist = Mathf.Max(0.8f, lineDist);

            float targetTension = 0.06f + pullNow * (1f - 0.75f * counter) + reel * (0.22f + pullNow * (sulking ? 0.8f : 0.45f)) - wrong * 0.12f;

            float excess = Mathf.Max(0f, targetTension - dragAt);
            if (excess > 0f) { targetTension = dragAt + excess * 0.4f; lineDist += excess * 2.5f * dt; }
            Tension = Mathf.MoveTowards(Tension, targetTension, dt * 1.2f);

            float work = pullNow * Mathf.Clamp01(Tension) * (0.25f + 0.75f * counter);
            stamina -= dt * (0.04f + 1.6f * work + reel * 0.2f * (1f - 0.7f * wrong) + (sulking ? 0.25f : 0f)) * (1f + tr.planing * 0.6f);
            if (Tension < slackTension) stamina = Mathf.Min(stamina0, stamina + dt * 0.15f * (1f - Tension / slackTension));
            Stamina01 = Mathf.Clamp01(stamina / stamina0);

            overTension = Tension > 1f && stateTime > 1f ? overTension + dt : Mathf.Max(0f, overTension - dt * 1.5f);
            hud.Fight(Tension, Stamina01, true);

            float toFish = Mathf.DeltaAngle(boat.transform.eulerAngles.y, xrOrigin.eulerAngles.y + aimOffset + pullSmooth * tr.sideDeg * runShape) * Mathf.Deg2Rad;
            platform?.Sustain(3f * Mathf.Cos(toFish) * pullNow, 5f * Mathf.Sin(toFish) * pullNow, 5f * pullSmooth * pullNow * (sulking ? 0.2f : 1f));
            slackTime = Tension < slackTension ? slackTime + dt : 0f;
            if (slackTime > 0.7f && !slackWarned) { slackWarned = true; hud.Message("Леска провисает — подматывай!", 1.6f); }
            if (slackTime <= 0f) slackWarned = false;
            if (slackTime > slackEscape) { Escape("Леска провисла — рыба сошла"); return; }

            if (Tension > 0.9f && !overWarned) { overWarned = true; hud.Message("Леска на пределе — отпусти подмотку!", 1.6f); }
            if (Tension < 0.8f) overWarned = false;

            if (lineDist > maxLine - 8f && !lineWarned) { lineWarned = true; hud.Message("Леска кончается — останови рыбу!", 1.6f); }
            if (lineDist < maxLine - 12f) lineWarned = false;
            if (lineDist > maxLine) { Escape("Рыба смотала всю леску — леска оборвалась!"); return; }

            bool idle = counter < 0.15f && reel < 0.1f;
            idleT = idle ? idleT + dt : 0f;
            if (idleT > idleGrace - 1.5f && !idleWarned) { idleWarned = true; hud.Message("Веди рыбу: РУД против рывка или подмотка!", 1.8f); }
            if (!idle) idleWarned = false;
            if (idleT > idleGrace && jumpT < 0f && rng.NextDouble() < dt * 0.35f * Mathf.Max(vigor, 0.3f)) { Escape("Рыба мотнула головой и сбросила крючок"); return; }

            wrongT = wrong > 0.5f ? wrongT + dt : 0f;
            if (wrongT > 0.5f && !wrongWarned) { wrongWarned = true; hud.Message("РУД не туда — отклоняй против рывка!", 1.6f); }
            if (wrongT > 1.5f && jumpT < 0f && rng.NextDouble() < dt * 0.3f * wrong * Mathf.Max(vigor, 0.3f)) { Escape("Рыба ушла в сторону и сбросила крючок"); return; }

            if (jumpT < 0f && !sulking && sp.jumpiness > 0f && lineDist < 18f && Stamina01 > 0.15f && rng.NextDouble() < sp.jumpiness * 0.35f * dt * vigor)
            { jumpT = 0f; jumpChecked = false; jumpSplash = 0; platform?.Pulse(-1.5f, PullDir * 3f, 0.5f, 2f, PullDir * 6f); }
            float lift = 0f;
            if (jumpT >= 0f)
            {
                jumpT += dt;
                lift = Mathf.Sin(Mathf.Clamp01(jumpT / 1.1f) * Mathf.PI) * (0.35f + 0.5f * size);
                if (!jumpChecked && jumpT > 0.55f)
                {
                    jumpChecked = true;
                    if (Tension < 0.4f && rng.NextDouble() < 0.35) { Escape("Сошла в прыжке!"); return; }
                }
                if (jumpT > 1.1f) jumpT = -1f;
            }

            var origin = Flat(xrOrigin.position);
            float baseYaw = xrOrigin.eulerAngles.y + aimOffset;
            var dir = Quaternion.Euler(0, baseYaw + pullSmooth * tr.sideDeg * runShape, 0) * Vector3.forward;
            var target = origin + dir * lineDist;

            float bodyH = HeldLength * 0.2f + 0.15f;
            if (!OpenWater(target, bodyH, 0.3f) || BlockedAlong(origin, target) >= 0f)
            {
                bool found = false;
                for (int k = 1; k <= 6 && !found; k++)
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        var t2 = origin + Quaternion.Euler(0f, sgn * 15f * k, 0f) * dir * lineDist;
                        if (OpenWater(t2, bodyH, 0.3f) && BlockedAlong(origin, t2) < 0f) { target = t2; found = true; break; }
                    }
                if (!found) { target = Flat(fishPos); lineDist = Mathf.Min(lineDist, Vector3.Distance(origin, target)); }
            }
            float spent = Mathf.Pow(tired, 2f - tr.planing);

            float depthWant = sulking ? tr.depth + 0.6f : Mathf.Lerp(tr.depth, 0f, Mathf.Pow(near01, 0.6f)) * Mathf.Lerp(1f, 0.4f, spent * near01);
            fishDepth = Mathf.MoveTowards(fishDepth, depthWant, dt * 0.4f);
            var prevFlat = Flat(fishPos);
            var flat = Vector3.Lerp(prevFlat, Flat(target), 1f - Mathf.Exp((sulking ? -0.3f : -1.2f) * dt));
            if (!OpenWater(flat, bodyH * 0.8f, 0.25f) && OpenWater(prevFlat, bodyH * 0.8f, 0.25f)) flat = prevFlat;
            else if (BlockedAlong(origin, flat) >= 0f && BlockedAlong(origin, prevFlat) < 0f) flat = prevFlat;
            flat = OutOfHull(flat, HeldLength * 0.12f + 0.12f);
            lureProbe.position = flat; float surf = lureProbe.HeightOr(0f);

            fishDepth = Mathf.Min(fishDepth, Mathf.Max(0f, surf - (LakeGround.Height(flat) + bodyH * 0.6f)));
            float y = surf - fishDepth;
            float pitch = sulking ? 25f : 0f;
            if (jumpT >= 0f)
            {
                float s = Mathf.Clamp01(jumpT / 1.1f), arc = Mathf.Sin(s * Mathf.PI);
                y = Mathf.Lerp(surf - fishDepth, surf + lift, arc); pitch = Mathf.Lerp(-55f, 50f, s);
                if (jumpSplash < 1 && s > 0.12f) { jumpSplash = 1; Ripple(flat, 1.2f); Sfx.At("splash_big", flat, 1f, 70f); }
                if (jumpSplash < 2 && s > 0.9f) { jumpSplash = 2; Ripple(flat, 1.6f); Sfx.At("splash_big", flat, 1f, 70f, 0.85f); fishDepth = 0.15f; }
            }
            fishPos = new Vector3(flat.x, y, flat.z);
            if (fishGo)
            {
                var away = (prevFlat - origin).sqrMagnitude > 0.01f ? (prevFlat - origin).normalized : dir;
                var run = Quaternion.Euler(0, pullSmooth * 55f, 0) * away;
                float dragged = Mathf.Clamp01((reel * (1f - 0.55f * pullNow) - pullNow * (1f - counter)) * 2.2f);
                var head = Vector3.Slerp(run, -away, dragged * 0.6f);
                float shake = Mathf.Sin(Time.time * 5f) * 6f * (0.4f + tr.shake) * Mathf.Max(dragged, near01 * 0.5f) * (1f - tired * 0.6f);

                var toEye = Flat(xrOrigin.position) - flat; var rightAx = Vector3.Cross(Vector3.up, head);
                float side = Vector3.Dot(rightAx, toEye) >= 0f ? 1f : -1f;
                float roll = side * (12f + 28f * spent) * near01 * (0.85f + 0.15f * Mathf.Sin(Time.time * 1.7f));
                var want = Quaternion.LookRotation(head, Vector3.up) * Quaternion.Euler(pitch, shake, roll);

                var eased = Quaternion.Slerp(fishGo.transform.rotation, want, 1f - Mathf.Exp(-2.5f * dt));
                fishGo.transform.rotation = jumpT >= 0f ? Quaternion.RotateTowards(fishGo.transform.rotation, want, 220f * dt)
                                                        : Quaternion.RotateTowards(fishGo.transform.rotation, eased, 60f * dt);
                fishGo.transform.position = fishPos;
                lurePos = fishPos + fishGo.transform.forward * (HeldMiddle + HeldLength * 0.5f);
                if (near01 > 0.6f && jumpT < 0f && rng.NextDouble() < dt * (0.4f + 1.0f * (1f - tired)) * (1f - tr.planing * 0.6f))
                { Ripple(lurePos, 0.3f + 0.3f * (1f - tired)); Sfx.At("splash_small", lurePos, 0.25f + 0.3f * (1f - tired), 30f, 1.15f); }

                bool turned = Mathf.Sign(PullDir) != Mathf.Sign(lastPull); lastPull = PullDir;
                string clip;
                float speed = 1f;
                float shakeAt = 0.55f * (1.3f - tr.shake);
                if (jumpT >= 0f) clip = "A_Fish_Jump";
                else if (sulking) { clip = "A_Fish_Idle_Loop"; speed = 0.7f; }
                else if (surging) { clip = "A_Fish_SwimFast_Loop"; speed = 1.25f; }
                else if (turned && near01 < 0.5f) { clip = PullDir < 0 ? "A_Fish_StruggleL" : "A_Fish_StruggleR"; speed = 0.75f; }
                else if (fishClip != null && fishClip.StartsWith("A_Fish_Struggle") && !ClipDone()) { clip = fishClip; speed = 0.75f; }
                else if (near01 > 0.5f)
                {
                    float thrash = (1f - tired) * 1.2f * (1f - tr.planing * 0.7f);
                    clip = Mathf.Repeat(stateTime, 4.5f) < thrash ? "A_Fish_Thrash_Loop" : dragged > shakeAt * 0.7f ? "A_Fish_HeadShake_Loop" : "A_Fish_Swim_Loop";
                    speed = Mathf.Lerp(0.85f, 0.55f, tired);
                }
                else if (dragged > shakeAt) clip = "A_Fish_HeadShake_Loop";
                else { clip = pullNow > 0.3f ? "A_Fish_SwimFast_Loop" : "A_Fish_Swim_Loop"; speed = Mathf.Lerp(0.75f, 1.15f, pullNow); }
                bool urgent = clip == "A_Fish_Jump" || clip.StartsWith("A_Fish_Struggle") || fishClip == "A_Fish_Jump";
                if (clip != fishClip && (urgent || Time.time - clipSince > 1.2f)) Play(clip, clip == "A_Fish_Jump" ? 0.2f : 0.6f);
                if (fishAnim) fishAnim.speed = Mathf.MoveTowards(fishAnim.speed, speed * (jumpT >= 0f ? 1f : waterAnimSpeed), dt * 0.8f);
            }
            else lurePos = fishPos;
            if (overTension > 1.2f) { Escape("Леска оборвалась!"); return; }

            if (lineDist < 2.0f && Stamina01 < 0.3f || lineDist < 1.2f && Stamina01 < 0.5f) { hud.Fight(0, 0, false); Enter(FishState.Caught); }
        }

        void SpawnFish()
        {
            ClearFish();
            var sp = HookedSpecies; if (!sp || !sp.prefab) return;
            fishGo = Instantiate(sp.prefab);
            float len = sp.LengthFor(HookedKg);
            fishGo.transform.localScale = Vector3.one * (len / sp.modelLength);
            MeasureFish();
            fishAnim = fishGo.GetComponent<Animator>();
            if (!fishAnim) fishAnim = fishGo.AddComponent<Animator>();
            fishAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            fishAnim.applyRootMotion = false;
            fishGo.AddComponent<FishFlex>();
            fishGo.AddComponent<FishLook>().SetWet(true);
            if (sp.animator) fishAnim.runtimeAnimatorController = sp.animator;
            fishClip = null;
        }

        void MeasureFish()
        {
            HeldLength = HookedSpecies.LengthFor(HookedKg); HeldMiddle = 0f;
            var smr = fishGo.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!smr || !smr.sharedMesh) return;
            var b = smr.sharedMesh.bounds; var st = smr.transform; float sc = st.lossyScale.x;
            var d = st.InverseTransformDirection(fishGo.transform.forward).normalized;
            float half = Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.y) * b.extents.y + Mathf.Abs(d.z) * b.extents.z;
            HeldLength = 2f * half * sc;
            HeldMiddle = Vector3.Dot(st.TransformPoint(b.center) - fishGo.transform.position, fishGo.transform.forward);
        }

        void ClearFish() { if (fishGo) Destroy(fishGo); fishGo = null; fishAnim = null; if (lipGrip) lipGrip.gameObject.SetActive(false); }

        void Play(string clip, float fade = 0.25f)
        {
            if (!fishAnim) return;
            if (fishClip == null || fade <= 0f) fishAnim.Play(clip, 0, 0f); else fishAnim.CrossFadeInFixedTime(clip, fade, 0, 0f);
            fishClip = clip; clipSince = Time.time;
        }

        bool ClipDone() => fishAnim && !fishAnim.IsInTransition(0) && fishAnim.GetCurrentAnimatorStateInfo(0).normalizedTime > 0.92f;

        void TackleSounds(GameInput gi, float dt)
        {
            if (!rod) return;
            if (!reelSrc)
            {
                reelSrc = Sfx.Loop(rod.gameObject, "reel_loop", 1f, 0.4f, 12f);
                dragSrc = Sfx.Loop(rod.gameObject, "drag_loop", 1f, 0.5f, 20f);
                lineSrc = Sfx.Loop(rod.gameObject, "line_tension_loop", 1f, 0.4f, 12f);
            }
            float reel = 0f, drag = 0f, sing = 0f;
            if (State == FishState.Waiting) reel = gi.Pull > 0.2f ? gi.Pull : 0f;
            if (State == FishState.Fighting)
            {
                lineRate = Mathf.Lerp(lineRate, (lineDist - prevLine) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-8f * dt)); prevLine = lineDist;
                reel = gi.Pull * (lineRate < 0.2f ? 1f : 0.3f);
                drag = Mathf.Clamp01(lineRate * 0.9f);
                sing = Mathf.Clamp01((Tension - 0.45f) / 0.55f);
            }
            float fx = GameSettings.Effects;
            reelSrc.volume = Mathf.MoveTowards(reelSrc.volume, reel * 0.55f * fx, dt * 5f); reelSrc.pitch = 0.7f + 0.7f * reel;
            dragSrc.volume = Mathf.MoveTowards(dragSrc.volume, drag * 0.7f * fx, dt * 6f); dragSrc.pitch = 0.8f + 0.5f * drag;
            lineSrc.volume = Mathf.MoveTowards(lineSrc.volume, sing * sing * 0.5f * fx, dt * 4f); lineSrc.pitch = 0.85f + 0.4f * Tension;
        }

        void Ripple(Vector3 p, float size)
        {
            if (!waterLife) waterLife = FindFirstObjectByType<WaterLife>();
            if (waterLife) waterLife.Ripple(p, size, 1.6f + size);
        }

        void Escape(string message)
        {
            hud.Message(message, 3f); hud.Fight(0, 0, false);
            if (State == FishState.Fighting && !Demo) session?.Lost();
            if (message.Contains("оборвалась")) { Sfx.At("line_snap", RodTip(), 0.9f, 20f); platform?.Pulse(3f, 0f, 0.6f, -2f, 0f, -2f); }
            else Sfx.At("splash_small", lurePos, 0.6f, 40f);
            if (fishGo)
            {
                var go = fishGo; fishGo = null;
                var anim = fishAnim; fishAnim = null;
                if (anim) { anim.speed = 1f; anim.CrossFadeInFixedTime("A_Fish_SwimFast_Loop", 0.4f); }
                StartCoroutine(SwimAway(go));
            }
            Enter(FishState.Aiming);
        }

        System.Collections.IEnumerator SwimAway(GameObject go)
        {
            var away = Flat(go.transform.position - xrOrigin.position).normalized;
            if (away.sqrMagnitude < 0.01f) away = go.transform.forward;
            var want = Quaternion.LookRotation(away + Vector3.down * 0.35f);
            for (float t = 0; t < 2f && go; t += Time.deltaTime)
            {
                go.transform.rotation = Quaternion.RotateTowards(go.transform.rotation, want, 120f * Time.deltaTime);
                var next = go.transform.position + go.transform.forward * Mathf.Lerp(0.6f, 2.8f, t / 1.2f) * Time.deltaTime;
                float bed = LakeGround.Height(next) + 0.12f;
                if (bed > -0.05f) break;
                next.y = Mathf.Max(next.y, bed);
                go.transform.position = next;
                yield return null;
            }
            if (go) Destroy(go);
        }

        void Catch()
        {
            var sp = HookedSpecies;
            bool first = false, record = false;
            if (!Demo)
            {
                first = CatchLog.Add(sp.key, HookedKg, out record);
                if (castSpot != null && stock.ContainsKey(castSpot)) stock[castSpot] = Mathf.Max(0, stock[castSpot] - 1); else openStock = Mathf.Max(0, openStock - 1);
                session?.Caught(sp, HookedKg);
            }
            float lenCm = sp.LengthFor(HookedKg) * 100f;
            line.enabled = false; platform?.Sustain(0, 0);
            RodToHolder();
            HoldUp();
            string extra = first ? "\nНовый вид в коллекции!" : record ? "\nЛичный рекорд!" : "";
            Sfx.Ui("catch_chime", 0.45f); if (fishGo) Sfx.At("fish_flap", fishGo.transform.position, 0.8f, 10f);
            hud.Card(sp.displayName, Demo ? $"{HookedKg:0.00} кг · {lenCm:0} см" : $"{HookedKg:0.00} кг · {lenCm:0} см\nПоймано всего: {CatchLog.Count(sp.key)}{extra}");
            platform?.Pulse(1.5f, 0f, 0.6f, 0.6f);
        }

        void HoldUp()
        {
            if (!fishGo || !lipGrip) return;
            var g = lipGrip; g.gameObject.SetActive(true);
            g.transform.SetParent(xrOrigin, false);
            float len = HeldLength;
            g.transform.localPosition = new Vector3(0.18f, Mathf.Clamp(g.Reach + len * 0.5f - 0.42f, -0.14f, -0.02f), 0.5f);

            var want = Quaternion.LookRotation(-xrOrigin.forward, xrOrigin.up);
            var have = Quaternion.LookRotation(g.Front, -g.Down);
            g.transform.rotation = want * Quaternion.Inverse(have) * g.transform.rotation;

            var rot = Quaternion.LookRotation(-g.Down, g.Across);
            var lip = rot * new Vector3(0f, -0.05f * len, HeldMiddle + 0.47f * len);
            fishGo.transform.SetParent(g.Jaw, true);
            fishGo.transform.SetPositionAndRotation(g.Jaw.position - lip, rot);
            var flex = fishGo.GetComponent<FishFlex>(); if (flex) flex.enabled = false;
            var look = fishGo.GetComponent<FishLook>(); if (look) look.SetWet(false);
            if (fishAnim) { fishAnim.speed = 1f; fishAnim.CrossFadeInFixedTime("A_Fish_Held_Loop", 0.3f); }
            g.Weigh(HookedKg);
        }

        void DrawLine()
        {
            if (!line.enabled) return;
            var a = RodTip(); var b = lurePos;
            float slack = State == FishState.Fighting ? (1f - Tension) * 0.6f : State == FishState.Casting ? 0.05f : 0.35f;
            var mid = (a + b) * 0.5f + Vector3.down * Vector3.Distance(a, b) * 0.12f * slack;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                line.SetPosition(i, (1 - t) * (1 - t) * a + 2 * (1 - t) * t * mid + t * t * b);
            }
        }

        void DrawMarker(Vector3 c, Color col)
        {
            marker.enabled = true; marker.startColor = marker.endColor = col;
            for (int i = 0; i < marker.positionCount; i++)
            {
                float a = i / (float)marker.positionCount * Mathf.PI * 2f;
                marker.SetPosition(i, c + new Vector3(Mathf.Cos(a) * 0.7f, 0.05f, Mathf.Sin(a) * 0.7f));
            }
        }
    }
}
