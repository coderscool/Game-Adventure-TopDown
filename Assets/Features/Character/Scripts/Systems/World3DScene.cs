using UnityEngine;

namespace Game.Features.Character.Systems
{
    /// <summary>
    /// Put on any object of a 3D map scene. While such a scene is loaded, Player3DMode turns the game's
    /// Player into the 3D character (and back into the 2D one when a normal scene loads).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class World3DScene : MonoBehaviour
    {
    }
}
