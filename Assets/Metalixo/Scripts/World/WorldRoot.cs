using System;
using UnityEngine;

namespace Metalixo
{
    /// <summary>Filled in by the scene builder: everything the running game needs to find quickly.</summary>
    public class WorldRoot : MonoBehaviour
    {
        [Tooltip("Exported nodes, in the same order as in the game core")] public Transform[] nodes;
        public Material[] materials;
        public Material litOpaque, litGlass, litGlow, panel, handMaterial, fadeMaterial, textMaterial, particle;
        public Light sun;
        public Light[] skyFill, lamps;
        public ReflectionProbe[] probes;
        public Person[] people;
        public CatView cat;
        public SkinnedMeshRenderer handLeft, handRight;
        public Transform[] handBonesLeft, handBonesRight;
        public Font font, fontBold;
        public UnityEngine.UIElements.PanelSettings panelSettings;
        public UnityEngine.UIElements.StyleSheet style;
        public Material skybox;
        [Tooltip("Named look-alikes for things that appear during play")] public Template[] templates;

        [Serializable] public struct Template { public string name; public Transform source; }
    }
}
