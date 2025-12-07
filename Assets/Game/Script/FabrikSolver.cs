using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class JointsParameter
{
    public Transform joint;
    public Transform poleTarget;
    public float nudgeStrength = 0.5f;
}

public class FabrikSolver : MonoBehaviour
{
    [Header("Parent Spider")]
    public Transform spiderBody;
    public SpiderMovement spiderMovement;

    [Header("Setup")]
    public Transform legHome;
    public Transform legIKTarget;
    public int iterations = 10;
    public List<JointsParameter> joints;

    [Header("Move Leg")]
    public float stepHeight = 2f;
    public float timePerStep = 0.1f;
    public float minStepDistance = 0.5f;
    public float raycastLength = 5f;

    public bool isStepping { get; private set; } = false;
    public void SetStepping(bool stepState) => isStepping = stepState;

    private List<float> _boneLengths = new List<float>();
    private float totalLength = 0f;
    private Vector3[] _positions;

    private Vector3 currentTargetPosition;
    public Coroutine moveLegCoroutine;
    Vector3 dirToPole = Vector3.up;
    float stepTimer = 0f;

    Vector3 secondRayDirection;

    private void Awake()
    {
        spiderMovement = spiderBody.GetComponent<SpiderMovement>();
    }

    void Start()
    {
        if (joints.Count == 0)
        {
            Debug.LogError("FabrikSolver: No joints assigned in the list!");
            enabled = false;
            return;
        }

        GameObject ghostTarget = new GameObject(gameObject.name + "_IK_Target");

        ghostTarget.transform.position = legIKTarget.position;

        legIKTarget = ghostTarget.transform;

        _positions = new Vector3[joints.Count];

        for (int i = 0; i < joints.Count - 1; i++)
        {
            if (joints[i].joint != null && joints[i + 1].joint != null)
            {
                float length = Vector3.Distance(joints[i].joint.position, 
                    joints[i + 1].joint.position);
                _boneLengths.Add(length);
                totalLength += length;
            }
        }
    }

    void LateUpdate()
    {
        if (!isStepping) stepTimer += Time.deltaTime;

        for (int i = 0; i < joints.Count; i++) _positions[i] = joints[i].joint.position;

        SolvePosition();

        for (int i = 0; i < joints.Count; i++) joints[i].joint.position = _positions[i];

        SolveRotation();

        Debug.DrawRay(joints[0].joint.position, dirToPole * 2f, Color.cyan);
    }

    #region SolverMethods
    private void SolvePosition()
    {

        for (int x = 0; x < iterations; x++)
        {
            // Backwards (from Target to Root)
            _positions[joints.Count - 1] = legIKTarget.position;
            for (int i = joints.Count - 2; i >= 0; i--)
            {
                Vector3 direction = (_positions[i] - _positions[i + 1]).normalized;
                    
                _positions[i] = _positions[i + 1] + (direction * _boneLengths[i]);
            }

            // Forwards (from Root to Target)
            _positions[0] = joints[0].joint.position;
            for (int i = 0; i < joints.Count - 1; i++)
            {
                // Apply Pole Target Nudge
                if (joints[i].poleTarget != null && i < joints.Count - 1)
                {
                    _positions[i + 1] = Vector3.Lerp(
                        _positions[i + 1],
                        joints[i].poleTarget.position,
                        joints[i].nudgeStrength);
                }

                Vector3 proposedDir = (_positions[i + 1] - _positions[i]).normalized;
                Vector3 CorrectedDirection = proposedDir;

                _positions[i + 1] = _positions[i] + (CorrectedDirection * _boneLengths[i]);
            }
        }
    }

    private void SolveRotation()
    {
        if (legIKTarget == null || joints.Count == 0) return;

        // GetHintDirection(joints[0].joint);
        dirToPole = (joints[0].poleTarget.position - joints[0].joint.position).normalized;

        if (dirToPole == Vector3.zero) dirToPole = Vector3.up;

        joints[0].joint.position = _positions[0];

        for (int i = 0; i < joints.Count; i++)
        {
            if (joints[i].joint == null) continue;

            if (i == joints.Count - 1)
            {
                joints[i].joint.rotation = Quaternion.LookRotation(Vector3.down, transform.right);
            }
            else
            {
                Vector3 direction = (_positions[i + 1] - _positions[i]).normalized;

                joints[i].joint.rotation = Quaternion.LookRotation(direction, dirToPole);

                joints[i + 1].joint.position = _positions[i + 1];
            }
        }
    }
    #endregion

    #region Stepping
    IEnumerator MoveLeg(Vector3 startPos, Vector3 endPos)
    {
        currentTargetPosition = endPos;
        float elapsedTime = 0f;
        Vector3 centerPoint = (startPos + endPos) / 2f;
        centerPoint += Vector3.up * stepHeight;

        float safeTime = Mathf.Max(timePerStep, 0.01f);

        while (elapsedTime <= timePerStep)
        {
            
            float t = elapsedTime / safeTime;
            float smoothT = Mathf.SmoothStep(0, 1, t);

            // Quadratic Bezier Curve Interpolation (not a Cubic Bezier, Cubic woul have 4 total points (tangent left and tangent right),
            // while this only have 3 (middle point))
            Vector3 Q0 = startPos * (1 - smoothT) + centerPoint * smoothT;
            Vector3 Q1 = centerPoint * (1 - smoothT) + endPos * smoothT;

            Vector3 currentPos = Q0 * (1 - smoothT) + Q1 * smoothT;

            legIKTarget.transform.position = currentPos;

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        legIKTarget.transform.position = currentTargetPosition;
        isStepping = false;
        moveLegCoroutine = null;
    }

    public bool CheckStep(float maxStepDistance, float stepFrequency, Vector3 currentVelocity, float minSpeedPredict, float stepPredicFactor, LayerMask groundLayerMask, out Vector3 targetLocation)
    {
        Vector3 idealPos = legIKTarget.position;
        targetLocation = idealPos;

        // Calculate move input based on spider movement
        Vector2 spiderMoveInput = spiderMovement.GetMoveInput();
        Vector3 moveInput = (spiderBody.forward * spiderMoveInput.y + spiderBody.right * spiderMoveInput.x) * spiderMovement.legRaycastMoveMult;

        // Get Ray Origin
        Vector3 rayOrigin = legHome.position + moveInput; //  legHome.position + (currentVelocity * stepPredicFactor).normalized;
        rayOrigin.y += 1f;


        Vector3 nextPosition = ((rayOrigin + currentVelocity) - rayOrigin).normalized;
        nextPosition.y = 0;
        Vector3 rayDirection = (-legHome.up + nextPosition * stepPredicFactor).normalized;
        if (currentVelocity.magnitude > minSpeedPredict)
        {
            rayDirection = (-legHome.up + nextPosition * stepPredicFactor).normalized;
        }

        // Raycast Direction
        rayDirection = -legHome.up;
        secondRayDirection = Vector3.Cross(rayDirection, spiderBody.forward).normalized;

        if (Physics.Raycast(rayOrigin, rayDirection, out RaycastHit hit, raycastLength, groundLayerMask))
        {
            idealPos = hit.point;
        }
        /*else if (Physics.Raycast(rayOrigin + (rayDirection * totalLength), - secondRayDirection, out RaycastHit secondHit, totalLength/2, groundLayerMask))
        {
            idealPos = hit.point;
        }*/


        float dist = Vector3.Distance(legIKTarget.position, idealPos);

        if (dist > maxStepDistance)
        {
            stepTimer = 0f;
            targetLocation = idealPos;
            return true;
        }
        if (stepTimer >= stepFrequency && dist > minStepDistance)
        {
            stepTimer = 0f;
            targetLocation = idealPos;
            return true;
        }
        return false;
    }

    public void SetTargetPosition(Vector3 newTargetPosition)
    {
        if (moveLegCoroutine == null)
        {
            isStepping = true;
            moveLegCoroutine = StartCoroutine(MoveLeg(legIKTarget.position, newTargetPosition));
        }
    }
    #endregion

    #region Unused Code
    /*Vector3 ConstrainCone(Vector3 referenceDir, Vector3 proposedDir, float angleLimit)
    {
        float angle = Vector3.Angle(referenceDir, proposedDir);

        Vector3 newDirection = proposedDir;

        if(angle <= angleLimit)
        {
            return newDirection;
        }

        Vector3 rotationAxis = Vector3.Cross(referenceDir, proposedDir).normalized;

        if (rotationAxis.sqrMagnitude == 0) rotationAxis = Vector3.up;

        float halfAngle = (Mathf.Deg2Rad * angleLimit) / 2f;

        float q1 = rotationAxis.x * Mathf.Sin(halfAngle);
        float q2 = rotationAxis.y * Mathf.Sin(halfAngle);
        float q3 = rotationAxis.z * Mathf.Sin(halfAngle);
        float q0 = Mathf.Cos(halfAngle);

        Quaternion rotationDelta = Quaternion.AngleAxis(angleLimit, rotationAxis);

        newDirection = rotationDelta * referenceDir;

        Debug.Log(referenceDir + " || " + proposedDir);
        Debug.Log(angle + " || " + newDirection);

        return newDirection;
    }

    Vector3 ConstraintHinge(Vector3 referenceDir, Vector3 proposedDir, float minAngle, float maxAngle, Vector3 hingeAxis)
    {
        Vector3 badComponent = Vector3.Dot(proposedDir, hingeAxis) * hingeAxis;
        Vector3 projectedDir = (proposedDir - badComponent).normalized;

        if(!flipped) hingeAxis = -hingeAxis;

        float angle = Vector3.SignedAngle(referenceDir, projectedDir, hingeAxis);

        float clampedAngle = Mathf.Clamp(angle, minAngle, maxAngle);

        // Find rotation axis between referenceDir and projectedDir
        // The long form of Quaternion.AngleAxis(clampedAngle, hingeAxis)
        float halfAngle = (Mathf.Deg2Rad * clampedAngle) / 2f;

        float q1 = hingeAxis.x * Mathf.Sin(halfAngle);
        float q2 = hingeAxis.y * Mathf.Sin(halfAngle);
        float q3 = hingeAxis.z * Mathf.Sin(halfAngle);
        float q0 = Mathf.Cos(halfAngle);

        Quaternion rotation = new Quaternion(q1, q2, q3, q0);

        Vector3 newDirection = rotation * referenceDir;

        return newDirection;
    }

    Vector3 ConstraintDualAxisHinge(Vector3 referenceDir, Vector3 proposedDir, float minYaw, float maxYaw, float minPitch, float maxPitch)
    {
        Vector3 spiderUp = spiderBody.up;
        Vector3 flatProposedY = Vector3.ProjectOnPlane(proposedDir, spiderUp).normalized;

        float angle = Vector3.SignedAngle(referenceDir, flatProposedY, spiderUp);

        float clampedAngle = Mathf.Clamp(angle, minYaw, maxYaw);

        float halfAngle = (Mathf.Deg2Rad * clampedAngle) / 2f;

        float q1 = spiderUp.x * Mathf.Sin(halfAngle);
        float q2 = spiderUp.y * Mathf.Sin(halfAngle);
        float q3 = spiderUp.z * Mathf.Sin(halfAngle);
        float q0 = Mathf.Cos(halfAngle);

        Quaternion rotationY = new Quaternion(q1, q2, q3, q0);

        Vector3 newDirection = rotationY * referenceDir;

        return newDirection;
    }*/
    float NormalizeAngle(float angle)
    {
        angle = angle % 360f;
        if (angle > 180f) return angle - 360f;
        return angle;
    }


    Vector3 GetHintDirection(Transform rootBone)
    {
        // 1. Get the midpoint between the Hip and the Foot
        // (This gives us the center of the leg span)
        Vector3 footPos = joints[joints.Count - 1].joint.transform.position;
        // ^ Note: In FABRIK, use the 'target' position, not current bone position

        Vector3 midPoint = (rootBone.position + footPos) / 2;

        // 2. Simply project "Up" from that midpoint relative to the spider's body rotation
        // This ensures the knee always bends away from the ground
        Vector3 hintPosition = midPoint + (spiderBody.up * stepHeight);

        return hintPosition;
    }
    #endregion

    void OnDrawGizmos()
    {
        if (_positions == null) return;
        for (int i = 0; i < _positions.Length - 1; i++)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(_positions[i], _positions[i + 1]);
            Gizmos.DrawWireSphere(_positions[i], 0.1f);
            Gizmos.DrawLine(legHome.position, legHome.position + secondRayDirection);
        }
    }
}
