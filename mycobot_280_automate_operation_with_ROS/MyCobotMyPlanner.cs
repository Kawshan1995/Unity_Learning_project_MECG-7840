using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Geometry;
using RosMessageTypes.NiryoMoveit;
using System.Collections;

public class MyCobotMyPlanner : MonoBehaviour
{
    [Header("ROS Settings")]
    private ROSConnection ros;

    [Header("Movement Targets")]
    public Transform Target;
    public Transform TargetPlacement;
    public Transform PrePickApproach;
    public Transform PostPickRetract;
    public Transform PrePlaceApproach;
    public Transform HomePosition;

    [Header("Gripper Settings")]
    public ArticulationBody LeftGripperFinger;
    public ArticulationBody RightGripperFinger;

    [Header("Advanced Settings")]
    [SerializeField] private string topicName = "niryo_moveit";
    [SerializeField] private float gripperOpenAngle = -0.5f;
    [SerializeField] private float gripperClosedAngle = 0.5f;
    [SerializeField] private float movementDelay = 3.0f;
    [SerializeField] private float gripperDelay = 2.0f;

    private bool isExecuting = false;

    void Start()
    {
        Debug.Log("=== MyCobotMyPlanner Starting ===");

        ros = ROSConnection.GetOrCreateInstance();
        Debug.Log("ROS Connection acquired");

        ros.RegisterPublisher<NiryoMoveitJointsMsg>(topicName);
        Debug.Log($"Publisher registered for topic: {topicName}");

        SetGripper(gripperOpenAngle);
        Debug.Log("Gripper initialized to OPEN position");

        ValidateSetup();
    }

    private void ValidateSetup()
    {
        Debug.Log("=== Validating Setup ===");

        bool isValid = true;

        if (Target == null) { Debug.LogError("TARGET is not assigned!"); isValid = false; }
        if (TargetPlacement == null) { Debug.LogError("TARGET PLACEMENT is not assigned!"); isValid = false; }
        if (PrePickApproach == null) { Debug.LogError("PRE-PICK APPROACH is not assigned!"); isValid = false; }
        if (PostPickRetract == null) { Debug.LogError("POST-PICK RETRACT is not assigned!"); isValid = false; }
        if (PrePlaceApproach == null) { Debug.LogError("PRE-PLACE APPROACH is not assigned!"); isValid = false; }
        if (HomePosition == null) { Debug.LogError("HOME POSITION is not assigned!"); isValid = false; }
        if (LeftGripperFinger == null) { Debug.LogError("LEFT GRIPPER FINGER is not assigned!"); isValid = false; }
        if (RightGripperFinger == null) { Debug.LogError("RIGHT GRIPPER FINGER is not assigned!"); isValid = false; }

        if (isValid)
        {
            Debug.Log(" All components properly assigned");
        }
        else
        {
            Debug.LogError("Setup incomplete! Please assign all components in Inspector");
        }
    }

    private PoseMsg TransformToPoseMsg(Transform target)
    {
        return new PoseMsg(
            new PointMsg(
                target.position.x,
                target.position.y,
                target.position.z
            ),
            new QuaternionMsg(
                -target.rotation.x,
                target.rotation.z,
                target.rotation.y,
                target.rotation.w
            )
        );
    }

    private void SendMoveCommand(Transform targetTransform, string movementName)
    {
        Debug.Log("--- Sending {movementName} Command ---");

        NiryoMoveitJointsMsg moveitJoints = new NiryoMoveitJointsMsg();

        moveitJoints.joints = new double[6] { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 };

        moveitJoints.pick_pose = TransformToPoseMsg(targetTransform);
        moveitJoints.place_pose = TransformToPoseMsg(targetTransform);

        ros.Publish(topicName, moveitJoints);

        Debug.Log(" Published {movementName} command to ROS");
        Debug.Log("  Position: ({targetTransform.position.x:F3}, {targetTransform.position.y:F3}, {targetTransform.position.z:F3})");
        Debug.Log("  Rotation: ({targetTransform.rotation.x:F3}, {targetTransform.rotation.y:F3}, {targetTransform.rotation.z:F3}, {targetTransform.rotation.w:F3})");
    }

    private void SetGripper(float angle)
    {
        Debug.Log($"Setting gripper to angle: {angle:F3} radians");

        if (LeftGripperFinger != null)
        {
            var leftDrive = LeftGripperFinger.xDrive;
            leftDrive.target = angle;
            LeftGripperFinger.xDrive = leftDrive;
        }

        if (RightGripperFinger != null)
        {
            var rightDrive = RightGripperFinger.xDrive;
            rightDrive.target = angle;
            RightGripperFinger.xDrive = rightDrive;
        }

        Debug.Log($"✓ Gripper command sent");
    }

    public void ExecutePickAndPlace()
    {
        if (isExecuting)
        {
            Debug.LogWarning("Pick and place already in progress!");
            return;
        }

        Debug.Log(" STARTING PICK AND PLACE SEQUENCE ");
        StartCoroutine(PickAndPlaceSequence());
    }

    private IEnumerator PickAndPlaceSequence()
    {
        isExecuting = true;

        Debug.Log("===============================================");
        Debug.Log("PHASE 1: PREPARATION");
        Debug.Log("===============================================");

        // Step 1: Open gripper
        Debug.Log("STEP 1: Opening gripper...");
        SetGripper(gripperOpenAngle);
        yield return new WaitForSeconds(gripperDelay);

        Debug.Log("===============================================");
        Debug.Log("PHASE 2: APPROACH TARGET");
        Debug.Log("===============================================");

        // Step 2: Move to pre-pick approach
        Debug.Log("STEP 2: Moving to PRE-PICK APPROACH position...");
        SendMoveCommand(PrePickApproach, "PRE-PICK APPROACH");
        yield return new WaitForSeconds(movementDelay);

        // Step 3: Move to target (pick position)
        Debug.Log("STEP 3: Moving to TARGET (pick position)...");
        SendMoveCommand(Target, "TARGET PICK");
        yield return new WaitForSeconds(movementDelay);

        Debug.Log("===============================================");
        Debug.Log("PHASE 3: PICK OBJECT");
        Debug.Log("===============================================");

        // Step 4: Close gripper (grab object)
        Debug.Log("STEP 4: Closing gripper to GRAB object...");
        SetGripper(gripperClosedAngle);
        yield return new WaitForSeconds(gripperDelay);

        // Step 5: Attach object to gripper (Unity physics)
        Debug.Log("STEP 5: Attaching object to gripper...");
        if (Target != null)
        {
            Target.SetParent(LeftGripperFinger.transform);
            Debug.Log(" Object attached to gripper");
        }

        // Step 6: Move to post-pick retract
        Debug.Log("STEP 6: Retracting from pick position...");
        SendMoveCommand(PostPickRetract, "POST-PICK RETRACT");
        yield return new WaitForSeconds(movementDelay);

        Debug.Log("===============================================");
        Debug.Log("PHASE 4: MOVE TO PLACE LOCATION");
        Debug.Log("===============================================");

        // Step 7: Move to pre-place approach  
        Debug.Log("STEP 7: Moving to PRE-PLACE APPROACH position...");
        SendMoveCommand(PrePlaceApproach, "PRE-PLACE APPROACH");
        yield return new WaitForSeconds(movementDelay);

        // Step 8: Move to placement location
        Debug.Log("STEP 8: Moving to PLACEMENT location...");
        SendMoveCommand(TargetPlacement, "TARGET PLACEMENT");
        yield return new WaitForSeconds(movementDelay);

        Debug.Log("===============================================");
        Debug.Log("PHASE 5: PLACE OBJECT");
        Debug.Log("===============================================");

        // Step 9: Open gripper (release object)
        Debug.Log("STEP 9: Opening gripper to RELEASE object...");
        SetGripper(gripperOpenAngle);
        yield return new WaitForSeconds(gripperDelay);

        // Step 10: Detach object from gripper
        Debug.Log("STEP 10: Detaching object from gripper...");
        if (Target != null)
        {
            Target.SetParent(null);
            Debug.Log(" Object detached from gripper");
        }

        Debug.Log("===============================================");
        Debug.Log("PHASE 6: RETURN HOME");
        Debug.Log("===============================================");

        // Step 11: Return to home position
        Debug.Log("STEP 11: Returning to HOME position...");
        SendMoveCommand(HomePosition, "HOME POSITION");
        yield return new WaitForSeconds(movementDelay);

        Debug.Log("===============================================");
        Debug.Log("PICK AND PLACE SEQUENCE COMPLETED");
        Debug.Log("===============================================");
        isExecuting = false;
    }

    [ContextMenu("Test Pick and Place")]
    private void TestPickAndPlace()
    {
        ExecutePickAndPlace();
    }
}
