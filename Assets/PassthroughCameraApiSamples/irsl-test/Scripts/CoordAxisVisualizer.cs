using UnityEngine;

namespace PassthroughCameraSamples.IrslTest
{
    // Compatibility visualizer used by multiple scenes.
    public class CoordAxisVisualizer : MonoBehaviour
    {
        [SerializeField] private float m_axisLength = 0.3f;
        [SerializeField] private float m_axisRadius = 0.01f;
        [SerializeField] private float m_tipRadius = 0.025f;

        private void OnDrawGizmos()
        {
            var origin = transform.position;
            var xEnd = origin + transform.right * Mathf.Max(0f, m_axisLength);
            var yEnd = origin + transform.up * Mathf.Max(0f, m_axisLength);
            var zEnd = origin + transform.forward * Mathf.Max(0f, m_axisLength);

            var shaftRadius = Mathf.Max(0.001f, m_axisRadius);
            var tipRadius = Mathf.Max(shaftRadius, m_tipRadius);

            Gizmos.color = Color.red;
            Gizmos.DrawLine(origin, xEnd);
            Gizmos.DrawSphere(xEnd, tipRadius);

            Gizmos.color = Color.green;
            Gizmos.DrawLine(origin, yEnd);
            Gizmos.DrawSphere(yEnd, tipRadius);

            Gizmos.color = Color.blue;
            Gizmos.DrawLine(origin, zEnd);
            Gizmos.DrawSphere(zEnd, tipRadius);

            Gizmos.color = Color.white;
            Gizmos.DrawSphere(origin, shaftRadius);
        }
    }
}
