using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Gestures;

namespace ProyectoAR.Hands
{
    /// <summary>
    /// Detects one static hand gesture (an <see cref="XRHandShape"/> or <see cref="XRHandPose"/>
    /// asset) on one hand and exposes the hand's palm / index finger poses in world space.
    /// Unlike the XR Hands sample's StaticHandGesture, it has no UI dependencies.
    /// </summary>
    public sealed class HandGestureDetector : MonoBehaviour
    {
        const int k_VelocitySamples = 6;

        [SerializeField]
        XRHandTrackingEvents m_HandTrackingEvents;

        [SerializeField, Tooltip("XR Origin of the rig; joint poses are relative to its tracking space.")]
        XROrigin m_Origin;

        [SerializeField, Tooltip("An XRHandShape or XRHandPose asset.")]
        ScriptableObject m_HandShapeOrPose;

        [SerializeField, Tooltip("Seconds the shape must be held before the gesture is performed.")]
        float m_MinimumHoldTime = 0.15f;

        XRHandShape m_HandShape;
        XRHandPose m_HandPose;
        GestureHoldTracker m_Tracker;
        readonly VelocityEstimator m_PalmVelocity = new VelocityEstimator(k_VelocitySamples);

        /// <summary>Raised once when the gesture starts being held.</summary>
        public event Action<HandGestureDetector> Performed;

        /// <summary>Raised once when a performed gesture is released or tracking is lost.</summary>
        public event Action<HandGestureDetector> Ended;

        public XRHandTrackingEvents HandTrackingEvents
        {
            get => m_HandTrackingEvents;
            set => m_HandTrackingEvents = value;
        }

        public XROrigin Origin
        {
            get => m_Origin;
            set => m_Origin = value;
        }

        public ScriptableObject HandShapeOrPose
        {
            get => m_HandShapeOrPose;
            set => m_HandShapeOrPose = value;
        }

        public float MinimumHoldTime
        {
            get => m_MinimumHoldTime;
            set => m_MinimumHoldTime = Mathf.Max(0f, value);
        }

        public bool IsPerformed => m_Tracker != null && m_Tracker.IsPerformed;

        /// <summary>Palm pose in world space; its up axis points out of the palm's back.</summary>
        public Pose PalmPose { get; private set; }

        /// <summary>Index finger tip pose in world space.</summary>
        public Pose IndexTipPose { get; private set; }

        /// <summary>World direction from the index proximal joint to its tip.</summary>
        public Vector3 IndexDirection { get; private set; } = Vector3.forward;

        /// <summary>Smoothed world-space velocity of the palm.</summary>
        public Vector3 PalmVelocity => m_PalmVelocity.Velocity;

        void OnEnable()
        {
            m_HandShape = m_HandShapeOrPose as XRHandShape;
            m_HandPose = m_HandShapeOrPose as XRHandPose;
            if (m_HandTrackingEvents == null || m_Origin == null || (m_HandShape == null && m_HandPose == null))
            {
                Debug.LogError($"{nameof(HandGestureDetector)} on '{name}' needs hand tracking events, " +
                               "an XR Origin and an XRHandShape or XRHandPose asset.", this);
                enabled = false;
                return;
            }

            if (m_HandPose != null && m_HandPose.relativeOrientation != null && m_Origin.Camera != null)
                m_HandPose.relativeOrientation.targetTransform = m_Origin.Camera.transform;

            m_Tracker = new GestureHoldTracker(m_MinimumHoldTime);
            m_HandTrackingEvents.jointsUpdated.AddListener(OnJointsUpdated);
            m_HandTrackingEvents.trackingLost.AddListener(OnTrackingLost);
        }

        void OnDisable()
        {
            if (m_HandTrackingEvents != null)
            {
                m_HandTrackingEvents.jointsUpdated.RemoveListener(OnJointsUpdated);
                m_HandTrackingEvents.trackingLost.RemoveListener(OnTrackingLost);
            }

            ForceEnd();
        }

        void OnJointsUpdated(XRHandJointsUpdatedEventArgs args)
        {
            UpdateJointPoses(args.hand);

            var detected = m_HandTrackingEvents.handIsTracked &&
                           (m_HandShape != null ? m_HandShape.CheckConditions(args) : m_HandPose.CheckConditions(args));
            Dispatch(m_Tracker.Update(detected, Time.time));
        }

        void OnTrackingLost() => ForceEnd();

        void ForceEnd()
        {
            m_PalmVelocity.Clear();
            if (m_Tracker != null)
                Dispatch(m_Tracker.Update(false, Time.time));
        }

        void Dispatch(GestureTransition transition)
        {
            if (transition == GestureTransition.Performed)
                Performed?.Invoke(this);
            else if (transition == GestureTransition.Ended)
                Ended?.Invoke(this);
        }

        void UpdateJointPoses(XRHand hand)
        {
            var trackingSpace = TrackingSpace();
            var spacePose = new Pose(trackingSpace.position, trackingSpace.rotation);

            if (hand.GetJoint(XRHandJointID.Palm).TryGetPose(out var palm))
            {
                PalmPose = palm.GetTransformedBy(spacePose);
                m_PalmVelocity.AddSample(PalmPose.position, Time.time);
            }

            if (hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var tip) &&
                hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out var proximal))
            {
                IndexTipPose = tip.GetTransformedBy(spacePose);
                var direction = IndexTipPose.position - proximal.GetTransformedBy(spacePose).position;
                if (direction.sqrMagnitude > 1e-6f)
                    IndexDirection = direction.normalized;
            }
        }

        // Tracked poses (head, hands) are local to the Camera Offset object of the rig.
        Transform TrackingSpace() =>
            m_Origin.CameraFloorOffsetObject != null ? m_Origin.CameraFloorOffsetObject.transform : m_Origin.transform;
    }
}
