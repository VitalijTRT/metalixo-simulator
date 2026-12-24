using System.Collections.Generic;
using UnityEngine;

namespace Metalixo
{
    /// <summary>The game's own walls and stairs, so the player moves exactly like in the original (coordinates are Unity's).</summary>
    public class WalkMap
    {
        struct Box { public float x0, x1, z0, z1; public int level; public bool on; }
        readonly List<Box> boxes = new List<Box>(); float[] ramps = new float[0], plats = new float[0];
        static float F(object o) => o is float f ? f : 0;
        static float[] A(object o) { var l = (object[])o; var r = new float[l.Length]; for (int i = 0; i < r.Length; i++) r[i] = F(l[i]); return r; }

        public void Ground(object r, object p) { ramps = A(r); plats = A(p); }

        public void Apply(object[] d)
        {
            for (int i = 0; i + 6 < d.Length; i += 7)
            {
                int k = (int)F(d[i]); while (boxes.Count <= k) boxes.Add(new Box());
                boxes[k] = new Box { x0 = F(d[i + 1]), x1 = F(d[i + 2]), z0 = -F(d[i + 4]), z1 = -F(d[i + 3]), level = (int)F(d[i + 5]), on = F(d[i + 6]) > 0 };
            }
        }

        public float Height(float x, float zUnity, float y)
        {
            float z = -zUnity;
            for (int i = 0; i + 7 < ramps.Length; i += 8) if (x >= ramps[i] && x <= ramps[i + 1] && z >= ramps[i + 2] && z <= ramps[i + 3]) return Mathf.Lerp(ramps[i + 6], ramps[i + 7], (z - ramps[i + 4]) / (ramps[i + 5] - ramps[i + 4]));
            for (int i = 0; i + 4 < plats.Length; i += 5) if (y > plats[i + 4] - .6f && x >= plats[i] && x <= plats[i + 1] && z >= plats[i + 2] && z <= plats[i + 3]) return plats[i + 4];
            return 0;
        }

        static void Push(ref float x, ref float z, Box o, float r)
        {
            float cx = Mathf.Clamp(x, o.x0, o.x1), cz = Mathf.Clamp(z, o.z0, o.z1), ex = x - cx, ez = z - cz, d2 = ex * ex + ez * ez; if (d2 >= r * r) return;
            if (d2 > 1e-9f) { float d = Mathf.Sqrt(d2), k = (r - d) / d; x += ex * k; z += ez * k; return; }
            float a = x - o.x0, b = o.x1 - x, c = z - o.z0, e = o.z1 - z, m = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, e));
            if (m == a) x = o.x0 - r; else if (m == b) x = o.x1 + r; else if (m == c) z = o.z0 - r; else z = o.z1 + r;
        }

        public Vector2 Resolve(float x, float z, float r, float y, IEnumerable<Person> people)
        {
            int level = Height(x, z, y) > .02f ? 1 : 0;
            for (int n = 0; n < 3; n++) foreach (var b in boxes) if (b.on && (b.level < 0 || b.level == level)) Push(ref x, ref z, b, r);
            if (people != null) foreach (var p in people) if (p && p.visible && Mathf.Abs(p.transform.position.y - y) < 1.2f && p.pose != "drive") { var q = p.transform.position; Push(ref x, ref z, new Box { x0 = q.x - .2f, x1 = q.x + .2f, z0 = q.z - .2f, z1 = q.z + .2f }, r); }
            return new Vector2(x, z);
        }
    }
}
