using UnityEngine;

namespace PassthroughCameraSamples.IrslTest
{
    /// <summary>
    /// Three-point calibration between tracking space and robot space.
    /// Collect three controller points in tracking space and map them to
    /// three predefined robot points.
    /// </summary>
    public class ThreePointCalibration : MonoBehaviour
    {
        [Header("Robot Reference Points (Unity coordinate convention)")]
        [SerializeField] private Vector3 m_robotPoint0 = new Vector3(0f, 0f, 0f);
        [SerializeField] private Vector3 m_robotPoint1 = new Vector3(0.2f, 0f, 0f);
        [SerializeField] private Vector3 m_robotPoint2 = new Vector3(0f, 0f, 0.2f);

        [Header("Input")]
        [Tooltip("Controller used for point collection")]
        [SerializeField] private OVRInput.Controller m_collectController = OVRInput.Controller.RTouch;

        public bool IsCollecting { get; private set; }
        public bool IsCalibrated { get; private set; }
        public string StatusText { get; private set; } = "[ThreePoint] Not calibrated";

        private readonly Vector3[] m_trackingPoints = new Vector3[3];
        private int m_pointCount;

        private Quaternion m_trackingToRobotRot = Quaternion.identity;
        private Vector3 m_trackingToRobotPos = Vector3.zero;

        public void StartCalibration()
        {
            IsCollecting = true;
            IsCalibrated = false;
            m_pointCount = 0;
            StatusText = "[ThreePoint] Collect point 1/3 (A=record, X=reset)";
        }

        public void HandleInput()
        {
            if (OVRInput.GetDown(OVRInput.RawButton.X))
            {
                StartCalibration();
                return;
            }

            if (!IsCollecting)
            {
                if (!IsCalibrated)
                    StatusText = "[ThreePoint] Press X to start calibration";
                return;
            }

            if (!OVRInput.GetDown(OVRInput.RawButton.A))
                return;

            m_trackingPoints[m_pointCount] = OVRInput.GetLocalControllerPosition(m_collectController);
            m_pointCount++;

            if (m_pointCount < 3)
            {
                StatusText = $"[ThreePoint] Collect point {m_pointCount + 1}/3 (A=record, X=reset)";
                return;
            }

            if (TrySolveCalibration(out var solveError))
            {
                IsCollecting = false;
                IsCalibrated = true;
                StatusText = "[ThreePoint] Calibrated";
                Debug.Log("[ThreePointCalibration] Calibration solved");
            }
            else
            {
                IsCollecting = true;
                IsCalibrated = false;
                m_pointCount = 0;
                StatusText = $"[ThreePoint] Failed: {solveError}. Recollect 1/3";
                Debug.LogWarning($"[ThreePointCalibration] Solve failed: {solveError}");
            }
        }

        public Pose TransformToRobot(Vector3 trackingPos, Quaternion trackingRot)
        {
            var pos = m_trackingToRobotRot * trackingPos + m_trackingToRobotPos;
            var rot = m_trackingToRobotRot * trackingRot;
            return new Pose(pos, rot);
        }

        public Vector3 RobotToTrackingPos(Vector3 robotPos)
        {
            return Quaternion.Inverse(m_trackingToRobotRot) * (robotPos - m_trackingToRobotPos);
        }

        private bool TrySolveCalibration(out string error)
        {
            var r0 = m_robotPoint0;
            var r1 = m_robotPoint1;
            var r2 = m_robotPoint2;

            if (!TryBuildBasis(m_trackingPoints[0], m_trackingPoints[1], m_trackingPoints[2], out var trackingBasis, out error))
                return false;

            if (!TryBuildBasis(r0, r1, r2, out var robotBasis, out error))
                return false;

            // R maps tracking basis vectors to robot basis vectors.
            var r = robotBasis * trackingBasis.transpose;
            m_trackingToRobotRot = RotationFromMatrix(r);
            m_trackingToRobotPos = r0 - (m_trackingToRobotRot * m_trackingPoints[0]);
            return true;
        }

        private static bool TryBuildBasis(Vector3 p0, Vector3 p1, Vector3 p2, out Matrix4x4 basis, out string error)
        {
            basis = Matrix4x4.identity;
            error = string.Empty;

            var x = p1 - p0;
            if (x.sqrMagnitude < 1e-8f)
            {
                error = "P0 and P1 are too close";
                return false;
            }
            x.Normalize();

            var v = p2 - p0;
            var z = Vector3.Cross(x, v);
            if (z.sqrMagnitude < 1e-8f)
            {
                error = "Points are collinear";
                return false;
            }
            z.Normalize();

            var y = Vector3.Cross(z, x).normalized;

            basis.SetColumn(0, new Vector4(x.x, x.y, x.z, 0f));
            basis.SetColumn(1, new Vector4(y.x, y.y, y.z, 0f));
            basis.SetColumn(2, new Vector4(z.x, z.y, z.z, 0f));
            basis.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
            return true;
        }

        private static Quaternion RotationFromMatrix(Matrix4x4 m)
        {
            var forward = new Vector3(m.m02, m.m12, m.m22);
            var up = new Vector3(m.m01, m.m11, m.m21);
            if (forward.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f)
                return Quaternion.identity;
            return Quaternion.LookRotation(forward.normalized, up.normalized);
        }
    }
}
