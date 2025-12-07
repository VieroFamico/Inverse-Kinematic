using System;
using System.Collections.Generic;
using UnityEngine;

public class OctaLegStepper : MonoBehaviour
{
    private Rigidbody rb;

    public LayerMask groundLayerMask;
    public SpiderMovement spiderMovement;

    [Header("Body Settings")]
    public float bodyRideHeight = 2f;
    public float bodyPosRideSmoothness = 5f;
    public float rotLerpStrength = 0.5f;
    public float bodyRotRideSmoothness = 5f;

    [Header("Suspension Settings")]
    public float springStrength = 5f;
    public float dampingStrength = 2f;

    [Header("Torque Settings")]
    public float torqueStiffness = 10f;
    public float torqueDamping = 5f;


    [Header("Lean Settings")]
    public float leanStrength = 5f;

    private float currentLean;

    [Header("Idle Breathing Setting")]
    public float breathSpeed = 1f;
    public float breathAmplitude = 0.1f; // Height offset
    public float pitchAmplitude = 1f; // Rotation offset in degrees

    [Header("Leg Step Settings")]
    public float maxStepDistance = 3f;
    public float minSpeedPredict = 1f;
    public float stepPredicFactor = 0.25f;
    public float stepFrequency = 0.5f;

    [Serializable]
    public class Leg
    {
        public FabrikSolver legIKSolver;
    }

    [Tooltip("To count all the leg, must be in A1-A4 and then B1-B4")]
    public List<Leg> allLegs = new();
    // Gait Groups:
    // A is: L1, R2, L3, R4
    // B is: R1, L2, R3, L4
    public List<FabrikSolver> gaitGroupA;
    public List<FabrikSolver> gaitGroupB;

    private int currentTurn = 0; // 0 for group A, 1 for group B



    Vector3 lastBodyPos;
    Vector3 currentVelocity;
    Vector3 calculatedAveragePos;

    Quaternion lastBodyRot;
    Quaternion currentRotDelta;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        lastBodyPos = transform.position;
    }

    void Update()
    {
        currentVelocity = (transform.position - lastBodyPos) / Time.deltaTime;
        lastBodyPos = transform.position;
        currentRotDelta = Quaternion.Inverse(lastBodyRot) * transform.rotation;
        lastBodyRot = transform.rotation;

        CheckStep();
        UpdateBodyOrientation();
    }


    void CheckStep()
    {
        bool groupA_IsBusy = IsAnyLegInGroupMoving(gaitGroupA);
        bool groupB_IsBusy = IsAnyLegInGroupMoving(gaitGroupB);

        if (groupA_IsBusy || groupB_IsBusy) return;

        if (currentTurn == 0)
        {
            if (!groupA_IsBusy)
            {
                foreach (var legIKSolver in gaitGroupA)
                {
                    if (legIKSolver.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 target))
                    {
                        legIKSolver.SetTargetPosition(target);
                    }
                }
                currentTurn = 1;
            }
        }
        else if (currentTurn == 1)
        {
            if (!groupB_IsBusy)
            {
                foreach (var legIKSolver in gaitGroupB)
                {
                    if (legIKSolver.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 target))
                    {
                        legIKSolver.SetTargetPosition(target);
                    }
                }
                currentTurn = 0;
            }
        }

/*        if (!groupA_IsBusy)
        {
            foreach (var legIKSolver in gaitGroupA)
            {
                if (legIKSolver.CheckStep(maxStepDistance, stepFrequency, currentVelocity, stepPredicFactor, groundLayerMask, out Vector3 target))
                {
                    legIKSolver.SetTargetPosition(target);
                }
            }
        }

        if (!groupB_IsBusy)
        {
            foreach (var legIKSolver in gaitGroupB)
            {
                if (legIKSolver.CheckStep(maxStepDistance, stepFrequency, currentVelocity, stepPredicFactor, groundLayerMask, out Vector3 target))
                {
                    legIKSolver.SetTargetPosition(target);
                }
            }
        }*/
    }

    bool IsAnyLegInGroupMoving(List<FabrikSolver> legGroup)
    {
        foreach (var legIKSolver in legGroup)
        {
            if (legIKSolver.isStepping)
            {
                return true;
            }
        }
        return false;
    }

    /*void TryStep(LegPair legToStep)
    {
        FabrikSolver legSolverA = legToStep.legA.legIKSolver;
        FabrikSolver legSolverB = legToStep.legB.legIKSolver;

        bool aNeedsStep = legSolverA.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 targetA);
        bool bNeedsStep = legSolverB.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 targetB);

        if (aNeedsStep && bNeedsStep)
        {
            // If both want to move, we must pick ONE.
            // We can check who is "more uncomfortable" (distance from target)
            // Or just prioritize the one allowed by the flip for ties only.

            float distA = Vector3.Distance(legSolverA.legIKTarget.position, targetA);
            float distB = Vector3.Distance(legSolverB.legIKTarget.position, targetB);

            if (distA > distB) // A is in more pain
            {
                if (!legSolverA.isStepping) legSolverA.SetTargetPosition(targetA);
            }
            else // B is in more pain
            {
                if (!legSolverB.isStepping) legSolverB.SetTargetPosition(targetB);
            }
        }
        else if (aNeedsStep && !legSolverB.isStepping)
        {
            legSolverA.SetTargetPosition(targetA);
        }
        else if (bNeedsStep && !legSolverA.isStepping)
        {
            legSolverB.SetTargetPosition(targetB);
        }
    }*/

    void UpdateBodyOrientation()
    {
        Vector3 averageLegPos = Vector3.zero;
        foreach (Leg leg in allLegs)
        {
            averageLegPos += leg.legIKSolver.legIKTarget.position;

        }
        averageLegPos /= allLegs.Count;

        // Apply Height (Smoothly)
        Vector3 targetHeighPos = averageLegPos + (transform.up * (bodyRideHeight + GetBreathYPositionOffset()));

        calculatedAveragePos = targetHeighPos; // for gizmos

        ApplySuspension(targetHeighPos);
        // transform.position = Vector3.Lerp(transform.position, targetHeighPos, Time.deltaTime * bodyPosRideSmoothness);

        Vector3 legAveragePos1 = (allLegs[0].legIKSolver.legIKTarget.position + allLegs[1].legIKSolver.legIKTarget.position) / 2f;
        Vector3 legAveragePos2 = (allLegs[4].legIKSolver.legIKTarget.position + allLegs[5].legIKSolver.legIKTarget.position) / 2f;
        Vector3 legAveragePos3 = (allLegs[2].legIKSolver.legIKTarget.position + allLegs[3].legIKSolver.legIKTarget.position) / 2f;
        Vector3 legAveragePos4 = (allLegs[6].legIKSolver.legIKTarget.position + allLegs[7].legIKSolver.legIKTarget.position) / 2f;

        Vector3 v1 = legAveragePos1 - legAveragePos4;
        Vector3 v2 = legAveragePos3 - legAveragePos2;

        Vector3 surfaceNormal = Vector3.Cross(v1, v2).normalized;

        if (surfaceNormal.y < 0) surfaceNormal *= -1;

        surfaceNormal = Vector3.Slerp(surfaceNormal, Vector3.up, rotLerpStrength);

        Vector3 targetForward = Vector3.ProjectOnPlane(transform.forward, surfaceNormal).normalized;

        // Apply Rotation (Smoothly)
        Quaternion targetRotation = Quaternion.LookRotation(targetForward, surfaceNormal);

        // Apply Lean based on turn input
        Quaternion leanRotation = GetLeanRotation();

        // Apply Breath Pitch Offset or Perlin Noise
        Quaternion breathRotation = GetBreathPitchOffsetPerlinNoise();

        targetRotation *= leanRotation * breathRotation;

        ApplyTorque(targetRotation);
        // transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * bodyRotRideSmoothness);
    }
    
    void ApplySuspension(Vector3 targetPos)
    {
        Vector3 displacement = targetPos - transform.position;
        Vector3 springForce = displacement * springStrength;
        Vector3 damperForce = rb.linearVelocity * dampingStrength;

        Debug.Log(displacement);
        Debug.Log(springForce - damperForce);

        rb.AddForce(springForce - damperForce);
        
    }

    void ApplyTorque(Quaternion targetRot)
    {
        Quaternion deltaRot = targetRot * Quaternion.Inverse(transform.rotation);
        deltaRot.ToAngleAxis(out float angleInDegrees, out Vector3 rotationAxis);

        if (angleInDegrees > 180f)
        {
            angleInDegrees -= 360f;
        }

        Vector3 torque = rotationAxis * (angleInDegrees * torqueStiffness) - (rb.angularVelocity * torqueDamping);

        rb.AddTorque(torque);
    }

    float GetBreathYPositionOffset()
    {
        float breathOffsetY = Mathf.Sin(Time.time * breathSpeed) * breathAmplitude;

        return breathOffsetY;
    }

    Quaternion GetBreathPitchOffset()
    {
        float breathOffsetPitch = Mathf.Cos(Time.time * breathSpeed * 0.7f) * pitchAmplitude;

        Quaternion breathOffsetQuaternion = Quaternion.Euler(breathOffsetPitch, 0, 0);
        return breathOffsetQuaternion;
    }

    Quaternion GetBreathPitchOffsetPerlinNoise()
    {
        float breathOffsetPitchX = (Mathf.PerlinNoise(Time.time * breathSpeed * 0.7f, 0) - 0.5f) * pitchAmplitude;
        float breathOffsetPitchY = (Mathf.PerlinNoise(0, Time.time * breathSpeed * 0.7f) - 0.5f) * pitchAmplitude;

        Quaternion breathOffsetQuaternion = Quaternion.Euler(breathOffsetPitchX, 0, breathOffsetPitchY);
        return breathOffsetQuaternion;
    }

    Quaternion GetLeanRotation()
    {
        float targetLeanAngle = spiderMovement.GetRotateInput() * -leanStrength;
        currentLean = Mathf.Lerp(currentLean, targetLeanAngle, Time.deltaTime * rotLerpStrength);
        Quaternion leanRotation = Quaternion.Euler(0, 0, currentLean);

        return leanRotation;
    }

    void OnDrawGizmos()
    {
        // Visualise the Calculated Up Vector
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(transform.position, transform.up * 2f);

        // Visualise the Average Position
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(calculatedAveragePos, 0.5f);
    }
}
