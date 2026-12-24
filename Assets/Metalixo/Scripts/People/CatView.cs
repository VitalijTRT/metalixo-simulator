using UnityEngine;

namespace Metalixo
{
    /// <summary>Гайка. Where she goes is decided by the game; what she does there — licking, begging, hunting, being sick — is here.</summary>
    public class CatView : MonoBehaviour
    {
        public Transform[] bones; public Renderer skin; public Mesh puddleMesh; public Material puddleMaterial, mouseMaterial, ballMaterial;
        ClipPlayer player; Transform pelvis; string state = ""; float until; Vector3 pos, target; float yaw, targetYaw; bool placed; string pose = "sit"; bool walking, fast; float feedAt = -99;
        Transform ball, mouse; Vector3 ballVel, mouseFrom, mouseTo; float mouseT = -1; Vector3 offset, offsetTo;
        public StoreCat store;
        [System.NonSerialized] public System.Action<string> sound;
        [System.NonSerialized] public bool playerHasFood;

        void Awake()
        {
            player = new ClipPlayer(bones); foreach (var b in bones) if (b.name == "root") pelvis = b;
            if (!pelvis) pelvis = bones[0]; if (store) skin.enabled = false;
        }

        public void Set(Vector3 p, float y, string ps, bool walk, bool run)
        {
            if (!placed || (p - pos).sqrMagnitude > 4) { pos = p; yaw = y; placed = true; }
            target = p; targetYaw = y; pose = ps; walking = walk; fast = run;
        }

        public void Event(string e)
        {
            if (e == "feed") { feedAt = Time.time; Do("eat", 9, true); }
            else if (e == "pet") Do(pos.y > .1f ? "lie" : "rub", 5, true);
            else if (e == "meow" && !walking && pose != "sleep" && state != "eat" && state != "vomit") Do("meow", 1.6f, false);
        }

        void Do(string clip, float sec, bool loop, float speed = 1) { state = clip; until = Time.time + sec; Act(clip, .3f, loop, speed); }
        void Act(string clip, float fade, bool loop, float speed) { if (store) store.Play(clip, fade, loop, speed); else player.Play("cat_" + clip, fade, loop, speed); }

        public void Tick(float dt, Vector3 eye)
        {
            float k = 1 - Mathf.Exp(-dt * 12); pos = Vector3.Lerp(pos, target, k); yaw = Mathf.LerpAngle(yaw, targetYaw, 1 - Mathf.Exp(-dt * 9));
            var flat = eye; flat.y = pos.y; float dist = Vector3.Distance(flat, pos);
            if (walking) { offsetTo = Vector3.zero; if (state != (fast ? "run" : "walk")) { state = fast ? "run" : "walk"; Act(state, .2f, true, fast ? 1.1f : 1); } }
            else if (state == "walk" || state == "run" || Time.time > until) Next(dist);
            offset = Vector3.MoveTowards(offset, offsetTo, dt * 1.6f);
            transform.SetPositionAndRotation(pos + offset, Quaternion.Euler(0, yaw, 0));
            if (!store) { player.Update(dt, true, 0); pelvis.localPosition = player.RootPosition; }
            Toys(dt);
        }

        void Next(float dist)
        {
            string was = state; offsetTo = Vector3.zero; float r = Random.value;
            if (pose == "sleep") { Do(r < .85f ? "sleep" : "stretch", r < .85f ? 14 : 3, r < .85f); return; }
            if (pose == "eat") { Do("eat", 4, true); return; }
            if (was == "eat" && Time.time - feedAt < 14 && r < .35f) { Do("vomit", Clip.Load("cat_vomit").length, false); sound?.Invoke("vomit"); Invoke(nameof(Puddle), 2.1f); return; }
            if (dist < 1.7f)
            {
                if (playerHasFood && r < .7f) { Do("beg", 5, true); if (Random.value < .6f) sound?.Invoke("meow"); return; }
                if (r < .45f) { yaw = targetYaw; Do("rub", 5, true); sound?.Invoke("purr"); return; }
                if (r < .6f) { Do("beg", 3.5f, true); return; }
            }
            if (r < .16f) { StartBall(); return; }
            if (r < .30f) { StartMouse(); return; }
            if (r < .48f) Do("lick", 6, true);
            else if (r < .56f) Do("scratch", 3, true);
            else if (r < .64f) Do("stretch", 3, false);
            else if (r < .76f) Do("lie", 9, true);
            else if (r < .84f) Do("idle", 5, true);
            else Do("sit", 7, true);
        }

        void Puddle()
        {
            var g = new GameObject("puddle"); g.AddComponent<MeshFilter>().sharedMesh = puddleMesh; g.AddComponent<MeshRenderer>().sharedMaterial = puddleMaterial;
            g.transform.SetPositionAndRotation(transform.position + transform.forward * .3f + Vector3.up * .006f, Quaternion.Euler(0, Random.value * 360, 0)); Destroy(g, 60);
        }

        static Transform Toy(ref Transform t, PrimitiveType type, Vector3 scale, Material m, string n)
        {
            if (t) { t.gameObject.SetActive(true); return t; }
            var g = GameObject.CreatePrimitive(type); g.name = n; Destroy(g.GetComponent<Collider>()); g.transform.localScale = scale; if (m) g.GetComponent<MeshRenderer>().sharedMaterial = m; return t = g.transform;
        }

        void StartBall() { if (pos.y > .1f) { Do("lick", 5, true); return; } Toy(ref ball, PrimitiveType.Sphere, Vector3.one * .055f, ballMaterial, "ball"); ball.position = transform.position + transform.forward * .26f + Vector3.up * .028f; ballVel = Vector3.zero; Do("play", 8, true); }

        void StartMouse()
        {
            if (pos.y > .1f) { Do("sit", 5, true); return; }
            Toy(ref mouse, PrimitiveType.Capsule, new Vector3(.035f, .038f, .035f), mouseMaterial, "mouse");
            mouseFrom = transform.position + transform.forward * 1.1f - transform.right * .5f; mouseTo = transform.position + transform.forward * .62f; mouseT = 0; Do("pounce", Clip.Load("cat_pounce").length, false);
        }

        void Toys(float dt)
        {
            if (ball && ball.gameObject.activeSelf)
            {
                if (state != "play") { if (Time.time > until + 6) ball.gameObject.SetActive(false); }
                else if (Random.value < dt * 1.4f) { var c = transform.position + transform.forward * .27f; ballVel = (c - ball.position) * 2 + new Vector3(Random.Range(-.35f, .35f), 0, Random.Range(-.35f, .35f)); }
                ballVel *= Mathf.Exp(-dt * 1.8f); ballVel.y = 0; ball.position += ballVel * dt; ball.Rotate(new Vector3(ballVel.z, 0, -ballVel.x) * (dt * 2000), Space.World);
            }
            if (mouse && mouseT >= 0)
            {
                mouseT += dt; var c = Clip.Load("cat_pounce"); float hit = c.length * .55f; float u = Mathf.Clamp01(mouseT / hit); var p = Vector3.Lerp(mouseFrom, mouseTo, u); p.y = transform.position.y + .018f + Mathf.Abs(Mathf.Sin(mouseT * 24)) * .006f * (u < 1 ? 1 : 0);
                var d = mouseTo - mouseFrom; d.y = 0; mouse.SetPositionAndRotation(p, Quaternion.LookRotation(d) * Quaternion.Euler(90, 0, 0));
                if (u >= 1 && mouseT - dt < hit) { sound?.Invoke("squeak"); offsetTo = transform.forward * .32f; }
                if (mouseT > c.length + 1) { mouseT = -1; mouse.gameObject.SetActive(false); offsetTo = Vector3.zero; Do("eat", 5, true); }
            }
        }
    }
}
