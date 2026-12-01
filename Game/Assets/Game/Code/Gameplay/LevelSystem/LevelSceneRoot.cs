using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Splines;

namespace Game.Gameplay
{
    [AddComponentMenu("Cedar Station/Level/Level Scene Root")]
    public sealed class LevelSceneRoot : MonoBehaviour
    {
        [SerializeField]
        private CinemachineCamera cinemachineCamera;

        [SerializeField]
        [Tooltip("Optional. The camera rail. If empty, the camera finds a spline in the level scene.")]
        private SplineContainer cameraSpline;

        public CinemachineCamera CinemachineCamera => cinemachineCamera;
        public SplineContainer CameraSpline => cameraSpline;
    }
}
