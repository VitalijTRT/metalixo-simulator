using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Metalixo
{
    /// <summary>Лёня himself: head, walking, crouching, jumping, hands, laser and the panel in front of him.</summary>
    public class PlayerRig : MonoBehaviour
    {
        public Camera cam; public Transform space;     // space = tracking origin
        [System.NonSerialized] public bool vr, modal, press, driving, title = true; [System.NonSerialized] public WorldRoot world; [System.NonSerialized] public WalkMap map; [System.NonSerialized] public UiView ui; [System.NonSerialized] public GameCore core; [System.NonSerialized] public SoundView sound;
        [System.NonSerialized] public float speedMul = 1, drunk, sensitivity = 1, fov = 70; [System.NonSerialized] public Transform forklift, bottleModel; [System.NonSerialized] public bool hasBottle; [System.NonSerialized] public Person talkTo; [System.NonSerialized] public Transform held;
        /// <summary>Set from the game's own pause menu.</summary>
        [System.NonSerialized] public string turnMode = "30"; [System.NonSerialized] public bool byHand, autoHeight = true; float lift, low, hop, hopV; bool crouch, flick, hopped, crouched, centred; Pad holder; public bool Crouched => crouch;
        public readonly Pad left = new Pad(XRNode.LeftHand), right = new Pad(XRNode.RightHand); HandView hl, hr;
        Vector3 feet = new Vector3(3.75f, 0, -9.2f), home = new Vector3(3.75f, 0, -9.2f); float homeYaw = 100; float yaw, pitch, eye = 1.66f, eyeWant = 1.66f, bob, snapWait; Vector2 vel; bool run, wasDriving, pedal, horn; float driveLook, t; Vector3 lastFork; float lastForkYaw;
        Transform panel; MeshRenderer panelR; Vector3 panelPos; Quaternion panelRot = Quaternion.identity; float panelW = 2; bool panelFixed; LineRenderer laser; Transform dot; Pad pointer; bool onUi; int uiHand = 1; float drinkT; Quaternion grab0; bool grabbing; Pad grabPad; float turned;
        public Vector3 Feet => feet; public Vector3 Velocity => new Vector3(vel.x, 0, vel.y); public Transform Head => cam.transform; public bool PanelHot => onUi; public float Yaw => cam.transform.eulerAngles.y; public float Pitch { get { float p = cam.transform.eulerAngles.x; return p > 180 ? p - 360 : p; } }

        public void Init(RenderTexture rt)
        {
            hl = new HandView(world.handLeft, world.handBonesLeft); hr = new HandView(world.handRight, world.handBonesRight); hl.Show(false); hr.Show(false);
            vr = Headset.On; holder = right;
            if (vr)
            {
                Headset.Floor(); cam.transform.localPosition = new Vector3(0, 1.62f, 0); cam.transform.localRotation = Quaternion.identity; HeadPose();
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Panel"; panel = q.transform; panelR = q.GetComponent<MeshRenderer>(); panelR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; panelR.sharedMaterial = new Material(world.panel) { mainTexture = rt };
                var g = new GameObject("laser"); laser = g.AddComponent<LineRenderer>(); laser.positionCount = 2; laser.startWidth = .004f; laser.endWidth = .0015f; laser.sharedMaterial = world.fadeMaterial; laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; laser.useWorldSpace = true;
                dot = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform; Destroy(dot.GetComponent<Collider>()); dot.localScale = Vector3.one * .012f; dot.GetComponent<MeshRenderer>().sharedMaterial = world.fadeMaterial; pointer = right; hl.Show(true); hr.Show(true);
            }
            ui.root.EnableInClassList("vr", vr); ui.Cross(!vr);
        }

        void OnEnable() => Application.onBeforeRender += Late; void OnDisable() => Application.onBeforeRender -= Late;
        void Late() { if (vr && hl != null) { HeadPose(); left.Pose(); right.Pose(); Hands(0); } }

        void HeadPose() { if (Headset.Head(out var p, out var q)) { cam.transform.localPosition = p; cam.transform.localRotation = q; } }

        /// <summary>Stand Лёня at the player's real eye level; someone sitting on a chair is raised to standing height.</summary>
        void Height() { float h = cam.transform.localPosition.y; lift = autoHeight && h < 1.38f ? 1.62f - h : h < .4f ? 1.62f : 0; }
        public void Recentre() { if (!vr) return; Headset.Floor(); crouch = false; low = 0; Height(); panelFixed = false; panelPos = Vector3.zero; if (!driving) PutHead(feet); else wasDriving = false; }

        public void Teleport(Vector3 eyePos, Vector3 look)
        {
            float y = map.Height(eyePos.x, eyePos.z, eyePos.y - 1.36f); var d = look - eyePos; float to = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            feet = home = new Vector3(eyePos.x, y, eyePos.z); homeYaw = to; vel = Vector2.zero;
            if (vr) { space.rotation = Quaternion.Euler(0, to - cam.transform.localEulerAngles.y, 0); PutHead(feet); }
            else { yaw = to; pitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg; eyeWant = eye = Mathf.Clamp(eyePos.y - y, .9f, 2.2f); }
            panelFixed = false; panelPos = Vector3.zero;
        }

        void PutHead(Vector3 f) { var h = space.rotation * cam.transform.localPosition; space.position = new Vector3(f.x - h.x, f.y + lift + low + hop, f.z - h.z); }

        public void Kick(float p) { if (!vr) pitch -= p * Mathf.Rad2Deg; }

        /// <summary>Before the game step: read controls and move.</summary>
        public void Tick(float dt)
        {
            t += dt; bool can = !modal && !title;
            if (vr) { HeadPose(); left.Poll(); right.Poll(); if (title) { feet = home; if (t < 4) Height(); if (t < 2.5f) { space.rotation = Quaternion.Euler(0, homeYaw - cam.transform.localEulerAngles.y, 0); panelFixed = false; } PutHead(home); } }
            if (driving) Drive(dt); else { if (wasDriving) { wasDriving = false; core.Command("key", "KeyW", false); } Walk(dt, can && !press); }
            if (vr) VrButtons(dt); else DeskButtons();
            if (vr) { Hands(dt); Panel(dt); Laser(); Drink(dt); if (press) Sheet(); else grabbing = false; } else DeskPointer();
            if (held && vr) { held.position = space.TransformPoint(holder.pos) + space.rotation * holder.rot * new Vector3(0, -.06f, .05f); held.rotation = Quaternion.Euler(0, (space.rotation * holder.rot).eulerAngles.y, 0); }
        }

        void Walk(float dt, bool can)
        {
            Vector2 m = Vector2.zero; float speed = (crouch && vr ? .75f : run ? 2.6f : 1.45f) * speedMul;
            if (can)
            {
                if (vr) { m = left.stick.magnitude > .18f ? left.stick : Vector2.zero; if (left.ClickDown) { run = !run; crouch = false; } Body(); }
                else { m = new Vector2((Desk.Held("KeyD") || Desk.Held("ArrowRight") ? 1 : 0) - (Desk.Held("KeyA") || Desk.Held("ArrowLeft") ? 1 : 0), (Desk.Held("KeyW") || Desk.Held("ArrowUp") ? 1 : 0) - (Desk.Held("KeyS") || Desk.Held("ArrowDown") ? 1 : 0)); speed = (Desk.Run ? 3 : 1.35f) * speedMul; if (m.sqrMagnitude > 0) eyeWant = 1.66f; }
            }
            if (m.magnitude > 1) m.Normalize(); if (m == Vector2.zero && vr && run && left.stick.magnitude < .1f && vel.magnitude < .05f) run = false;
            if (!vr && can) { var l = Desk.Look * (.11f * sensitivity); yaw += l.x; pitch = Mathf.Clamp(pitch - l.y, -83, 83); if (drunk > .05f) yaw += Mathf.Sin(t * .37f) * .05f * drunk * (60 * dt); }
            if (!vr && talkTo && modal) { var d = talkTo.HeadPos - cam.transform.position; yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-5 * dt)); pitch = Mathf.Lerp(pitch, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + 5, 1 - Mathf.Exp(-5 * dt)); }
            if (drunk > .05f && m.sqrMagnitude > 0) m.x += Mathf.Sin(t * .9f) * .45f * drunk * drunk;
            float h = (vr ? byHand && left.valid ? Flat(space.rotation * left.aim) : Flat(cam.transform.rotation) : yaw) * Mathf.Deg2Rad; var w = new Vector2(m.x * Mathf.Cos(h) + m.y * Mathf.Sin(h), -m.x * Mathf.Sin(h) + m.y * Mathf.Cos(h)) * speed;
            vel = Vector2.Lerp(vel, w, 1 - Mathf.Exp(-(m.sqrMagnitude > 0 ? 9 : 12) * dt));
            if (vr && !title) { var hp = cam.transform.position; feet.x = hp.x; feet.z = hp.z; }
            var before = new Vector2(feet.x, feet.z); var r = map.Resolve(feet.x + vel.x * dt, feet.z + vel.y * dt, .24f, feet.y, world.people); feet.x = r.x; feet.z = r.y; float y = map.Height(feet.x, feet.z, feet.y); feet.y = Mathf.Lerp(feet.y, y, 1 - Mathf.Exp(-14 * dt));
            float moved = (r - before).magnitude; if (vel.magnitude > .3f) sound.Steps(Mathf.Min(moved, .2f), feet.z > .4f);
            if (vr)
            {
                float tall = cam.transform.localPosition.y + lift; low = Mathf.Lerp(low, crouch ? Mathf.Min(0, .95f - tall) : 0, 1 - Mathf.Exp(-10 * dt)); if (hopV != 0 || hop > 0) { hop += hopV * dt; hopV -= 9.8f * dt; if (hop <= 0) { hop = 0; hopV = 0; sound.Steps(.8f, feet.z > .4f); left.Buzz(.3f, .05f); right.Buzz(.3f, .05f); } }
                PutHead(feet); snapWait -= dt; float sx = Mathf.Abs(right.stick.x) > Mathf.Abs(right.stick.y) ? right.stick.x : 0;
                if (can || press)
                {
                    if (turnMode == "smooth") { if (Mathf.Abs(sx) > .2f) Turn(sx * 110 * dt); }
                    else if (Mathf.Abs(sx) < .4f) snapWait = 0; else if (snapWait <= 0) { snapWait = 99; Turn(Mathf.Sign(sx) * (turnMode == "45" ? 45 : 30)); }
                }
            }
            else
            {
                eye = Mathf.Lerp(eye, eyeWant, 1 - Mathf.Exp(-6 * dt)); bob += moved * 5.2f; float b = Mathf.Min(1, vel.magnitude / 1.35f);
                cam.transform.SetPositionAndRotation(feet + Vector3.up * (eye + Mathf.Sin(bob) * .018f * b - drunk * .06f), Quaternion.Euler(pitch + Mathf.Sin(t * .53f) * 1.1f * drunk, yaw, Mathf.Sin(t * .71f) * 3.4f * drunk)); cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, modal && talkTo ? 46 : press ? 60 : Mathf.Clamp(fov, 50, 100), 1 - Mathf.Exp(-5 * dt));
            }
        }

        void Turn(float a) { space.rotation = Quaternion.Euler(0, space.eulerAngles.y + a, 0); PutHead(feet); }
        static float Flat(Quaternion q) { var f = q * Vector3.forward; if (Mathf.Abs(f.y) > .92f) f = q * (f.y > 0 ? Vector3.down : Vector3.up); return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }

        /// <summary>Right stick up = jump, down (or pressed) = crouch and back.</summary>
        void Body()
        {
            float y = right.stick.y; bool steep = Mathf.Abs(y) > .8f && Mathf.Abs(right.stick.x) < .5f; bool up = steep && y > 0 && !flick, down = steep && y < 0 && !flick || right.ClickDown; if (steep) flick = true; else if (Mathf.Abs(y) < .4f) flick = false;
            if (down) { crouch = !crouch; run = false; crouched = true; right.Buzz(.2f, .03f); }
            else if (up) { if (crouch) crouch = false; else if (hop <= 0 && hopV == 0) { hopV = 2.7f; hopped = true; } }
            if (hopped && crouched) { hopped = crouched = false; if (!centred) { centred = true; core.Command("gym"); } }
        }

        void Drive(float dt)
        {
            if (!forklift) return; float fy = Quaternion.LookRotation(Vector3.ProjectOnPlane(forklift.rotation * Vector3.back, Vector3.up)).eulerAngles.y; var seat = forklift.TransformPoint(new Vector3(0, 1.95f, .32f));
            if (!wasDriving) { wasDriving = true; crouch = false; low = hop = hopV = 0; driveLook = 0; pitch = 7; if (vr) { space.rotation = Quaternion.Euler(0, fy - cam.transform.localEulerAngles.y, 0); space.position += seat - cam.transform.position; } }
            else if (vr) { float dy = Mathf.DeltaAngle(lastForkYaw, fy); space.RotateAround(lastFork, Vector3.up, dy); space.position += forklift.position - lastFork; }
            lastFork = forklift.position; lastForkYaw = fy; feet = forklift.position;
            if (!vr) { if (!modal) { var l = Desk.Look * (.11f * sensitivity); driveLook = Mathf.Clamp(driveLook + l.x, -140, 140); pitch = Mathf.Clamp(pitch - l.y, -45, 68); } yaw = fy + driveLook; cam.transform.SetPositionAndRotation(seat, Quaternion.Euler(pitch, yaw, 0)); }
        }

        void Key(string k) { core.Command("key", k, true); core.Command("key", k, false); }

        void DeskButtons()
        {
            if (title) { if (Desk.Down("Space") || Desk.Down("Enter")) ui.click?.Invoke("begin"); return; }
            foreach (var k in Desk.Keys) { if (Desk.Down(k)) core.Command("key", k, true); if (Desk.Up(k)) core.Command("key", k, false); }
        }

        void DeskPointer()
        {
            bool free = modal || press || title; Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free; ui.Cross(!free);
            if (!free) { ui.Leave(); if (Desk.Click) Key("KeyE"); return; }
            var c = Desk.Cursor; var p = UnityEngine.UIElements.RuntimePanelUtils.ScreenToPanel(ui.root.panel, new Vector2(c.x, Screen.height - c.y)); ui.Hover(p, out _); if (Desk.Click) ui.Press(); if (Desk.ClickUp) ui.Release(); ui.Scroll(-Desk.Wheel * 60);
        }

        /// <summary>Every button of both controllers. What a button does depends on where Лёня is.</summary>
        void VrButtons(float dt)
        {
            if (title) return; if (left.MenuDown) { Key("Escape"); return; }
            if (driving)
            {
                if (modal) { if (right.BDown) Key("Escape"); return; }
                if (right.ADown) Key("KeyR"); if (left.ADown) Key("KeyL"); if (left.BDown) Key("KeyE"); if (right.b != horn) { horn = right.b; core.Command("key", "KeyH", horn); }
                return;
            }
            if (press)
            {
                if (left.ADown) Key("KeyR"); if (left.BDown) Key("KeyT"); if (right.ADown) core.Command("piece"); if (right.BDown) Key("Escape"); if (left.ClickDown) Key("KeyQ");
                bool p = left.TriggerHeld; if (p != pedal) { pedal = p; core.Command("key", "Space", p); left.Buzz(.3f, .04f); } return;
            }
            if (pedal) { pedal = false; core.Command("key", "Space", false); }
            if (modal) { if (right.BDown || left.BDown) Key("Escape"); return; }
            if (right.ADown) Key("Tab"); if (left.ADown) Key("KeyJ"); if (left.BDown) Key("KeyQ"); if (right.BDown && !hasBottle && !held) core.Command("sip");
        }

        void Hands(float dt)
        {
            hl.Show(left.valid); hr.Show(right.valid); hl.Pose(space.TransformPoint(left.pos), space.rotation * left.rot, left.trigger, left.grip, left.a || left.b, dt); hr.Pose(space.TransformPoint(right.pos), space.rotation * right.rot, right.trigger, right.grip, right.a || right.b, dt);
        }

        /// <summary>The panel follows the gaze lazily; when something needs an answer it stops and waits.</summary>
        void Panel(float dt)
        {
            var h = cam.transform; bool ask = modal || press || title; float hy = h.eulerAngles.y;
            if (ask && !panelFixed)
            {
                panelFixed = true; float off = press ? 40 : 0, dist = press ? 1.35f : 1.5f; panelW = press ? 1.75f : 2.05f; var q = Quaternion.Euler(0, hy + off, 0);
                panelPos = h.position + q * new Vector3(0, press ? -.22f : -.08f, dist); panelRot = Quaternion.Euler(press ? 10 : 2, hy + off, 0);
            }
            else if (!ask)
            {
                panelFixed = false; panelW = 1.95f; float py = panelRot.eulerAngles.y, d = Mathf.DeltaAngle(py, hy); if (Mathf.Abs(d) > 14 || vel.magnitude > .3f || driving) py = Mathf.LerpAngle(py, hy, 1 - Mathf.Exp(-dt * 5));
                panelRot = Quaternion.Euler(4, py, 0); var want = h.position + Quaternion.Euler(0, py, 0) * new Vector3(0, -.12f, 1.75f); panelPos = panelPos == Vector3.zero ? want : Vector3.Lerp(panelPos, want, 1 - Mathf.Exp(-dt * 12));
            }
            panel.SetPositionAndRotation(panelPos, panelRot); panel.localScale = new Vector3(panelW, panelW * 9 / 16, 1);
        }

        Ray Aim(Pad p) => new Ray(space.TransformPoint(p.aimPos), space.rotation * p.aim * Vector3.forward);

        void Laser()
        {
            if (right.TriggerDown) { pointer = right; uiHand = 1; } else if (left.TriggerDown && !press) { pointer = left; uiHand = 0; }
            var r = Aim(pointer); bool ask = modal || press || title; onUi = false; bool hot = false; var plane = new Plane(panel.forward, panel.position); float len = 0;
            if (ask && plane.Raycast(r, out var d) && d < 5)
            {
                var l = panel.InverseTransformPoint(r.GetPoint(d)); if (Mathf.Abs(l.x) < .5f && Mathf.Abs(l.y) < .5f) { hot = ui.Hover(new Vector2((l.x + .5f) * 1600, (.5f - l.y) * 900), out var on); onUi = on || modal || title; if (onUi) { len = d; dot.position = r.GetPoint(d - .004f); } }
            }
            var hand = hoverHand == 0 ? left : right; bool aimAt = !ask && !driving && !held && hoverHand >= 0; if (aimAt) { r = Aim(hand); len = Mathf.Max(.05f, Vector3.Dot(hoverPoint - r.origin, r.direction)); }
            if (!onUi) ui.Leave(); bool show = onUi || aimAt && len > .12f; laser.enabled = show; dot.gameObject.SetActive(onUi); if (show) { laser.SetPosition(0, r.origin); laser.SetPosition(1, r.GetPoint(len)); }
            if (pointer.TriggerDown || ask && !press && pointer == right && right.ADown) { if (hot && ui.Press()) pointer.Buzz(.35f, .03f); else if (!onUi && !modal && !title && hoverHand >= 0) { holder = hand; core.Command("use"); hand.Buzz(.5f, .05f); } }
            if (pointer.TriggerUp || ask && !pointer.TriggerHeld && !right.a) ui.Release(); if (ask) ui.Scroll(-right.stick.y * 9);
            if (modal || title || press || driving) return;
            if (!held && hoverHand >= 0 && hoverTake && hand.GripDown) { holder = hand; core.Command("use"); hand.Buzz(.6f, .06f); }
            else if (held && (holder.GripUp || holder.TriggerDown && !holder.GripHeld)) { var v = space.rotation * holder.vel * 1.25f; core.Command("drop", v.x, v.y, -v.z); held = null; }
        }
        [System.NonSerialized] public int hoverHand = -1; [System.NonSerialized] public Vector3 hoverPoint; [System.NonSerialized] public bool hoverTake;

        void Drink(float dt)
        {
            if (!bottleModel) return; bool on = right.b && hasBottle && !driving && !modal && !title; if (bottleModel.gameObject.activeSelf != on) bottleModel.gameObject.SetActive(on); if (!on) { drinkT = 0; return; }
            bottleModel.SetPositionAndRotation(space.TransformPoint(right.pos) + space.rotation * right.rot * new Vector3(0, -.02f, -.06f), space.rotation * right.rot * Quaternion.Euler(75, 0, 0)); var neck = bottleModel.position + bottleModel.up * .24f; var mouth = cam.transform.position + cam.transform.rotation * new Vector3(0, -.09f, .07f);
            if (Vector3.Distance(neck, mouth) < .17f && bottleModel.up.y < .15f) { drinkT += dt; if (drinkT > .7f) { drinkT = -.9f; core.Command("sip"); right.Buzz(.4f, .25f); } } else drinkT = Mathf.Min(0, drinkT);
        }

        /// <summary>Grab the sheet and twist the wrist: over the bend line = flip, sideways = turn round.</summary>
        void Sheet()
        {
            if (!grabbing)
            {
                foreach (var p in new[] { left, right }) if (p.GripDown) { var w = space.TransformPoint(p.pos); if (Mathf.Abs(w.z + 8.7f) < 1.2f && w.y > .45f && w.y < 1.7f) { grabbing = true; grabPad = p; grab0 = p.rot; turned = 0; p.Buzz(.5f, .05f); } }
                return;
            }
            if (!grabPad.GripHeld) { grabbing = false; return; }
            var q = space.rotation * grabPad.rot * Quaternion.Inverse(space.rotation * grab0); q.ToAngleAxis(out var a, out var ax); if (a > 180) { a = 360 - a; ax = -ax; } if (a < 62) return;
            grabbing = false; grabPad.Buzz(.9f, .1f); Key(Mathf.Abs(ax.y) > .7f ? "KeyR" : "KeyT");
        }

        /// <summary>Rays for the game's own picking, in its coordinates.</summary>
        public int Rays(double[] n, int i)
        {
            void Put(Ray r, float pad, float touch) { n[i++] = r.origin.x; n[i++] = r.origin.y; n[i++] = -r.origin.z; n[i++] = r.direction.x; n[i++] = r.direction.y; n[i++] = -r.direction.z; n[i++] = pad; n[i++] = touch; }
            if (title || modal || driving) return 0; if (!vr) { Put(new Ray(cam.transform.position, cam.transform.forward), .05f, 0); return 1; }
            if (press) return 0; Put(Aim(left), .06f, .07f); Put(Aim(right), .06f, .07f); return 2;
        }

        public Vector3 HoldPoint => vr ? space.TransformPoint(holder.pos) + Vector3.down * .12f : cam.transform.position + cam.transform.forward * .75f + Vector3.down * .35f;
        public float[] DriveAxes() => new[] { Mathf.Abs(left.stick.y) > .15f ? left.stick.y : 0, Mathf.Abs(left.stick.x) > .12f ? -left.stick.x : 0, left.GripHeld ? 1 : 0, right.stick.y > .5f ? 1 : 0, right.stick.y < -.5f ? 1 : 0 };
    }

}
