// Copyright (c) Meta Platforms, Inc. and affiliates.

using System;
using System.Collections;
using System.Globalization;
using NativeWebSocket;
using UnityEngine;

namespace PassthroughCameraSamples.IrslTest
{
    /// <summary>
    /// Quest コントローラの Pose と Joy めErosbridge 経由で ROS 1 トピチE��に配信する、E
    ///
    /// トピチE��:
    ///   /quest/right_controller/pose  geometry_msgs/PoseStamped
    ///   /quest/left_controller/pose   geometry_msgs/PoseStamped
    ///   /quest/right_controller/joy   sensor_msgs/Joy
    ///   /quest/left_controller/joy    sensor_msgs/Joy
    ///
    /// Joy axes  : [thumbstick_x, thumbstick_y, index_trigger, hand_trigger]
    /// Joy buttons: [A(X), B(Y), thumbstick_click, menu(left only)]
    ///
    /// 座標系: ROS 規紁E(右手系 Z-up, X剁EY左)、E
    ///   固定変換 (Unity Y-up 左手系 ↁEROS Z-up 右手系) を常に適用したぁE��で
    ///   CalibrationManager による動的補正�E�E点キャリブ等）を重�Eる、E
    ///   3点キャリブ�E Robot Point は Unity 座標規紁E(Y-up) で設定すること、E
    /// </summary>
    public class RosControllerPublisher : MonoBehaviour
    {
        [Header("ROS Bridge")]
        [Tooltip("侁E ws://133.15.97.117:9090")]
        [SerializeField] private string m_rosBridgeUrl = "ws://133.15.97.78:9090";
        [SerializeField] private string m_frameId = "LINK_0";

        [Header("Publish Settings")]
        [Range(1, 90)]
        [SerializeField] private int m_publishRateHz = 30;

        [Header("Legacy Compatibility")]
        [Tooltip("旧仕様互換: Markerキャリブ済み右コントローラPoseを追加配信する")]
        [SerializeField] private bool m_publishLegacyCalibratedPose = true;
        [Tooltip("旧仕様互換トピック")]
        [SerializeField] private string m_calibratedPoseTopic = "/quest/right_controller/calibrated_pose";
        [Tooltip("Step4(操作モード)かつEE固定完了中にも calibrated_pose を配信する")]
        [SerializeField] private bool m_publishCalibratedPoseInStep4 = true;

        [Header("3-Axis Test Log")]
        [Tooltip("Enable 3-axis test log for right controller")]
        [SerializeField] private bool m_enableAxisTestLog = false;
        [Tooltip("Minimum interval for 3-axis test log output (seconds)")]
        [SerializeField] private float m_axisLogIntervalSec = 0.4f;
        [Tooltip("Only output axis test log when moved beyond this distance")]
        [SerializeField] private float m_axisLogMoveThreshold = 0.02f;

        private WebSocket m_webSocket;
        private bool m_isConnected = false;
        private int m_seqRightPose = 0;
        private int m_seqLeftPose = 0;
        private int m_seqCalibratedPose = 0;
        private float m_nextPublishTime = 0f;
        private string m_debugStatus = "Not started";
        private int m_publishCount = 0;
        private float m_nextCalibStatusTime = 0f;
        private float m_nextAxisLogTime = 0f;
        private Vector3 m_prevRightRawPos;
        private bool m_hasPrevRightRawPos = false;

        [Header("Calibration")]
        [Tooltip("CalibrationManager をアタチE��した GameObject を割り当てめE(省略可)")]
        [SerializeField] private CalibrationManager m_calibrationManager;
        [SerializeField] private EeCalibrationFlowController m_eeFlow;
        [SerializeField] private EeReferenceCalibration m_eeReference;

        // JointState 購読用
        [Header("Subscribe: JointState")]
        [SerializeField] private string m_jointStateTopic = "/divided_robot/joint_states";
        private string[] m_jointNames = new string[0];
        private float[] m_jointPositions = new float[0];
        private float m_lastJointReceiveTime = -999f;
        private int m_jointLogCount = 0;

        [Header("Subscribe: Force Feedback Scalar")]
        [Tooltip("従来モデル(test1-3)の外力スカラー")]
        [SerializeField] private string m_forceFeedbackScalarTopic = "/quest/force_feedback/scalar";
        [Tooltip("この秒数を超えて更新がない場合は古い値として無効化")]
        [SerializeField] private float m_forceFeedbackTimeoutSec = 0.5f;
        [Tooltip("UI側に渡す前のスケーリング")]
        [SerializeField] private float m_forceFeedbackScale = 1.0f;
        [Tooltip("UI側に渡す前の上限クリップ")]
        [SerializeField] private float m_forceFeedbackClampMax = 1.0f;
        private float m_forceFeedbackScalar = 0f;
        private float m_forceFeedbackScaled = 0f;
        private float m_lastForceFeedbackReceiveTime = -999f;
        private bool m_hasFreshForceFeedback = false;

        [Header("Subscribe: EE Pose")]
        [Tooltip("sim/robot 側のEE絶対Pose (LINK_0基準)")]
        [SerializeField] private string m_eePoseTopic = "/divided_robot/ee_pose";
        [Tooltip("この秒数を超えてEE Pose更新がない場合は無効化")]
        [SerializeField] private float m_eePoseTimeoutSec = 2.0f;
        [Tooltip("/divided_robot/ee_pose の生値をLogcatに出力")]
        [SerializeField] private bool m_enableEePoseDebugLog = false;
        [Tooltip("EE Poseデバッグログの最小出力間隔(秒)")]
        [SerializeField] private float m_eePoseLogIntervalSec = 0.2f;
        [Tooltip("この距離[m]以上変化した時のみログ出力(0で毎回)")]
        [SerializeField] private float m_eePoseLogMoveThreshold = 0.0f;
        private Vector3 m_eePosePosition = Vector3.zero;
        private Quaternion m_eePoseRotation = Quaternion.identity;
        private float m_lastEePoseReceiveTime = -999f;
        private bool m_hasFreshEePose = false;
        private float m_nextEePoseLogTime = 0f;
        private bool m_hasPrevEePoseRaw = false;
        private Vector3 m_prevEePoseRawPos = Vector3.zero;
        private bool m_loggedEePoseDebugDisabledOnce = false;

        [Serializable] private class JointStateMsg { public string[] name; public float[] position; }
        [Serializable] private class Float32Msg { public float data; }
        [Serializable] private class RosbridgeHeader { public string op; public string topic; }
        [Serializable] private class RosbridgeJointMsg { public string op; public string topic; public JointStateMsg msg; }
        [Serializable] private class RosbridgeFloatMsg { public string op; public string topic; public Float32Msg msg; }
        [Serializable] private class RosHeaderMsg { public int seq; public RosStampMsg stamp; public string frame_id; }
        [Serializable] private class RosStampMsg { public int secs; public int nsecs; }
        [Serializable] private class RosPointMsg { public float x; public float y; public float z; }
        [Serializable] private class RosQuatMsg { public float x; public float y; public float z; public float w; }
        [Serializable] private class PoseMsg { public RosPointMsg position; public RosQuatMsg orientation; }
        [Serializable] private class PoseStampedMsg { public RosHeaderMsg header; public PoseMsg pose; }
        [Serializable] private class RosbridgePoseMsg { public string op; public string topic; public PoseStampedMsg msg; }

        public float ForceFeedbackScalar => m_forceFeedbackScalar;
        public float ForceFeedbackScaledClamped => m_forceFeedbackScaled;
        public bool HasFreshForceFeedback => m_hasFreshForceFeedback;
        public bool HasFreshEePose => m_hasFreshEePose;
        public Vector3 EePosePosition => m_eePosePosition;
        public Quaternion EePoseRotation => m_eePoseRotation;

        private IEnumerator Start()
        {
            m_debugStatus = "Connecting...";
            ConnectAsync();
            yield break;
        }

        private async void ConnectAsync()
        {
            m_webSocket = new WebSocket(m_rosBridgeUrl);

            m_webSocket.OnOpen += () =>
            {
                m_isConnected = true;
                m_debugStatus = $"Connected: {m_rosBridgeUrl}";
                Debug.Log("[RosControllerPublisher] rosbridge connected");
                AdvertiseTopics();
            };

            m_webSocket.OnError += (e) =>
            {
                m_debugStatus = $"ERROR: {e}";
                Debug.LogError($"[RosControllerPublisher] WebSocket エラー: {e}");
            };

            m_webSocket.OnClose += (e) =>
            {
                m_isConnected = false;
                m_debugStatus = $"Disconnected: {e}";
                Debug.Log($"[RosControllerPublisher] 刁E��: {e}");
            };

            m_webSocket.OnMessage += (bytes) =>
            {
                var json = System.Text.Encoding.UTF8.GetString(bytes);
                try
                {
                    var header = JsonUtility.FromJson<RosbridgeHeader>(json);
                    if (header == null || header.op != "publish" || string.IsNullOrEmpty(header.topic))
                        return;

                    if (header.topic == m_jointStateTopic)
                    {
                        var parsed = JsonUtility.FromJson<RosbridgeJointMsg>(json);
                        if (parsed?.msg == null)
                            return;

                        m_jointNames     = parsed.msg.name     ?? new string[0];
                        m_jointPositions = parsed.msg.position ?? new float[0];
                        m_lastJointReceiveTime = Time.time;

                        // 30回に1回だけログ出劁E
                        if (m_jointNames.Length > 0 && ++m_jointLogCount % 30 == 0)
                        {
                            var sb = new System.Text.StringBuilder($"[JointState] #{m_jointLogCount}");
                            int c = System.Math.Min(m_jointNames.Length, m_jointPositions.Length);
                            for (int i = 0; i < c; i++)
                                sb.Append($" {m_jointNames[i]}={m_jointPositions[i]:F3}");
                            Debug.Log(sb.ToString());
                        }
                    }
                    else if (header.topic == m_forceFeedbackScalarTopic)
                    {
                        var parsed = JsonUtility.FromJson<RosbridgeFloatMsg>(json);
                        if (parsed?.msg == null)
                            return;

                        m_forceFeedbackScalar = Mathf.Max(0f, parsed.msg.data);
                        m_forceFeedbackScaled = Mathf.Clamp(
                            m_forceFeedbackScalar * Mathf.Max(0f, m_forceFeedbackScale),
                            0f,
                            Mathf.Max(0f, m_forceFeedbackClampMax));
                        m_lastForceFeedbackReceiveTime = Time.time;
                        m_hasFreshForceFeedback = true;
                    }
                    else if (header.topic == m_eePoseTopic)
                    {
                        var parsed = JsonUtility.FromJson<RosbridgePoseMsg>(json);
                        if (parsed?.msg?.pose?.position == null || parsed.msg.pose.orientation == null)
                            return;

                        var rosPos = new Vector3(
                            parsed.msg.pose.position.x,
                            parsed.msg.pose.position.y,
                            parsed.msg.pose.position.z);
                        var rosRot = new Quaternion(
                            parsed.msg.pose.orientation.x,
                            parsed.msg.pose.orientation.y,
                            parsed.msg.pose.orientation.z,
                            parsed.msg.pose.orientation.w);

                        m_eePosePosition = RosToUnityPos(rosPos);
                        m_eePoseRotation = RosToUnityRot(rosRot).normalized;
                        m_lastEePoseReceiveTime = Time.time;
                        m_hasFreshEePose = true;

                        TryLogEePoseDebug(parsed.msg.header, rosPos, rosRot, m_eePosePosition, m_eePoseRotation);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[RosControllerPublisher] OnMessage parse error: {e.Message}");
                }
            };

            await m_webSocket.Connect();
        }

        private void AdvertiseTopics()
        {
            Advertise("/quest/right_controller/pose", "geometry_msgs/PoseStamped");
            Advertise("/quest/left_controller/pose",  "geometry_msgs/PoseStamped");
            Advertise("/quest/right_controller/joy",  "sensor_msgs/Joy");
            Advertise("/quest/left_controller/joy",   "sensor_msgs/Joy");
            Advertise("/quest/calibration_status",    "std_msgs/String");
            if (m_publishLegacyCalibratedPose)
                Advertise(m_calibratedPoseTopic, "geometry_msgs/PoseStamped");
            // joint_states 購読
            m_webSocket.SendText(
                $"{{\"op\":\"subscribe\",\"topic\":\"{m_jointStateTopic}\",\"type\":\"sensor_msgs/JointState\"}}");
            Debug.Log($"[RosControllerPublisher] subscribe: {m_jointStateTopic}");

            // force feedback scalar 購読
            m_webSocket.SendText(
                $"{{\"op\":\"subscribe\",\"topic\":\"{m_forceFeedbackScalarTopic}\",\"type\":\"std_msgs/Float32\"}}");
            Debug.Log($"[RosControllerPublisher] subscribe: {m_forceFeedbackScalarTopic}");

            // ee_pose 購読
            m_webSocket.SendText(
                $"{{\"op\":\"subscribe\",\"topic\":\"{m_eePoseTopic}\",\"type\":\"geometry_msgs/PoseStamped\"}}");
            Debug.Log($"[RosControllerPublisher] subscribe: {m_eePoseTopic}");
            var eePoseDebugState = m_enableEePoseDebugLog ? "ON" : "OFF";
            Debug.Log($"[EEPoseRaw] debug={eePoseDebugState} topic={m_eePoseTopic}");
        }

        private void Advertise(string topic, string type)
        {
            m_webSocket.SendText($"{{\"op\":\"advertise\",\"topic\":\"{topic}\",\"type\":\"{type}\"}}");
            Debug.Log($"[RosControllerPublisher] advertise: {topic}");
        }

        private void Update()
        {
            m_webSocket?.DispatchMessageQueue();
            UpdateDebugPanel();
            ResolveRuntimeReferences();
            UpdateForceFeedbackFreshness();
            UpdateEePoseFreshness();

            // キャリブレーション状態�E接続中は常に送信 (抑制状態でめEROS 側が判断できるよう)
            if (m_isConnected) PublishCalibStatus();

            // キャリブレーション編雁E��は ROS 送信を抑制 (誤ったコマンドをロボットに送らなぁE��めE
            if (m_calibrationManager != null && m_calibrationManager.IsSuppressingPublish) return;

            if (!m_isConnected) return;
            if (Time.time < m_nextPublishTime) return;

            m_nextPublishTime = Time.time + 1f / m_publishRateHz;

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var secs  = now / 1000;
            var nsecs = (now % 1000) * 1_000_000;

            PublishPose("/quest/right_controller/pose", OVRInput.Controller.RTouch, ref m_seqRightPose, secs, nsecs);
            PublishPose("/quest/left_controller/pose",  OVRInput.Controller.LTouch, ref m_seqLeftPose,  secs, nsecs);
            PublishLegacyCalibratedPose(secs, nsecs);
            PublishJoy("/quest/right_controller/joy",   OVRInput.Controller.RTouch, isRight: true,  secs, nsecs);
            PublishJoy("/quest/left_controller/joy",    OVRInput.Controller.LTouch, isRight: false, secs, nsecs);

            m_publishCount++;
            if (m_publishCount % 30 == 0)
                Debug.Log($"[RosControllerPublisher] published {m_publishCount} times");
        }

        private void UpdateForceFeedbackFreshness()
        {
            var timeout = Mathf.Max(0.05f, m_forceFeedbackTimeoutSec);
            if (Time.time - m_lastForceFeedbackReceiveTime > timeout)
                m_hasFreshForceFeedback = false;
        }

        private void UpdateEePoseFreshness()
        {
            var timeout = Mathf.Max(0.05f, m_eePoseTimeoutSec);
            if (Time.time - m_lastEePoseReceiveTime > timeout)
                m_hasFreshEePose = false;
        }

        private void TryLogEePoseDebug(RosHeaderMsg header, Vector3 rosPos, Quaternion rosRot, Vector3 unityPos, Quaternion unityRot)
        {
            if (!m_enableEePoseDebugLog)
            {
                if (!m_loggedEePoseDebugDisabledOnce)
                {
                    m_loggedEePoseDebugDisabledOnce = true;
                    Debug.Log(
                        $"[EEPoseRaw] debug=OFF topic={m_eePoseTopic} (set m_enableEePoseDebugLog=true to print ros/unity pose values)");
                }
                return;
            }

            if (Time.time < m_nextEePoseLogTime)
                return;

            if (m_hasPrevEePoseRaw && m_eePoseLogMoveThreshold > 0f)
            {
                var move = Vector3.Distance(rosPos, m_prevEePoseRawPos);
                if (move < m_eePoseLogMoveThreshold)
                    return;
            }

            m_nextEePoseLogTime = Time.time + Mathf.Max(0.01f, m_eePoseLogIntervalSec);
            m_prevEePoseRawPos = rosPos;
            m_hasPrevEePoseRaw = true;

            var stampSecs = header != null && header.stamp != null ? header.stamp.secs : 0;
            var stampNsecs = header != null && header.stamp != null ? header.stamp.nsecs : 0;
            var frameId = header != null ? header.frame_id : string.Empty;

            string V(Vector3 v) => $"({v.x:F4},{v.y:F4},{v.z:F4})";
            string Q(Quaternion q) => $"({q.x:F4},{q.y:F4},{q.z:F4},{q.w:F4})";

            Debug.Log(
                "[EEPoseRaw] " +
                $"topic={m_eePoseTopic} frame_id={frameId} stamp={stampSecs}.{stampNsecs:D9} " +
                $"ros_pos={V(rosPos)} ros_rot={Q(rosRot)} " +
                $"unity_pos={V(unityPos)} unity_rot={Q(unityRot)}");
        }

        private void PublishPose(string topic, OVRInput.Controller controller, ref int seq, long secs, long nsecs)
        {
            var rawPos = OVRInput.GetLocalControllerPosition(controller);
            var rawRot = OVRInput.GetLocalControllerRotation(controller);
            var pos = rawPos;
            var rot = rawRot;

            // キャリブレーションが設定されてぁE��場合�E座標変換を適用する (Unity 座標系冁E��処琁E
            if (m_calibrationManager != null)
                (pos, rot) = m_calibrationManager.Transform(pos, rot);

            var calibratedPos = pos;
            var calibratedRot = rot;

            // Unity 左手系 (Y-up) ↁEROS 右手系 (Z-up) へ固定変換
            pos = UnityToRosPos(pos);
            rot = UnityToRosRot(rot);

            TryLogAxisTest(controller, rawPos, rawRot, calibratedPos, calibratedRot, pos, rot);

            string F(float v) => v.ToString("F6", CultureInfo.InvariantCulture);

            var msg =
                $"{{\"op\":\"publish\",\"topic\":\"{topic}\",\"msg\":{{" +
                $"\"header\":{{\"seq\":{seq++},\"stamp\":{{\"secs\":{secs},\"nsecs\":{nsecs}}},\"frame_id\":\"{m_frameId}\"}}," +
                $"\"pose\":{{" +
                $"\"position\":{{\"x\":{F(pos.x)},\"y\":{F(pos.y)},\"z\":{F(pos.z)}}}," +
                $"\"orientation\":{{\"x\":{F(rot.x)},\"y\":{F(rot.y)},\"z\":{F(rot.z)},\"w\":{F(rot.w)}}}" +
                $"}}}}}}";

            m_webSocket.SendText(msg);
        }

        private void PublishLegacyCalibratedPose(long secs, long nsecs)
        {
            if (!m_publishLegacyCalibratedPose) return;

            var markerCalibrated =
                m_calibrationManager != null &&
                m_calibrationManager.CurrentMode == CalibrationManager.CalibMode.Marker &&
                m_calibrationManager.IsCalibrated;

            var step4Calibrated =
                m_publishCalibratedPoseInStep4 &&
                m_eeFlow != null &&
                m_eeFlow.CurrentStep == EeCalibrationFlowController.Step.Step4_Operate &&
                m_eeReference != null &&
                m_eeReference.IsReferenceCaptured;

            if (!markerCalibrated && !step4Calibrated) return;

            PublishPose(m_calibratedPoseTopic, OVRInput.Controller.RTouch, ref m_seqCalibratedPose, secs, nsecs);
        }

        private void ResolveRuntimeReferences()
        {
            if (m_calibrationManager == null)
                m_calibrationManager = FindAnyObjectByType<CalibrationManager>();
            if (m_eeFlow == null)
                m_eeFlow = FindAnyObjectByType<EeCalibrationFlowController>();
            if (m_eeReference == null)
                m_eeReference = FindAnyObjectByType<EeReferenceCalibration>();
        }

        private void TryLogAxisTest(
            OVRInput.Controller controller,
            Vector3 rawPos,
            Quaternion rawRot,
            Vector3 calibratedPos,
            Quaternion calibratedRot,
            Vector3 rosPos,
            Quaternion rosRot)
        {
            if (!m_enableAxisTestLog) return;
            if (controller != OVRInput.Controller.RTouch) return;
            if (Time.time < m_nextAxisLogTime) return;

            if (m_hasPrevRightRawPos)
            {
                float moveDist = Vector3.Distance(rawPos, m_prevRightRawPos);
                if (moveDist < m_axisLogMoveThreshold) return;
            }

            m_hasPrevRightRawPos = true;
            m_prevRightRawPos = rawPos;
            m_nextAxisLogTime = Time.time + Mathf.Max(0.05f, m_axisLogIntervalSec);

            var rawX = rawRot * Vector3.right;
            var rawY = rawRot * Vector3.up;
            var rawZ = rawRot * Vector3.forward;

            var calibX = calibratedRot * Vector3.right;
            var calibY = calibratedRot * Vector3.up;
            var calibZ = calibratedRot * Vector3.forward;

            var rosX = rosRot * Vector3.right;
            var rosY = rosRot * Vector3.up;
            var rosZ = rosRot * Vector3.forward;

            string V(Vector3 v) => $"({v.x:F3},{v.y:F3},{v.z:F3})";

            Debug.Log(
                "[AxisTest] RTouch\n" +
                $" rawPos={V(rawPos)} rawAxes X={V(rawX)} Y={V(rawY)} Z={V(rawZ)}\n" +
                $" calibPos={V(calibratedPos)} calibAxes X={V(calibX)} Y={V(calibY)} Z={V(calibZ)}\n" +
                $" rosPos={V(rosPos)} rosAxes X={V(rosX)} Y={V(rosY)} Z={V(rosZ)}");
        }

        private void PublishJoy(string topic, OVRInput.Controller controller, bool isRight, long secs, long nsecs)
        {
            var thumbstick   = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, controller);
            var indexTrigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, controller);
            var handTrigger  = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger,  controller);

            int btnOne       = OVRInput.Get(OVRInput.Button.One, controller)             ? 1 : 0; // A / X
            int btnTwo       = OVRInput.Get(OVRInput.Button.Two, controller)             ? 1 : 0; // B / Y
            int thumbClick   = OVRInput.Get(OVRInput.Button.PrimaryThumbstick, controller) ? 1 : 0;
            int menu         = (!isRight && OVRInput.Get(OVRInput.Button.Start))         ? 1 : 0;

            string F(float v) => v.ToString("F4", CultureInfo.InvariantCulture);
            var msg =
                $"{{\"op\":\"publish\",\"topic\":\"{topic}\",\"msg\":{{" +
                $"\"header\":{{\"seq\":0,\"stamp\":{{\"secs\":{secs},\"nsecs\":{nsecs}}},\"frame_id\":\"\"}}," +
                $"\"axes\":[{F(thumbstick.x)},{F(thumbstick.y)},{F(indexTrigger)},{F(handTrigger)}]," +
                $"\"buttons\":[{btnOne},{btnTwo},{thumbClick},{menu}]" +
                $"}}}}";

            m_webSocket.SendText(msg);
        }

        // ---- Unity/ROS coordinate conversion helpers ----
        // Unity (left-handed): +X right, +Y up, +Z forward
        // ROS REP-103 (right-handed): +X forward, +Y left, +Z up
        private static Vector3    UnityToRosPos(Vector3    u) => new Vector3(u.z, -u.x, u.y);
        private static Quaternion UnityToRosRot(Quaternion u) => new Quaternion(u.z, -u.x, u.y, -u.w);
        private static Vector3    RosToUnityPos(Vector3    r) => new Vector3(-r.y, r.z, r.x);
        private static Quaternion RosToUnityRot(Quaternion r) => new Quaternion(-r.y, r.z, r.x, -r.w);

        // ---- Calibration status topic (1 Hz) ----
        private void PublishCalibStatus()
        {
            if (Time.time < m_nextCalibStatusTime) return;
            m_nextCalibStatusTime = Time.time + 1f;

            string mode        = "none";
            string calibrated  = "0";
            string suppressing = "0";

            if (m_calibrationManager != null)
            {
                mode        = m_calibrationManager.CurrentMode.ToString();
                calibrated  = m_calibrationManager.IsCalibrated       ? "1" : "0";
                suppressing = m_calibrationManager.IsSuppressingPublish ? "1" : "0";
            }

            m_webSocket.SendText(
                $"{{\"op\":\"publish\",\"topic\":\"/quest/calibration_status\"," +
                $"\"msg\":{{\"data\":\"mode={mode},calibrated={calibrated},suppressing={suppressing}\"}}}}");
        }

        private async void OnDestroy()
        {
            if (m_webSocket != null && m_webSocket.State == WebSocketState.Open)
                await m_webSocket.Close();
        }

        // ---- World Space Debug Panel (TextMesh) ----
        private TextMesh m_debugText;
        private Transform m_panelRoot;

        /// <summary>Hide debug panel while true (set by CalibrationWizardUI).</summary>
        [System.NonSerialized] public bool HideDebugPanel = false;

        private void CreateDebugPanel()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[RosControllerPublisher] Camera.main is null, retrying next frame");
                return;
            }

            var go = new GameObject("DebugPanel");
            go.transform.SetParent(cam.transform, false);
            // 右上�E1m前方
            go.transform.localPosition = new Vector3(0.3f, 0.1f, 1.0f);
            go.transform.localRotation = Quaternion.Euler(0f, 17f, 0f);
            go.transform.localScale    = Vector3.one * 0.002f;

            m_debugText           = go.AddComponent<TextMesh>();
            m_debugText.fontSize  = 120;
            m_debugText.color     = Color.yellow;
            m_debugText.anchor    = TextAnchor.UpperLeft;
            m_debugText.alignment = TextAlignment.Left;
            m_debugText.text      = "Initializing...";

            m_panelRoot = go.transform;
            Debug.Log("[RosControllerPublisher] DebugPanel created");
        }

        private void UpdateDebugPanel()
        {
            // Hide panel while calibration wizard is visible.
            if (HideDebugPanel)
            {
                if (m_panelRoot != null) m_panelRoot.gameObject.SetActive(false);
                return;
            }
            if (m_panelRoot != null && !m_panelRoot.gameObject.activeSelf)
                m_panelRoot.gameObject.SetActive(true);

            if (m_debugText == null)
            {
                CreateDebugPanel();
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[ROS] {m_debugStatus}");
            if (m_calibrationManager != null)
                sb.AppendLine(m_calibrationManager.StatusText);

            if (m_jointNames.Length == 0)
            {
                sb.AppendLine("[JointState] Waiting for data...");
            }
            else
            {
                float age = Time.time - m_lastJointReceiveTime;
                sb.AppendLine($"[JointState] {age:F1}s ago");
                int count = Mathf.Min(m_jointNames.Length, m_jointPositions.Length);
                for (int i = 0; i < count; i++)
                {
                    float deg = m_jointPositions[i] * Mathf.Rad2Deg;
                    sb.AppendLine($"  {m_jointNames[i]}: {m_jointPositions[i]:F3} ({deg:F1}deg)");
                }
            }

            float eeAge = Time.time - m_lastEePoseReceiveTime;
            sb.AppendLine($"[EE Pose] fresh={m_hasFreshEePose} age={eeAge:F2}s topic={m_eePoseTopic}");

            m_debugText.text = sb.ToString();
        }
    }
}
