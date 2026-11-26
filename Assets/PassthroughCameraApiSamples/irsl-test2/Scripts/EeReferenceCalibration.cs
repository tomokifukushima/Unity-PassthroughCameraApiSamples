using UnityEngine;
using PassthroughCameraSamples.IrslMarker;

namespace PassthroughCameraSamples.IrslTest
{
    /// <summary>
    /// AprilTag で大枠のキャリブが完了したあと、
    /// コントローラで実機の EE 位置を触って、その位置をロボットの EE として固定する補助スクリプト。
    /// </summary>
    public class EeReferenceCalibration : MonoBehaviour
    {
        [Header("Reference targets")]
        [Tooltip("ロボットの EE を表す Transform。通常は UR5e の tool0 / end_effector / EE となる GameObject を割り当てる")]
        public Transform RobotEeTarget;

        [Tooltip("コントローラの Anchor。未設定時は右手の anchor を自動探索する")]
        public Transform ControllerAnchor;

        [Header("Test marker")]
        [Tooltip("自動生成される球体のスケール。未設定時は自動で作る")]
        public Vector3 MarkerScale = new Vector3(0.03f, 0.03f, 0.03f);

        [Tooltip("球体を自動生成するかどうか。false 時は既存の sphere を使う")]
        public bool AutoCreateMarker = true;

        [Tooltip("エフェクト中心に使う球体。未設定時は自動生成/自動探索した球体を使う")]
        public Transform ForceEffectCenterMarker;

        [Header("Step2 preview")]
        [Tooltip("Step2中に球体をコントローラ位置へ追従表示する")]
        public bool ShowControllerPreviewInStep2 = true;

        [Header("Prompt Text Content")]
        [TextArea] public string PromptBeforeCalibration = "AprilTag calibration is not complete yet.";
        [TextArea] public string PromptCaptureInstruction = "Move the controller to the actual robot EE and press A.";
        [TextArea] public string PromptAfterFixed = "EE point fixed. Press A to move to operation phase.";

        [Header("Prompt Text Layout")]
        [Tooltip("カメラ基準のローカル位置")]
        public Vector3 PromptLocalPosition = new Vector3(0f, -0.12f, 0.7f);
        [Tooltip("TextMesh のフォントサイズ")]
        public int PromptFontSize = 48;
        [Tooltip("TextMesh の文字サイズ（実寸スケール）")]
        public float PromptCharacterSize = 0.01f;
        [Tooltip("Prompt文字色")]
        public Color PromptColor = Color.white;

        [Header("Force Effect Preview (Step4)")]
        [Tooltip("Step4中、EE固定点を中心に水平全円の波紋を表示する")]
        public bool EnableForcePreviewEffect = true;
        [Tooltip("表示する電波アークの本数")]
        public int ForceWaveCount = 3;
        [Tooltip("アークが外側へ流れる速さ")]
        public float ForceWaveSpeed = 0.7f;
        [Tooltip("1本の波が進む距離")]
        public float ForceWaveTravelDistance = 0.36f;
        [Tooltip("最小アーク半径")]
        public float ForceWaveBaseRadius = 0.03f;
        [Tooltip("リングの分割数（大きいほど円が滑らか）")]
        public float ForceWaveHalfAngle = 65f;
        [Tooltip("アーク線の太さ")]
        public float ForceWaveWidth = 0.004f;
        [Tooltip("アークを構成する分割数")]
        public int ForceWaveSegments = 24;
        [Tooltip("円錐の開き角（度）")]
        public float ForceWaveConeAngle = 24f;
        [Tooltip("波紋の減衰カーブ（大きいほど外側で急に薄くなる）")]
        public float ForceWaveFadePower = 2.2f;
        [Tooltip("波紋の最小アルファ")]
        [Range(0f, 1f)] public float ForceWaveMinAlpha = 0.0f;
        [Tooltip("波紋の最大アルファ")]
        [Range(0f, 1f)] public float ForceWaveMaxAlpha = 0.95f;
        [Tooltip("波紋の幅変化（開始時の倍率）")]
        public float ForceWaveStartWidthScale = 1.25f;
        [Tooltip("波紋の幅変化（終了時の倍率）")]
        public float ForceWaveEndWidthScale = 0.45f;
        [Tooltip("低強度時の波紋色")]
        public Color ForceWaveLowColor = new Color(0.20f, 0.95f, 0.30f, 0.95f);
        [Tooltip("中強度時の波紋色")]
        public Color ForceWaveMidColor = new Color(1.00f, 0.60f, 0.10f, 0.95f);
        [Tooltip("高強度時の波紋色")]
        public Color ForceWaveHighColor = new Color(1.00f, 0.15f, 0.12f, 0.95f);

        [Header("Force Scalar Mapping")]
        [Tooltip("force_feedback/scalar の最小値")]
        public float ForceScalarMin = 1f;
        [Tooltip("force_feedback/scalar の最大値")]
        public float ForceScalarMax = 5f;
        [Tooltip("スカラー応答カーブ(>1で高値ほど増え方が大きくなる)")]
        public float ForceScalarResponseExponent = 2.2f;
        [Tooltip("scalar=1 の時の最大波紋半径(m)")]
        public float WaveRadiusAtScalarMin = 0.10f;
        [Tooltip("scalar=5 の時の最大波紋半径(m)")]
        public float WaveRadiusAtScalarMax = 0.38f;
        [Tooltip("波紋サイズ全体のスケール")]
        public float ForceWaveGlobalScale = 0.7f;

        [Header("Haptics (Right Controller)")]
        [Tooltip("Step4中、force scalar に応じて右コントローラを振動させる")]
        public bool EnableForceHaptics = true;
        [Tooltip("振動周波数(0..1)")]
        [Range(0f, 1f)] public float HapticsFrequency = 0.9f;
        [Tooltip("最小振動強度(0..1)")]
        [Range(0f, 1f)] public float HapticsMinAmplitude = 0.05f;
        [Tooltip("最大振動強度(0..1)")]
        [Range(0f, 1f)] public float HapticsMaxAmplitude = 0.8f;
        [Tooltip("振動応答カーブ(>1で高値ほど増え方が大きくなる)")]
        public float HapticsResponseExponent = 2.0f;

        [Header("EE Relative Sync (Step4)")]
        [Tooltip("Step4中にsim/robotのee_pose差分でEEオブジェクトを相対同期する")]
        public bool EnableEeRelativeSync = true;
        [Tooltip("同期対象EEオブジェクト。未設定時はRobotEeTargetを使用")]
        public Transform EeSyncTarget;
        [Tooltip("位置追従速度(大きいほど追従が速い)")]
        public float EeSyncPositionLerp = 28f;
        [Tooltip("回転追従速度(大きいほど追従が速い)")]
        public float EeSyncRotationLerp = 28f;
        [Tooltip("位置差分のスケール")]
        public float EeSyncPositionScale = 2.2f;
        [Tooltip("この値[m]未満の位置変化は無視")]
        public float EeSyncPositionDeadband = 0.0008f;
        [Tooltip("この値[deg]未満の回転変化は無視")]
        public float EeSyncRotationDeadbandDeg = 0.4f;

        private AprilTagCalibration m_aprilTag;
        private EeCalibrationFlowController m_flow;
        private GameObject m_testMarker;
        private TextMesh m_promptText;
        private Transform m_promptRoot;
        private bool m_waitingForEeCapture = false;
        private bool m_referenceCaptured = false;
        private Vector3 m_offsetFromRobotEe;
        private Vector3 m_offsetFromRobotEeLocal;
        private bool m_hasLocalEeOffset = false;
        private bool m_prevStep2Active = false;
        private bool m_requireReleaseBeforeCapture = false;
        private bool m_prevWaitingForEeCapture = false;
        private Transform m_forceEffectRoot;
        private LineRenderer[] m_forceWaveLines;
        private Vector3 m_capturedEeWorldPosition;
        private RosControllerPublisher m_rosControllerPublisher;
        private CalibrationManager m_calibrationManager;
        private bool m_eeRelativeSyncInitialized = false;
        private Vector3 m_syncBaseSimPos;
        private Vector3 m_syncBaseSimPosTracking;
        private Quaternion m_syncBaseSimRot = Quaternion.identity;
        private Vector3 m_syncBaseTargetPos;
        private Quaternion m_syncBaseTargetRot = Quaternion.identity;

        public bool IsWaitingForEeCapture => m_waitingForEeCapture;
        public bool IsReferenceCaptured => m_referenceCaptured;

        private void Start()
        {
            m_aprilTag = FindAnyObjectByType<AprilTagCalibration>();
            m_flow = FindAnyObjectByType<EeCalibrationFlowController>();
            if (IsInvalidEeTarget(RobotEeTarget))
                RobotEeTarget = null;
            if (RobotEeTarget == null)
            {
                RobotEeTarget = FindRobotEeTarget();
            }

            if (RobotEeTarget == null)
            {
                Debug.LogWarning("[EeReferenceCalibration] RobotEeTarget not assigned and no EE object was found automatically.");
            }

            CreatePromptText();
            UpdatePrompt();
        }

        private void Update()
        {
            if (m_aprilTag == null)
                m_aprilTag = FindAnyObjectByType<AprilTagCalibration>();
            if (m_flow == null)
                m_flow = FindAnyObjectByType<EeCalibrationFlowController>();
            if (IsInvalidEeTarget(RobotEeTarget))
                RobotEeTarget = null;
            if (RobotEeTarget == null)
                RobotEeTarget = FindRobotEeTarget();
            if (m_rosControllerPublisher == null)
                m_rosControllerPublisher = FindAnyObjectByType<RosControllerPublisher>();
            if (m_calibrationManager == null)
                m_calibrationManager = FindAnyObjectByType<CalibrationManager>();

            EnsureCapturedMarkerAlive();
            UpdateEeRelativeSync();
            UpdateForcePreviewEffect();
            UpdateControllerHaptics();

            if (m_aprilTag != null && m_aprilTag.IsCalibrated)
            {
                if (!m_waitingForEeCapture && !m_referenceCaptured)
                {
                    m_waitingForEeCapture = true;
                    UpdatePrompt();
                }
            }
            else
            {
                m_waitingForEeCapture = false;
                if (m_promptText != null)
                    m_promptText.text = PromptBeforeCalibration;
            }

            if (m_waitingForEeCapture && !m_prevWaitingForEeCapture)
            {
                // キャプチャ待機に入った瞬間は必ずA離し待ちにする。
                // AprilTag確定Aの同フレーム持ち越し入力で即キャプチャされるのを防ぐ。
                m_requireReleaseBeforeCapture = true;
            }
            m_prevWaitingForEeCapture = m_waitingForEeCapture;

            var isStep2Active = IsStep2Active();
            if (isStep2Active && !m_prevStep2Active)
            {
                // Step2に入った直後は、Step1で押したAボタンの持ち越し入力を無効化する。
                m_requireReleaseBeforeCapture = true;
            }

            m_prevStep2Active = isStep2Active;

            if (isStep2Active && ShowControllerPreviewInStep2)
            {
                UpdateStep2PreviewMarker();
            }

            if (m_referenceCaptured)
            {
                // EE固定後も表示状態は毎フレーム更新し、Step4遷移時に確実に非表示化する。
                UpdatePrompt();
                return;
            }

            if (!m_waitingForEeCapture)
                return;

            // フロー管理がある場合は Step2 以外でのキャプチャを禁止する。
            if (m_flow != null && !isStep2Active)
            {
                UpdatePrompt();
                return;
            }

            if (m_requireReleaseBeforeCapture)
            {
                if (!OVRInput.Get(OVRInput.Button.One))
                {
                    m_requireReleaseBeforeCapture = false;
                }
                else
                {
                    UpdatePrompt();
                    return;
                }
            }

            if (OVRInput.GetDown(OVRInput.Button.One))
            {
                CaptureEeFromController();
            }

            UpdatePrompt();
        }

        private bool IsStep2Active()
        {
            if (m_referenceCaptured)
                return false;

            if (m_flow != null)
                return m_flow.CurrentStep == EeCalibrationFlowController.Step.Step2_CaptureEe;

            return m_waitingForEeCapture;
        }

        private void UpdateStep2PreviewMarker()
        {
            var anchor = GetControllerAnchor();
            if (anchor == null)
                return;

            if (AutoCreateMarker)
                CreateMarker();

            if (m_testMarker == null)
                return;

            // Step2 is a world-space preview, so keep the marker detached from the robot EE.
            if (m_testMarker.transform.parent != null)
                m_testMarker.transform.SetParent(null, true);

            m_testMarker.transform.position = anchor.position;
            m_testMarker.transform.rotation = Quaternion.identity;
            m_testMarker.transform.localScale = MarkerScale;
        }

        private void CreatePromptText()
        {
            var cam = Camera.main;
            if (cam == null)
                return;

            var root = new GameObject("EeCalibrationPrompt");
            root.transform.SetParent(cam.transform, false);
            root.transform.localPosition = PromptLocalPosition;
            root.transform.localRotation = Quaternion.identity;
            m_promptRoot = root.transform;

            var textObject = new GameObject("Prompt");
            textObject.transform.SetParent(root.transform, false);
            textObject.transform.localPosition = Vector3.zero;

            m_promptText = textObject.AddComponent<TextMesh>();
            m_promptText.fontSize = PromptFontSize;
            m_promptText.anchor = TextAnchor.MiddleCenter;
            m_promptText.alignment = TextAlignment.Center;
            m_promptText.characterSize = PromptCharacterSize;
            m_promptText.color = PromptColor;
            m_promptText.text = "";
        }

        private void UpdatePrompt()
        {
            if (m_promptText == null)
                return;

            ApplyPromptLayout();

            // Step4(操作モード)では中央プロンプトは表示しない。
            if (m_flow != null && m_flow.CurrentStep == EeCalibrationFlowController.Step.Step4_Operate)
            {
                if (m_promptText.gameObject.activeSelf)
                    m_promptText.gameObject.SetActive(false);
                m_promptText.text = string.Empty;
                return;
            }

            if (!m_promptText.gameObject.activeSelf)
                m_promptText.gameObject.SetActive(true);

            if (m_referenceCaptured)
            {
                m_promptText.text = PromptAfterFixed;
                return;
            }

            if (m_waitingForEeCapture)
            {
                m_promptText.text = PromptCaptureInstruction;
            }
            else
            {
                m_promptText.text = PromptBeforeCalibration;
            }
        }

        private void ApplyPromptLayout()
        {
            if (m_promptRoot != null)
            {
                m_promptRoot.localPosition = PromptLocalPosition;
                m_promptRoot.localRotation = Quaternion.identity;
            }

            if (m_promptText != null)
            {
                m_promptText.fontSize = PromptFontSize;
                m_promptText.characterSize = PromptCharacterSize;
                m_promptText.color = PromptColor;
                m_promptText.anchor = TextAnchor.MiddleCenter;
                m_promptText.alignment = TextAlignment.Center;
            }
        }

        private void UpdateForcePreviewEffect()
        {
            if (!EnableForcePreviewEffect || !m_referenceCaptured)
            {
                SetForceEffectVisible(false);
                return;
            }

            // デザイン確認用途: Step4(操作モード)の間だけ表示する。
            if (m_flow == null || m_flow.CurrentStep != EeCalibrationFlowController.Step.Step4_Operate)
            {
                SetForceEffectVisible(false);
                return;
            }

            if (m_rosControllerPublisher == null)
            {
                SetForceEffectVisible(false);
                return;
            }

            if (!m_rosControllerPublisher.HasFreshForceFeedback)
            {
                SetForceEffectVisible(false);
                return;
            }

            var rawScalar = m_rosControllerPublisher.ForceFeedbackScalar;
            // 1以下は波紋を出さない。
            if (rawScalar <= ForceScalarMin)
            {
                SetForceEffectVisible(false);
                return;
            }

            var scalar = Mathf.Clamp(rawScalar, ForceScalarMin, ForceScalarMax);

            if (!TryGetEffectCenterWorldPosition(out var center))
            {
                SetForceEffectVisible(false);
                return;
            }

            EnsureForceEffectObjects();
            if (m_forceWaveLines == null || m_forceWaveLines.Length == 0)
                return;

            SetForceEffectVisible(true);

            // scalar を 1..5 の範囲で非線形に半径へマップ
            var tScalar = Mathf.InverseLerp(ForceScalarMin, ForceScalarMax, scalar);
            var curved = Mathf.Pow(tScalar, Mathf.Max(1.01f, ForceScalarResponseExponent));
            var maxRadius = Mathf.Lerp(WaveRadiusAtScalarMin, WaveRadiusAtScalarMax, curved);

            var lineCount = Mathf.Max(1, m_forceWaveLines.Length);
            for (int i = 0; i < m_forceWaveLines.Length; i++)
            {
                var line = m_forceWaveLines[i];
                if (line == null)
                    continue;

                var phase = (float)i / lineCount;
                var life01 = Mathf.Repeat(Time.time * ForceWaveSpeed + phase, 1f);
                var ringRadius = Mathf.Max(0.01f, (ForceWaveBaseRadius + (life01 * maxRadius)) * Mathf.Max(0f, ForceWaveGlobalScale));
                var alpha01 = Mathf.Lerp(ForceWaveMaxAlpha, ForceWaveMinAlpha, Mathf.Pow(life01, Mathf.Max(0.01f, ForceWaveFadePower)));
                var width = ForceWaveWidth * Mathf.Lerp(ForceWaveStartWidthScale, ForceWaveEndWidthScale, life01);
                var color = EvaluateWaveColor(curved);
                color.a = Mathf.Clamp01(alpha01);

                DrawWaveArcHorizontal(line, center, ringRadius, width, color);
            }
        }

        private void UpdateEeRelativeSync()
        {
            if (!EnableEeRelativeSync || !m_referenceCaptured)
            {
                m_eeRelativeSyncInitialized = false;
                return;
            }

            if (m_flow == null || m_flow.CurrentStep != EeCalibrationFlowController.Step.Step4_Operate)
            {
                m_eeRelativeSyncInitialized = false;
                return;
            }

            if (m_rosControllerPublisher == null || !m_rosControllerPublisher.HasFreshEePose)
            {
                // 一時的な受信欠損では基準を消さない。
                return;
            }

            // 同期対象は Inspector 指定を最優先。未指定時は黄色球体を優先する。
            var target = EeSyncTarget;
            if (target == null && ForceEffectCenterMarker != null)
                target = ForceEffectCenterMarker;
            if (target == null && m_testMarker != null)
                target = m_testMarker.transform;
            if (target == null)
                target = RobotEeTarget;
            if (target == null)
            {
                m_eeRelativeSyncInitialized = false;
                return;
            }

            var simPos = m_rosControllerPublisher.EePosePosition;
            var simRot = m_rosControllerPublisher.EePoseRotation;

            if (!m_eeRelativeSyncInitialized)
            {
                m_syncBaseSimPos = simPos;
                m_syncBaseSimPosTracking = ConvertRobotPosToTrackingSpace(simPos);
                m_syncBaseSimRot = simRot;
                m_syncBaseTargetPos = target.position;
                m_syncBaseTargetRot = target.rotation;
                m_eeRelativeSyncInitialized = true;
                return;
            }

            var simPosTracking = ConvertRobotPosToTrackingSpace(simPos);
            var deltaPos = (simPosTracking - m_syncBaseSimPosTracking) * Mathf.Max(0f, EeSyncPositionScale);
            if (deltaPos.magnitude < Mathf.Max(0f, EeSyncPositionDeadband))
                deltaPos = Vector3.zero;

            var targetPos = m_syncBaseTargetPos + deltaPos;

            var posT = 1f - Mathf.Exp(-Mathf.Max(0f, EeSyncPositionLerp) * Time.deltaTime);
            target.position = Vector3.Lerp(target.position, targetPos, posT);
            // Step4 sync is position-only: orientation is intentionally ignored.
        }

        private Vector3 ConvertRobotPosToTrackingSpace(Vector3 robotPosUnity)
        {
            if (m_calibrationManager != null)
                return m_calibrationManager.InverseTransformRobotPos(robotPosUnity);

            return robotPosUnity;
        }

        private Color EvaluateWaveColor(float intensity01)
        {
            var t = Mathf.Clamp01(intensity01);
            if (t < 0.5f)
            {
                return Color.Lerp(ForceWaveLowColor, ForceWaveMidColor, t * 2f);
            }

            return Color.Lerp(ForceWaveMidColor, ForceWaveHighColor, (t - 0.5f) * 2f);
        }

        private bool TryGetEffectCenterWorldPosition(out Vector3 center)
        {
            // 自動生成した球体、または既存の同名球体を最優先で使う。
            if (m_testMarker == null)
            {
                var found = GameObject.Find("RobotEeReferenceMarker");
                if (found != null)
                    m_testMarker = found;
            }
            if (m_testMarker != null)
            {
                center = m_testMarker.transform.position;
                return true;
            }

            // 球体が消えても、EEオフセットから中心を再構築する。
            if (RobotEeTarget != null)
            {
                center = m_hasLocalEeOffset
                    ? RobotEeTarget.TransformPoint(m_offsetFromRobotEeLocal)
                    : RobotEeTarget.position + m_offsetFromRobotEe;
                return true;
            }

            // 明示設定があれば最後の手段として使う。
            if (ForceEffectCenterMarker != null)
            {
                center = ForceEffectCenterMarker.position;
                return true;
            }

            // 球体が見つからない場合でも、キャプチャ時のEE位置を中心として維持する。
            if (m_referenceCaptured)
            {
                center = m_capturedEeWorldPosition;
                return true;
            }

            center = Vector3.zero;
            return false;
        }

        private void EnsureCapturedMarkerAlive()
        {
            if (!m_referenceCaptured)
                return;

            if (m_testMarker == null)
            {
                var found = GameObject.Find("RobotEeReferenceMarker");
                if (found != null)
                {
                    m_testMarker = found;
                }
                else if (AutoCreateMarker)
                {
                    CreateMarker();
                }
            }

            if (m_testMarker == null)
                return;

            var preserveMarkerPose =
                EnableEeRelativeSync &&
                m_eeRelativeSyncInitialized &&
                m_flow != null &&
                m_flow.CurrentStep == EeCalibrationFlowController.Step.Step4_Operate;

            if (preserveMarkerPose)
            {
                m_testMarker.transform.localScale = MarkerScale;
                if (!m_testMarker.activeSelf)
                    m_testMarker.SetActive(true);
                if (ForceEffectCenterMarker == null)
                    ForceEffectCenterMarker = m_testMarker.transform;
                return;
            }

            m_testMarker.transform.SetParent(null, true);

            if (RobotEeTarget != null)
            {
                var worldCenter = m_hasLocalEeOffset
                    ? RobotEeTarget.TransformPoint(m_offsetFromRobotEeLocal)
                    : RobotEeTarget.position + m_offsetFromRobotEe;
                m_testMarker.transform.position = worldCenter;
                m_testMarker.transform.rotation = Quaternion.identity;
            }
            else
            {
                m_testMarker.transform.position = m_capturedEeWorldPosition;
                m_testMarker.transform.rotation = Quaternion.identity;
            }

            m_testMarker.transform.localScale = MarkerScale;

            if (!m_testMarker.activeSelf)
                m_testMarker.SetActive(true);

            if (ForceEffectCenterMarker == null)
                ForceEffectCenterMarker = m_testMarker.transform;
        }

        private void EnsureForceEffectObjects()
        {
            var waveCount = Mathf.Max(1, ForceWaveCount);
            if (m_forceWaveLines != null && m_forceWaveLines.Length == waveCount)
                return;

            if (m_forceEffectRoot != null)
                Destroy(m_forceEffectRoot.gameObject);

            var root = new GameObject("ForceWavePreview");
            m_forceEffectRoot = root.transform;
            m_forceWaveLines = new LineRenderer[waveCount];

            for (int i = 0; i < waveCount; i++)
            {
                var lineObj = new GameObject($"Wave_{i}");
                lineObj.transform.SetParent(m_forceEffectRoot, false);

                var lr = lineObj.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = false;
                lr.alignment = LineAlignment.View;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 4;
                lr.numCornerVertices = 4;
                lr.material = new Material(Shader.Find("Sprites/Default"));

                m_forceWaveLines[i] = lr;
            }

            SetForceEffectVisible(false);
        }

        private void DrawWaveArcHorizontal(LineRenderer line, Vector3 center, float ringRadius, float width, Color color)
        {
            var segments = Mathf.Max(6, ForceWaveSegments);
            line.positionCount = segments + 1;
            line.startWidth = width;
            line.endWidth = width;
            line.startColor = color;
            line.endColor = color;

            var side = Vector3.right;
            var forward = Vector3.forward;
            var ringCenter = center;

            for (int i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var angle = t * Mathf.PI * 2f;
                var radialDir = (side * Mathf.Cos(angle) + forward * Mathf.Sin(angle)).normalized;
                var p = ringCenter + (radialDir * ringRadius);
                line.SetPosition(i, p);
            }
        }

        private void SetForceEffectVisible(bool visible)
        {
            if (m_forceEffectRoot != null && m_forceEffectRoot.gameObject.activeSelf != visible)
                m_forceEffectRoot.gameObject.SetActive(visible);
        }

        private void UpdateControllerHaptics()
        {
            if (!EnableForceHaptics || !m_referenceCaptured)
            {
                StopControllerHaptics();
                return;
            }

            if (m_flow == null || m_flow.CurrentStep != EeCalibrationFlowController.Step.Step4_Operate)
            {
                StopControllerHaptics();
                return;
            }

            if (m_rosControllerPublisher == null || !m_rosControllerPublisher.HasFreshForceFeedback)
            {
                StopControllerHaptics();
                return;
            }

            var scalar = m_rosControllerPublisher.ForceFeedbackScalar;
            if (scalar <= ForceScalarMin)
            {
                StopControllerHaptics();
                return;
            }

            var t = Mathf.InverseLerp(ForceScalarMin, ForceScalarMax, Mathf.Clamp(scalar, ForceScalarMin, ForceScalarMax));
            var curved = Mathf.Pow(t, Mathf.Max(1.01f, HapticsResponseExponent));
            var amplitude = Mathf.Lerp(HapticsMinAmplitude, HapticsMaxAmplitude, curved);
            OVRInput.SetControllerVibration(
                Mathf.Clamp01(HapticsFrequency),
                Mathf.Clamp01(amplitude),
                OVRInput.Controller.RTouch);
        }

        private void StopControllerHaptics()
        {
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        }

        private void CaptureEeFromController()
        {
            var anchor = GetControllerAnchor();
            if (anchor == null)
            {
                Debug.LogWarning("[EeReferenceCalibration] Controller anchor not found.");
                return;
            }

            var robotEeWorld = RobotEeTarget != null ? RobotEeTarget.position : Vector3.zero;
            var controllerWorld = anchor.position;
            if (RobotEeTarget != null)
            {
                m_offsetFromRobotEe = controllerWorld - robotEeWorld;
                m_offsetFromRobotEeLocal = RobotEeTarget.InverseTransformPoint(controllerWorld);
                m_hasLocalEeOffset = true;
            }
            else
            {
                // EEターゲット未解決でもStep2でworld固定できるようにする。
                m_offsetFromRobotEe = Vector3.zero;
                m_offsetFromRobotEeLocal = Vector3.zero;
                m_hasLocalEeOffset = false;
            }
            m_capturedEeWorldPosition = controllerWorld;

            if (AutoCreateMarker)
            {
                CreateMarker();
            }

            if (m_testMarker != null)
            {
                m_testMarker.transform.SetParent(null, true);
                m_testMarker.transform.position = controllerWorld;
                m_testMarker.transform.rotation = Quaternion.identity;
                m_testMarker.transform.localScale = MarkerScale;
                if (ForceEffectCenterMarker == null)
                    ForceEffectCenterMarker = m_testMarker.transform;
            }

            m_referenceCaptured = true;
            m_waitingForEeCapture = false;
            UpdatePrompt();

            if (RobotEeTarget == null)
                Debug.LogWarning("[EeReferenceCalibration] RobotEeTarget is null. Captured EE in world-space fallback mode.");

            Debug.Log($"[EeReferenceCalibration] Captured EE reference. robotEE={robotEeWorld}, controller={controllerWorld}, offset={m_offsetFromRobotEe}");
        }

        private void CreateMarker()
        {
            if (m_testMarker != null)
                return;

            m_testMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m_testMarker.name = "RobotEeReferenceMarker";
            var renderer = m_testMarker.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = new Material(Shader.Find("Standard"));
                renderer.material.color = Color.yellow;
            }
        }

        private Transform GetControllerAnchor()
        {
            if (ControllerAnchor != null)
                return ControllerAnchor;

            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null)
                return null;

            if (rig.rightHandAnchor != null)
                return rig.rightHandAnchor;

            if (rig.rightControllerAnchor != null)
                return rig.rightControllerAnchor;

            return null;
        }

        private Transform FindRobotEeTarget()
        {
            var names = new[]
            {
                "LINK_6",
                "link_6",
                "ee",
                "tool0",
                "tool",
                "end_effector",
                "end effector",
                "robot_ee",
                "EE"
            };
            foreach (var name in names)
            {
                var t = GameObject.Find(name)?.transform;
                if (t != null && !IsInvalidEeTarget(t))
                    return t;
            }

            // RosRobotVisualizer commonly creates runtime objects with LINK_* names.
            var visualizer = GameObject.Find("RosRobotVisualizer");
            if (visualizer != null)
            {
                foreach (var t in visualizer.GetComponentsInChildren<Transform>(true))
                {
                    var n = t.name.ToLower();
                    if ((t.name == "LINK_6" || n.Contains("link_6")) && !IsInvalidEeTarget(t))
                        return t;
                }
            }

            foreach (var t in FindObjectsByType<Transform>())
            {
                var n = t.name.ToLower();
                if (IsInvalidEeTarget(t))
                    continue;

                // 過検出を避けるため、末端リンク候補のみを厳しめに拾う。
                if (n.Contains("link_6") || n.Contains("end_effector") || n.Contains("tool0") || n == "ee" || n == "robot_ee")
                {
                    return t;
                }
            }

            return null;
        }

        private bool IsInvalidEeTarget(Transform t)
        {
            if (t == null)
                return true;

            var n = t.name.ToLower();
            if (n.Contains("controller") || n.Contains("handanchor") || n.Contains("hand_anchor") || n.Contains("eyeanchor") || n.Contains("camera"))
                return true;

            // OVRCameraRig配下はEE候補にしない。
            var p = t;
            while (p != null)
            {
                var pn = p.name.ToLower();
                if (pn.Contains("ovrcamerarig") || pn.Contains("tracking_space") || pn.Contains("leftcontrolleranchor") || pn.Contains("rightcontrolleranchor"))
                    return true;
                p = p.parent;
            }

            return false;
        }

        private void OnDestroy()
        {
            StopControllerHaptics();

            if (m_promptRoot != null)
                Destroy(m_promptRoot.gameObject);

            if (m_forceEffectRoot != null)
                Destroy(m_forceEffectRoot.gameObject);
        }
    }
}
