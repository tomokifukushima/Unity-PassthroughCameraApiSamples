using System;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.IrslTest
{
    // Lightweight compatibility component so legacy scenes keep valid script bindings.
    public class RosRobotVisualizer : MonoBehaviour
    {
        [Serializable]
        private class TrackedJoint
        {
            public string linkFrameName;
            public string jointName;
            public float maxTorque = 400f;
        }

        [SerializeField] private string m_rosBridgeUrl = "ws://133.15.97.58:9090";
        [SerializeField] private string m_jointStateTopic = "/divided_robot/joint_states";
        [SerializeField] private string m_robotBaseFrame = "LINK_0";
        [SerializeField] private List<TrackedJoint> m_trackedJoints = new List<TrackedJoint>();
        [SerializeField] private float m_sphereRadius = 0.02f;
        [SerializeField] private CalibrationManager m_calibrationManager;

        [SerializeField] private List<GameObject> m_spheres = new List<GameObject>();
        [SerializeField] private List<Material> m_materials = new List<Material>();
        [SerializeField] private bool m_isConnected = false;

        private void Reset()
        {
            if (m_trackedJoints.Count == 0)
            {
                for (int i = 0; i <= 6; i++)
                {
                    m_trackedJoints.Add(new TrackedJoint
                    {
                        linkFrameName = $"LINK_{i}",
                        jointName = $"LINK_{i}",
                        maxTorque = 400f,
                    });
                }
            }
        }

        private void Update()
        {
            // Keep component non-destructive: if no runtime spheres were assigned,
            // draw simple debug gizmos instead of creating scene objects.
            if (m_spheres == null || m_spheres.Count == 0)
                return;

            foreach (var sphere in m_spheres)
            {
                if (sphere == null)
                    continue;

                sphere.transform.localScale = Vector3.one * Mathf.Max(0.001f, m_sphereRadius * 2f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.75f, 0.15f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.001f, m_sphereRadius));

            if (m_trackedJoints == null)
                return;

            var offset = transform.up * Mathf.Max(0.03f, m_sphereRadius * 1.5f);
            for (int i = 0; i < m_trackedJoints.Count; i++)
            {
                var p = transform.position + offset + transform.right * (i * 0.025f);
                Gizmos.DrawSphere(p, Mathf.Max(0.003f, m_sphereRadius * 0.2f));
            }
        }
    }
}
