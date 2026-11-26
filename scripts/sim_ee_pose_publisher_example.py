#!/usr/bin/env python3
"""
SIM side reference publisher for Unity EE sync.

Required topic contract for Unity:
- Topic: /divided_robot/ee_pose
- Type : geometry_msgs/PoseStamped
- frame_id: LINK_0

Message shape:
header:
  stamp: {secs, nsecs}
  frame_id: "LINK_0"
pose:
  position: {x, y, z}
  orientation: {x, y, z, w}

Use this script in simulator side as:
1) A runnable test publisher (synthetic motion), or
2) A template to replace with real robot/sim EE pose values.
"""

import math
import rospy
from geometry_msgs.msg import PoseStamped


def publish_example():
    rospy.init_node("sim_ee_pose_publisher_example")

    topic = rospy.get_param("~topic", "/divided_robot/ee_pose")
    frame_id = rospy.get_param("~frame_id", "LINK_0")
    rate_hz = float(rospy.get_param("~rate", 60.0))

    pub = rospy.Publisher(topic, PoseStamped, queue_size=10)
    rate = rospy.Rate(rate_hz)

    rospy.loginfo("Publishing EE pose topic=%s frame_id=%s rate=%.1f", topic, frame_id, rate_hz)

    # Base pose around which we create small synthetic motion.
    base_x = float(rospy.get_param("~base_x", 0.45))
    base_y = float(rospy.get_param("~base_y", 0.00))
    base_z = float(rospy.get_param("~base_z", 0.25))

    # Synthetic motion scale for quick visual validation in Unity.
    amp_xy = float(rospy.get_param("~amp_xy", 0.03))
    amp_z = float(rospy.get_param("~amp_z", 0.01))

    t0 = rospy.Time.now().to_sec()

    while not rospy.is_shutdown():
        t = rospy.Time.now().to_sec() - t0

        msg = PoseStamped()
        msg.header.stamp = rospy.Time.now()
        msg.header.frame_id = frame_id

        # --- Replace below with real simulator EE position ---
        msg.pose.position.x = base_x + amp_xy * math.cos(0.7 * t)
        msg.pose.position.y = base_y + amp_xy * math.sin(0.7 * t)
        msg.pose.position.z = base_z + amp_z * math.sin(1.4 * t)

        # --- Replace below with real simulator EE orientation quaternion ---
        # Example: yaw-only orientation (normalized quaternion)
        yaw = 0.6 * math.sin(0.5 * t)
        msg.pose.orientation.x = 0.0
        msg.pose.orientation.y = 0.0
        msg.pose.orientation.z = math.sin(yaw * 0.5)
        msg.pose.orientation.w = math.cos(yaw * 0.5)

        pub.publish(msg)
        rate.sleep()


if __name__ == "__main__":
    try:
        publish_example()
    except rospy.ROSInterruptException:
        pass
