using UnityEngine;

namespace Game.Features.World
{
    /// <summary>
    /// Keeps a weather particle system (snow, rain, dust) above the camera, so a large map only
    /// simulates the flakes the player can see. The particles must simulate in world space.
    /// </summary>
    public class WeatherFollow : MonoBehaviour
    {
        [Tooltip("Height of the emitter above the camera (metres).")]
        [SerializeField] private float _height = 12f;

        private Camera _camera;

        private void LateUpdate()
        {
            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;

            if (_camera != null)
                transform.position = _camera.transform.position + Vector3.up * _height;
        }
    }
}
