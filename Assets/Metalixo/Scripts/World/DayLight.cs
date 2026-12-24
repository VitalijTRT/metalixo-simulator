using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Metalixo
{
    /// <summary>Time of day and weather: takes the numbers of the original day cycle and drives Unity's lights, sky and fog.</summary>
    public class DayLight : MonoBehaviour
    {
        WorldRoot w; Quaternion sunTo = Quaternion.Euler(50, 30, 0); float sunI = 1, level = 1, probeAt; Color sunC = Color.white, top, hor; ParticleSystem drops; ParticleSystemRenderer dropR; int kind = -1; float[] fillBase, lampBase; ColorAdjustments grade; bool baked;
        static float F(object o) => o is float f ? f : 0; static Color C(object o) { var a = (object[])o; return new Color(F(a[0]), F(a[1]), F(a[2])).gamma; }

        public void Init(WorldRoot r)
        {
            w = r; fillBase = new float[r.skyFill.Length]; for (int i = 0; i < fillBase.Length; i++) fillBase[i] = r.skyFill[i].intensity; lampBase = new float[r.lamps.Length]; for (int i = 0; i < lampBase.Length; i++) lampBase[i] = r.lamps[i].intensity;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v.profile && v.profile.TryGet(out ColorAdjustments g)) grade = g;
            baked = LightmapSettings.lightmaps.Length > 0; if (w.skybox) RenderSettings.skybox = w.skybox = new Material(w.skybox); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        public void Set(object[] a)
        {
            var d = new Vector3(F(a[0]), F(a[1]), -F(a[2])); if (d.sqrMagnitude > .1f) sunTo = Quaternion.LookRotation(-d); sunI = F(a[3]); sunC = C(a[4]); top = C(a[5]); hor = C(a[6]); level = F(a[8]);
            int k = (int)F(a[11]); if (k != kind) { kind = k; Weather(); }
            RenderSettings.fogDensity = F(a[12]) * .55f; RenderSettings.fogColor = C(a[13]);
            if (w.skybox) { w.skybox.SetColor("_Top", top); w.skybox.SetColor("_Horizon", hor); w.skybox.SetFloat("_Cloud", F(a[7])); w.skybox.SetFloat("_Light", level); }
        }

        void Weather()
        {
            if (!drops)
            {
                var g = new GameObject("precipitation"); drops = g.AddComponent<ParticleSystem>(); drops.Stop(); dropR = g.GetComponent<ParticleSystemRenderer>(); dropR.sharedMaterial = w.particle; g.transform.SetPositionAndRotation(new Vector3(24, 11, 15), Quaternion.Euler(90, 0, 0));
                var s = drops.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(46, 27, .1f); var m = drops.main; m.maxParticles = 6000; m.simulationSpace = ParticleSystemSimulationSpace.World; m.prewarm = true;
            }
            if (kind <= 0) { drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); return; }
            var mn = drops.main; var em = drops.emission; bool snow = kind == 2; drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); mn.startSpeed = snow ? 1.1f : 10; mn.startLifetime = snow ? 9 : 1.15f; mn.startSize = snow ? .035f : .014f; mn.startColor = snow ? new Color(1, 1, 1, .9f) : new Color(.8f, .86f, .92f, .32f); em.rateOverTime = snow ? 420 : 3200;
            dropR.renderMode = snow ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch; dropR.lengthScale = 18; dropR.velocityScale = 0; var n = drops.noise; n.enabled = snow; n.strength = .35f; n.frequency = .4f; drops.Play();
        }

        void Update()
        {
            if (!w) return; float k = 1 - Mathf.Exp(-Time.deltaTime * .8f); w.sun.transform.rotation = Quaternion.Slerp(w.sun.transform.rotation, sunTo, k); w.sun.intensity = Mathf.Lerp(w.sun.intensity, sunI * .62f, k); w.sun.color = Color.Lerp(w.sun.color, sunC, k);
            for (int i = 0; i < fillBase.Length; i++) { var l = w.skyFill[i]; l.intensity = Mathf.Lerp(l.intensity, fillBase[i] * (.05f + level) * (baked ? .35f : 1), k); l.color = Color.Lerp(l.color, Color.Lerp(hor, Color.white, .4f), k); }
            for (int i = 0; i < lampBase.Length; i++) w.lamps[i].intensity = Mathf.Lerp(w.lamps[i].intensity, lampBase[i] * (1 + (1 - level) * 1.1f), k);
            float amb = (.16f + .42f * level) * (baked ? .55f : 1); RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = Color.Lerp(top, Color.white, .55f) * amb; RenderSettings.ambientEquatorColor = Color.Lerp(hor, Color.white, .5f) * (amb * .8f); RenderSettings.ambientGroundColor = new Color(.42f, .38f, .34f) * (amb * .7f);
            if (grade != null) grade.postExposure.value = Mathf.Lerp(.05f, .4f, level);
            if ((probeAt -= Time.deltaTime) < 0) { probeAt = 45; foreach (var p in w.probes) if (p && p.mode == ReflectionProbeMode.Realtime) p.RenderProbe(); }
        }
    }
}
