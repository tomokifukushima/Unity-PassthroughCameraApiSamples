using UnityEngine;
using UnityEngine.UI;
using PassthroughCameraSamples.IrslMarker;
using System.Text.RegularExpressions;
using System;

namespace PassthroughCameraSamples.IrslTest
{
    public class EeCalibrationFlowController : MonoBehaviour
    {
        public enum Step
        {
            Step1_AprilTag,
            Step2_CaptureEe,
            Step3_EeFixed,
            Step4_Operate
        }

        [Header("UI")]
        public Canvas CanvasRoot;
        public Text StepText;
        public Text TagInfoText;

        [Header("UI Tuning - Canvas")]
        public int CanvasSortingOrder = 5000;
        public Vector2 StepCanvasPosition = new Vector2(12f, -10f);
        public Vector2 StepCanvasSize = new Vector2(900f, 140f);
        public int StepCanvasFontSize = 64;
        public Color StepCanvasColor = Color.yellow;
        public FontStyle StepCanvasFontStyle = FontStyle.Bold;

        public Vector2 TagCanvasPosition = new Vector2(40f, -250f);
        public Vector2 TagCanvasSize = new Vector2(900f, 100f);
        public int TagCanvasFontSize = 42;
        public Color TagCanvasColor = Color.cyan;
        public FontStyle TagCanvasFontStyle = FontStyle.Bold;

        [Header("UI Tuning - World Fallback")]
        public bool EnableWorldFallback = true;
        public Vector3 WorldUiLocalPosition = new Vector3(-0.30f, 0.19f, 0.7f);
        public Vector3 StepWorldLocalPosition = Vector3.zero;
        public Vector3 TagWorldLocalPosition = new Vector3(0f, -0.18f, 0f);

        public int StepWorldFontSize = 96;
        public float StepWorldCharacterSize = 0.0036f;
        public Color StepWorldColor = Color.yellow;
        public FontStyle StepWorldFontStyle = FontStyle.Bold;

        public int TagWorldFontSize = 60;
        public float TagWorldCharacterSize = 0.0032f;
        public Color TagWorldColor = Color.cyan;
        public FontStyle TagWorldFontStyle = FontStyle.Bold;

        [Header("UI Tuning - OnGUI Fallback")]
        public bool EnableOnGuiFallback = true;
        public Vector2 OnGuiOrigin = new Vector2(24f, 24f);
        public int OnGuiStepFontSize = 64;
        public int OnGuiTagFontSize = 54;

        [Header("Flow")]
        public EeReferenceCalibration EeReference;

        [Header("Text Content")]
        [TextArea] public string Step1Label = "Step1";
        [TextArea] public string Step2Label = "Step2";
        [TextArea] public string Step3Label = "Step3";
        [TextArea] public string Step4Label = "Step4";

        private Step m_step = Step.Step1_AprilTag;
        private AprilTagCalibration m_aprilTag;
        private bool m_requireReleaseBeforeOperate = false;
        private TextMesh m_stepWorldText;
        private TextMesh m_tagInfoWorldText;
        private Transform m_worldUiRoot;
        private GUIStyle m_onGuiStepStyle;
        private GUIStyle m_onGuiTagStyle;
        private bool m_enterOperateRequested = false;

        public Step CurrentStep => m_step;
        public bool IsOperateMode => m_step == Step.Step4_Operate;
        public bool IsReadyForOperateTransition => m_step == Step.Step3_EeFixed;
        public event Action OnOperateModeEntered;

        private void Start()
        {
            m_aprilTag = FindAnyObjectByType<AprilTagCalibration>();
            if (EeReference == null)
                EeReference = FindAnyObjectByType<EeReferenceCalibration>();

            BuildUi();
            ApplyUiTuning();
            UpdateStepText();
            UpdateTagInfoText();
        }

        private void Update()
        {
            if (m_aprilTag == null)
                m_aprilTag = FindAnyObjectByType<AprilTagCalibration>();
            if (EeReference == null)
                EeReference = FindAnyObjectByType<EeReferenceCalibration>();

            // XR起動直後は Camera.main が遅れて出ることがあるため、
            // Start で作れなかったフォールバックUIをここで再試行する。
            if (EnableWorldFallback && m_worldUiRoot == null)
                BuildWorldFallbackUi();

            ApplyUiTuning();

            if (m_step == Step.Step1_AprilTag)
            {
                // Step1: AprilTag is visible and user presses A to lock calibration.
                if (m_aprilTag != null && m_aprilTag.IsCalibrated)
                {
                    m_step = Step.Step2_CaptureEe;
                    UpdateStepText();
                }
            }

            if (m_step == Step.Step2_CaptureEe)
            {
                // Step2 completion is owned by EeReferenceCalibration.
                var referenceCaptured = EeReference != null && EeReference.IsReferenceCaptured;
                if (referenceCaptured)
                {
                    // EE固定直後は、固定時に押したAの持ち越し入力を無効化する。
                    m_requireReleaseBeforeOperate = true;
                    m_step = Step.Step3_EeFixed;
                    UpdateStepText();
                }
            }

            if (m_step == Step.Step3_EeFixed)
            {
                // Step3: EE固定完了後、A押下で操作モードへ。
                if (m_requireReleaseBeforeOperate)
                {
                    if (!OVRInput.Get(OVRInput.Button.One))
                        m_requireReleaseBeforeOperate = false;
                }
                else if (OVRInput.GetDown(OVRInput.Button.One) || m_enterOperateRequested)
                {
                    EnterOperateMode();
                }
            }

            UpdateTagInfoText();
        }

        public void RequestEnterOperateMode()
        {
            m_enterOperateRequested = true;
        }

        private void EnterOperateMode()
        {
            m_step = Step.Step4_Operate;
            m_enterOperateRequested = false;
            UpdateStepText();
            OnOperateModeEntered?.Invoke();
        }

        private void BuildUi()
        {
            if (CanvasRoot == null)
            {
                var canvasObj = new GameObject("EeCalibrationCanvas");
                canvasObj.transform.SetParent(transform, false);
                CanvasRoot = canvasObj.AddComponent<Canvas>();
                CanvasRoot.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasRoot.overrideSorting = true;
                CanvasRoot.sortingOrder = CanvasSortingOrder;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }

            if (StepText == null)
            {
                var stepObj = new GameObject("StepText");
                stepObj.transform.SetParent(CanvasRoot.transform, false);
                var rt = stepObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.0f, 1.0f);
                rt.anchorMax = new Vector2(0.0f, 1.0f);
                rt.pivot = new Vector2(0.0f, 1.0f);
                rt.anchoredPosition = StepCanvasPosition;
                rt.sizeDelta = StepCanvasSize;
                StepText = stepObj.AddComponent<Text>();
                StepText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                StepText.fontSize = StepCanvasFontSize;
                StepText.color = StepCanvasColor;
                StepText.fontStyle = StepCanvasFontStyle;
                StepText.alignment = TextAnchor.MiddleLeft;
            }

            if (TagInfoText == null)
            {
                var tagObj = new GameObject("TagInfoText");
                tagObj.transform.SetParent(CanvasRoot.transform, false);
                var rt = tagObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.0f, 1.0f);
                rt.anchorMax = new Vector2(0.0f, 1.0f);
                rt.pivot = new Vector2(0.0f, 1.0f);
                rt.anchoredPosition = TagCanvasPosition;
                rt.sizeDelta = TagCanvasSize;
                TagInfoText = tagObj.AddComponent<Text>();
                TagInfoText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                TagInfoText.fontSize = TagCanvasFontSize;
                TagInfoText.fontStyle = TagCanvasFontStyle;
                TagInfoText.color = TagCanvasColor;
                TagInfoText.alignment = TextAnchor.MiddleLeft;
            }

            BuildWorldFallbackUi();
        }

        private void BuildWorldFallbackUi()
        {
            var cam = Camera.main;
            if (cam == null || m_worldUiRoot != null)
                return;

            var root = new GameObject("EeStepWorldUi");
            root.transform.SetParent(cam.transform, false);
            root.transform.localPosition = WorldUiLocalPosition;
            root.transform.localRotation = Quaternion.identity;
            m_worldUiRoot = root.transform;

            var stepObj = new GameObject("StepWorldText");
            stepObj.transform.SetParent(root.transform, false);
            stepObj.transform.localPosition = StepWorldLocalPosition;
            m_stepWorldText = stepObj.AddComponent<TextMesh>();
            m_stepWorldText.fontSize = StepWorldFontSize;
            m_stepWorldText.characterSize = StepWorldCharacterSize;
            m_stepWorldText.fontStyle = StepWorldFontStyle;
            m_stepWorldText.anchor = TextAnchor.UpperLeft;
            m_stepWorldText.alignment = TextAlignment.Left;
            m_stepWorldText.color = StepWorldColor;

            var tagObj = new GameObject("TagInfoWorldText");
            tagObj.transform.SetParent(root.transform, false);
            tagObj.transform.localPosition = TagWorldLocalPosition;
            m_tagInfoWorldText = tagObj.AddComponent<TextMesh>();
            m_tagInfoWorldText.fontSize = TagWorldFontSize;
            m_tagInfoWorldText.characterSize = TagWorldCharacterSize;
            m_tagInfoWorldText.fontStyle = TagWorldFontStyle;
            m_tagInfoWorldText.anchor = TextAnchor.UpperLeft;
            m_tagInfoWorldText.alignment = TextAlignment.Left;
            m_tagInfoWorldText.color = TagWorldColor;
        }

        private void ApplyUiTuning()
        {
            if (EnableWorldFallback && m_worldUiRoot == null)
                BuildWorldFallbackUi();

            if (CanvasRoot != null)
            {
                CanvasRoot.overrideSorting = true;
                CanvasRoot.sortingOrder = CanvasSortingOrder;
            }

            if (StepText != null)
            {
                StepText.enabled = true;
                if (StepText.gameObject != null && !StepText.gameObject.activeSelf)
                    StepText.gameObject.SetActive(true);

                var rt = StepText.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.0f, 1.0f);
                    rt.anchorMax = new Vector2(0.0f, 1.0f);
                    rt.pivot = new Vector2(0.0f, 1.0f);
                    rt.anchoredPosition = StepCanvasPosition;
                    rt.sizeDelta = StepCanvasSize;
                }

                StepText.fontSize = StepCanvasFontSize;
                StepText.color = StepCanvasColor;
                StepText.fontStyle = StepCanvasFontStyle;
                StepText.alignment = TextAnchor.MiddleLeft;
            }

            if (TagInfoText != null)
            {
                TagInfoText.enabled = true;
                if (TagInfoText.gameObject != null && !TagInfoText.gameObject.activeSelf)
                    TagInfoText.gameObject.SetActive(true);

                var rt = TagInfoText.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.0f, 1.0f);
                    rt.anchorMax = new Vector2(0.0f, 1.0f);
                    rt.pivot = new Vector2(0.0f, 1.0f);
                    rt.anchoredPosition = TagCanvasPosition;
                    rt.sizeDelta = TagCanvasSize;
                }

                TagInfoText.fontSize = TagCanvasFontSize;
                TagInfoText.fontStyle = TagCanvasFontStyle;
                TagInfoText.color = TagCanvasColor;
                TagInfoText.alignment = TextAnchor.MiddleLeft;
            }

            if (m_worldUiRoot != null)
            {
                m_worldUiRoot.gameObject.SetActive(EnableWorldFallback);
                if (EnableWorldFallback)
                {
                    m_worldUiRoot.localPosition = WorldUiLocalPosition;
                    m_worldUiRoot.localRotation = Quaternion.identity;
                }
            }

            if (m_stepWorldText != null)
            {
                m_stepWorldText.transform.localPosition = StepWorldLocalPosition;
                m_stepWorldText.fontSize = StepWorldFontSize;
                m_stepWorldText.characterSize = StepWorldCharacterSize;
                m_stepWorldText.fontStyle = StepWorldFontStyle;
                m_stepWorldText.color = StepWorldColor;
            }

            if (m_tagInfoWorldText != null)
            {
                m_tagInfoWorldText.transform.localPosition = TagWorldLocalPosition;
                m_tagInfoWorldText.fontSize = TagWorldFontSize;
                m_tagInfoWorldText.characterSize = TagWorldCharacterSize;
                m_tagInfoWorldText.fontStyle = TagWorldFontStyle;
                m_tagInfoWorldText.color = TagWorldColor;
            }
        }

        private void OnGUI()
        {
            if (!EnableOnGuiFallback || !Application.isPlaying)
                return;

            // 通常UI（Canvas側）が生成済みなら、OnGUIフォールバックは描画しない。
            // フォールバックは「UIが全く見えない」緊急時のみ使用する。
            if (StepText != null && TagInfoText != null)
                return;

            EnsureOnGuiStyles();

            var step = Step1Label;
            if (m_step == Step.Step2_CaptureEe) step = Step2Label;
            if (m_step == Step.Step3_EeFixed) step = Step3Label;
            if (m_step == Step.Step4_Operate) step = Step4Label;

            var tag = BuildTagInfoText();

            var x = OnGuiOrigin.x;
            var y = OnGuiOrigin.y;

            GUI.Label(new Rect(x, y, 700f, 90f), step, m_onGuiStepStyle);
            GUI.Label(new Rect(x, y + 76f, 900f, 100f), tag, m_onGuiTagStyle);
        }

        private void EnsureOnGuiStyles()
        {
            if (m_onGuiStepStyle == null)
                m_onGuiStepStyle = new GUIStyle(GUI.skin.label);
            if (m_onGuiTagStyle == null)
                m_onGuiTagStyle = new GUIStyle(GUI.skin.label);

            m_onGuiStepStyle.fontSize = OnGuiStepFontSize;
            m_onGuiStepStyle.fontStyle = FontStyle.Bold;
            m_onGuiStepStyle.normal.textColor = Color.yellow;

            m_onGuiTagStyle.fontSize = OnGuiTagFontSize;
            m_onGuiTagStyle.fontStyle = FontStyle.Bold;
            m_onGuiTagStyle.normal.textColor = Color.cyan;
        }

        private void UpdateStepText()
        {
            if (StepText == null)
                return;

            switch (m_step)
            {
                case Step.Step1_AprilTag:
                    StepText.text = Step1Label;
                    if (m_stepWorldText != null) m_stepWorldText.text = Step1Label;
                    break;
                case Step.Step2_CaptureEe:
                    StepText.text = Step2Label;
                    if (m_stepWorldText != null) m_stepWorldText.text = Step2Label;
                    break;
                case Step.Step3_EeFixed:
                    StepText.text = Step3Label;
                    if (m_stepWorldText != null) m_stepWorldText.text = Step3Label;
                    break;
                case Step.Step4_Operate:
                    StepText.text = Step4Label;
                    if (m_stepWorldText != null) m_stepWorldText.text = Step4Label;
                    break;
            }
        }


        private void UpdateTagInfoText()
        {
            var text = BuildTagInfoText();

            if (TagInfoText != null)
                TagInfoText.text = text;

            if (m_tagInfoWorldText != null)
                m_tagInfoWorldText.text = text;
        }

        private string BuildTagInfoText()
        {
            if (m_aprilTag == null || string.IsNullOrEmpty(m_aprilTag.StatusText))
                return "TAG:-  dist=--.--m";

            var status = m_aprilTag.StatusText;
            var m = Regex.Match(status, @"Tag\s*(\d+)\s*dist\s*=\s*([0-9]+\.[0-9]+)m", RegexOptions.IgnoreCase);
            if (m.Success)
                return $"TAG:{m.Groups[1].Value}  dist={m.Groups[2].Value}m";

            m = Regex.Match(status, @"detected=\[([^\]]*)\].*target=(\d+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var detected = m.Groups[1].Value;
                var target = m.Groups[2].Value;
                return $"TAG:{target}  detected=[{detected}]";
            }

            return "TAG:-  dist=--.--m";
        }

        private void OnDestroy()
        {
            if (m_worldUiRoot != null)
                Destroy(m_worldUiRoot.gameObject);
        }
    }
}
