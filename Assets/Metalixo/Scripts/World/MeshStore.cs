using UnityEngine;

namespace Metalixo
{
    /// <summary>Holds generated meshes; binary, otherwise the file would be hundreds of megabytes of text.</summary>
    [PreferBinarySerialization] public class MeshStore : ScriptableObject { public int version; }
}
