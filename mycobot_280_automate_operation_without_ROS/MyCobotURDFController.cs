using UnityEngine;
using System.Collections;

public class MyCobotURDFController : MonoBehaviour
{
    // --- Scene Objects (Assign in Inspector) ---
    [Header("Scene Objects")]
    public GameObject targetObject;
    public GameObject targetPlacement;
    public ArticulationBody endEffectorLink;

    // --- Robot Joints (Assign ALL in Inspector) ---
    [Header("Robot Joints (Assign ALL in Inspector)")]
    public ArticulationBody[] armJoints = new ArticulationBody[6];
    public ArticulationBody gripperLeftJoint;
    public ArticulationBody gripperRightJoint;

    // --- Robot Control Settings ---
    [Header("Control Settings")]
    [Tooltip("How long each major arm movement should take in seconds.")]
    public float movementDuration = 1.5f; // Replaces movementSpeed
    [Tooltip("How long it takes for the gripper to open or close in seconds.")]
    public float gripperActionTime = 0.5f;
    [Tooltip("The physical strength of the joints.")]
    public float stiffness = 10000f;
    [Tooltip("How much the joints resist oscillation.")]
    public float damping = 100f;
    [Tooltip("The target angle for the closed gripper state.")]
    public float gripperClosedAngle = 25.0f;
    [Tooltip("The target angle for the open gripper state.")]
    public float gripperOpenAngle = 0.0f;

    // --- Pre-defined Poses (Joint Angles in Degrees) ---
    [Header("IK Poses (in Degrees) - Find these for your scene!")]
    public float[] homeJointPositions = new float[6] { 0, 0, 0, 0, 0, 0 };
    public float[] approachPickPositions = new float[6] { 0, 30, -60, 0, 30, 0 };
    public float[] pickPositions = new float[6] { 0, 45, -90, 0, 45, 0 };
    public float[] approachPlacePositions = new float[6] { 90, 30, -60, 0, 30, 0 };
    public float[] placePositions = new float[6] { 90, 45, -90, 0, 45, 0 };

    private bool sequenceIsRunning = false;

    void Start()
    {
        // Apply physics properties to all joints to prevent collapsing
        foreach (var joint in armJoints)
        {
            var drive = joint.xDrive;
            drive.stiffness = stiffness;
            drive.damping = damping;
            joint.xDrive = drive;
        }
        var gripperLeftDrive = gripperLeftJoint.xDrive;
        gripperLeftDrive.stiffness = stiffness;
        gripperLeftDrive.damping = damping;
        gripperLeftJoint.xDrive = gripperLeftDrive;

        var gripperRightDrive = gripperRightJoint.xDrive;
        gripperRightDrive.stiffness = stiffness;
        gripperRightDrive.damping = damping;
        gripperRightJoint.xDrive = gripperRightDrive;

        // Start the sequence automatically
        StartCoroutine(PickAndPlaceRoutine());
    }

    IEnumerator PickAndPlaceRoutine()
    {
        if (sequenceIsRunning) yield break;
        sequenceIsRunning = true;

        Debug.Log("Starting sequence: Moving to Home");
        yield return StartCoroutine(MoveToJointPositions(homeJointPositions));
        yield return StartCoroutine(ControlGripper(false)); // Open gripper

        Debug.Log("Moving to Approach Pick");
        yield return StartCoroutine(MoveToJointPositions(approachPickPositions));

        Debug.Log("Moving to Pick");
        yield return StartCoroutine(MoveToJointPositions(pickPositions));

        Debug.Log("Closing Gripper");
        yield return StartCoroutine(ControlGripper(true)); // Close gripper
        targetObject.transform.SetParent(endEffectorLink.transform);
        yield return new WaitForSeconds(0.25f); // Brief pause after grabbing

        Debug.Log("Lifting Object");
        yield return StartCoroutine(MoveToJointPositions(approachPickPositions));

        Debug.Log("Moving to Approach Place");
        yield return StartCoroutine(MoveToJointPositions(approachPlacePositions));

        Debug.Log("Moving to Place");
        yield return StartCoroutine(MoveToJointPositions(placePositions));

        Debug.Log("Opening Gripper");
        yield return StartCoroutine(ControlGripper(false)); // Open gripper
        targetObject.transform.SetParent(null);
        yield return new WaitForSeconds(0.25f); // Brief pause after placing

        Debug.Log("Moving away from object");
        yield return StartCoroutine(MoveToJointPositions(approachPlacePositions));

        Debug.Log("Returning to Home. Sequence Complete.");
        yield return StartCoroutine(MoveToJointPositions(homeJointPositions));

        sequenceIsRunning = false;
    }

    IEnumerator MoveToJointPositions(float[] targetPositions)
    {
        float elapsedTime = 0f;
        float[] startPositions = new float[6];
        for (int i = 0; i < 6; i++) { startPositions[i] = armJoints[i].jointPosition[0] * Mathf.Rad2Deg; }

        while (elapsedTime < movementDuration)
        {
            // --- KEY CHANGE 1: Using SmoothStep for Easing ---
            // This calculates a value that smoothly accelerates and decelerates.
            float t = Mathf.SmoothStep(0.0f, 1.0f, elapsedTime / movementDuration);

            for (int i = 0; i < 6; i++)
            {
                var drive = armJoints[i].xDrive;
                drive.target = Mathf.Lerp(startPositions[i], targetPositions[i], t);
                armJoints[i].xDrive = drive;
            }
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        // Ensure final position is set
        for (int i = 0; i < 6; i++) { var drive = armJoints[i].xDrive; drive.target = targetPositions[i]; armJoints[i].xDrive = drive; }
    }

    // --- KEY CHANGE 2: New coroutine for smooth gripper animation ---
    IEnumerator ControlGripper(bool close)
    {
        float elapsedTime = 0f;
        float startLeft = gripperLeftJoint.xDrive.target;
        float startRight = gripperRightJoint.xDrive.target;
        float endLeft = close ? gripperClosedAngle : gripperOpenAngle;
        float endRight = close ? -gripperClosedAngle : -gripperOpenAngle;

        while (elapsedTime < gripperActionTime)
        {
            float t = elapsedTime / gripperActionTime;
            SetGripperTarget(Mathf.Lerp(startLeft, endLeft, t), Mathf.Lerp(startRight, endRight, t));
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        // Ensure final position is set
        SetGripperTarget(endLeft, endRight);
    }

    void SetGripperTarget(float leftTarget, float rightTarget)
    {
        var leftDrive = gripperLeftJoint.xDrive;
        leftDrive.target = leftTarget;
        gripperLeftJoint.xDrive = leftDrive;
        var rightDrive = gripperRightJoint.xDrive;
        rightDrive.target = rightTarget;
        gripperRightJoint.xDrive = rightDrive;
    }
}