// Copyright (c) Meta Platforms, Inc. and affiliates.
// Based on TactAR_APP Calibration.cs (https://github.com/xiaoxiaoxh/TactAR_APP)

using UnityEngine;

namespace PassthroughCameraSamples.IrslTest
{
    /// <summary>
    /// VR コントローラでロボット座標系を手動キャリブレーションする、E
    ///
    /// 操佁E(RosControllerPublisher から SwitchAlign を呼んで起勁E:
    ///   右 IndexTrigger 握りながらコントローラを横に振めE… 座標系を回転 (Y軸のみ)
    ///   左 IndexTrigger 握りながらコントローラを動かす  … 座標系を平行移勁E
    ///   A or X ボタン                                   … 座標軸ビジュアルを縮封E
    ///   B or Y ボタン                                   … 座標軸ビジュアルを拡大
    ///   左 or 右 Thumbstick クリチE��                    … 位置・スケールをリセチE��
    ///
    /// セチE��アチE�E:
    ///   1. 空の GameObject (侁E "CalibrationRoot") を作�Eし、このコンポ�EネントをアタチE��、E
    ///   2. 孁EGameObject として座標軸ビジュアル Prefab を作�Eし、m_coord に割り当てる、E
    ///      (単純な XYZ 軸矢印でよい。なければ空の GameObject でも動作すめE
    ///   3. RosControllerPublisher の m_calibration フィールドにこ�E GameObject を割り当てる、E
    /// </summary>
    public class Calibration : MonoBehaviour
    {
        public static Calibration instance;

        [Header("Axis Visualizer")]
        [Tooltip("キャリブレーション中に表示する座標軸 GameObject (子オブジェクト推奨)")]
        [SerializeField] private GameObject m_coord;

        [Tooltip("座標軸スケールの最小値")]
        [SerializeField] private float m_scaleMin = 0.1f;

        [Tooltip("座標軸スケールの変化量")]
        [SerializeField] private float m_scaleStep = 0.1f;

        private bool m_running = false;
        private Vector3 m_startPosRight;
        private Vector3 m_startPosLeft;
        private Vector3 m_startTransformPos;

        // -------------------------------------------------------

        private void Awake()
        {
            instance = this;
            m_running = false;
            if (m_coord != null) m_coord.SetActive(false);
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>キャリブレーションモードを刁E��替える、E/summary>
        public void SwitchAlign(bool run)
        {
            m_running = run;
            if (m_coord != null) m_coord.SetActive(run);
        }

        private void Update()
        {
            if (!m_running) return;

            // --- 回転: 右 IndexTrigger 握りながらコントローラを横に振めE---
            if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
                m_startPosRight = OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch);

            if (OVRInput.Get(OVRInput.RawButton.RIndexTrigger))
            {
                Vector3 offset = OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch) - m_startPosRight;
                offset.y = 0f; // Y 軸回転のみ
                if (offset.magnitude > 0.001f)
                    transform.LookAt(transform.position + offset);
            }

            // --- 移勁E 左 IndexTrigger 握りながらコントローラを動かす ---
            if (OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger))
            {
                m_startTransformPos = transform.position;
                m_startPosLeft = OVRInput.GetLocalControllerPosition(OVRInput.Controller.LTouch);
            }

            if (OVRInput.Get(OVRInput.RawButton.LIndexTrigger))
            {
                Vector3 offset = OVRInput.GetLocalControllerPosition(OVRInput.Controller.LTouch) - m_startPosLeft;
                transform.position = m_startTransformPos + offset;
            }

            // --- スケール縮封E A or X ---
            if (OVRInput.GetDown(OVRInput.RawButton.A) || OVRInput.GetDown(OVRInput.RawButton.X))
            {
                if (m_coord != null && m_coord.transform.localScale.magnitude > m_scaleMin)
                    m_coord.transform.localScale -= Vector3.one * m_scaleStep;
            }

            // --- スケール拡大: B or Y ---
            if (OVRInput.GetDown(OVRInput.RawButton.B) || OVRInput.GetDown(OVRInput.RawButton.Y))
            {
                if (m_coord != null)
                    m_coord.transform.localScale += Vector3.one * m_scaleStep;
            }

            // --- リセチE��: 左 or 右 Thumbstick クリチE�� ---
            if (OVRInput.GetDown(OVRInput.RawButton.LThumbstick) || OVRInput.GetDown(OVRInput.RawButton.RThumbstick))
            {
                transform.position = Vector3.zero;
                transform.rotation = Quaternion.identity;
                if (m_coord != null)
                    m_coord.transform.localScale = Vector3.one;
            }
        }

        // -------------------------------------------------------

        /// <summary>
        /// コントローラのトラチE��ング空間座標をキャリブレーション済み座標に変換する、E
        /// RosControllerPublisher.PublishPose から呼び出す、E
        /// </summary>
        public Vector3 GetPosition(Vector3 trackingPosition)
        {
            return transform.InverseTransformPoint(trackingPosition);
        }

        /// <summary>
        /// コントローラのトラチE��ング空間回転をキャリブレーション済み回転に変換する、E
        /// </summary>
        public Quaternion GetRotation(Quaternion trackingRotation)
        {
            return Quaternion.Inverse(transform.rotation) * trackingRotation;
        }
    }
}
