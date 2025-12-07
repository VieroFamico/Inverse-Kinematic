using System;
using System.Collections.Generic;
using UnityEngine;

public class NoPhysicsOctaLegStepper : MonoBehaviour
{
    public LayerMask groundLayerMask;
    public SpiderMovement spiderMovement;

    [Header("Body Settings")]
    public float bodyRideHeight = 2f;
    public float bodyPosRideSmoothness = 5f;
    public float rotLerpStrength = 0.5f;
    public float bodyRotRideSmoothness = 5f;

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

    [Tooltip("To count all the leg, must be in A1-A4 and then B1-B4")]
    public List<FabrikSolver> allLegs;
    // Gait Groups:
    // A is: L1, R2, L3, R4
    // B is: R1, L2, R3, L4
    public List<FabrikSolver> gaitGroupA;
    public List<FabrikSolver> gaitGroupB;

    private int currentTurn = 0; // 0 for group A, 1 for group B

    Vector3 lastBodyPos;
    Vector3 currentVelocity;
    Vector3 calculatedAveragePos;

    private void Start()
    {
        lastBodyPos = transform.position;
    }

    void Update()
    {
        currentVelocity = (transform.position - lastBodyPos) / Time.deltaTime;
        lastBodyPos = transform.position;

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

    void UpdateBodyOrientation()
    {
        Vector3 averageLegPos = Vector3.zero;
        foreach (FabrikSolver leg in allLegs)
        {
            averageLegPos += leg.legIKTarget.position;

        }
        averageLegPos /= allLegs.Count;

        // Apply Height (Smoothly)
        Vector3 targetHeighPos = averageLegPos + (transform.up * (bodyRideHeight + GetBreathYPositionOffset()));

        calculatedAveragePos = targetHeighPos; // for gizmos

        transform.position = Vector3.Lerp(transform.position, targetHeighPos, Time.deltaTime * bodyPosRideSmoothness);


        Vector3 legAveragePos1 = (allLegs[0].legIKTarget.position + allLegs[1].legIKTarget.position) / 2f;
        Vector3 legAveragePos2 = (allLegs[4].legIKTarget.position + allLegs[5].legIKTarget.position) / 2f;
        Vector3 legAveragePos3 = (allLegs[2].legIKTarget.position + allLegs[3].legIKTarget.position) / 2f;
        Vector3 legAveragePos4 = (allLegs[6].legIKTarget.position + allLegs[7].legIKTarget.position) / 2f;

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

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * bodyRotRideSmoothness);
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
