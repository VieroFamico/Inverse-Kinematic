using System;
using System.Collections.Generic;
using UnityEngine;

public class QuadLegStepper : MonoBehaviour
{
    public LayerMask groundLayerMask;
    public float bodyRideHeight = 2f;
    public float bodyRideSmoothness = 5f;
    public float maxStepDistance = 3f;
    public float minSpeedPredict = 1f;
    public float stepPredicFactor = 0.5f;
    public float stepFrequency = 0.5f;

    [Serializable]
    public class Leg
    {
        public FabrikSolver legIKSolver;
    }

    [Serializable]
    public class LegPair
    {
        public Leg legA;
        public Leg legB;
    }
    [Tooltip("Define leg pairs that cannot step at the same time. Must be 4 legs")]
    public List<LegPair> legPairs;
    private List<Leg> allLegs = new();

    Vector3 lastBodyPos;
    Vector3 currentVelocity;
    private void Start()
    {
        lastBodyPos = transform.position;
        foreach(var legPair in legPairs)
        {
            allLegs.Add(legPair.legA);
            allLegs.Add(legPair.legB);
        }
        Debug.Log(allLegs);
    }

    void Update()
    {
        CheckStep();
        UpdateBodyOrientation();
    }

    void FixedUpdate()
    {
        
        currentVelocity = (transform.position - lastBodyPos) / Time.deltaTime;
        lastBodyPos = transform.position;
    }


    void CheckStep()
    {
        foreach (var legPair in legPairs)
        {
            TryStep(legPair);
        }
    }

    void TryStep(LegPair legToStep)
    {
        FabrikSolver legSolverA = legToStep.legA.legIKSolver;
        FabrikSolver legSolverB = legToStep.legB.legIKSolver;

        bool aNeedsStep = legSolverA.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 targetA);
        bool bNeedsStep = legSolverB.CheckStep(maxStepDistance, stepFrequency, currentVelocity, minSpeedPredict, stepPredicFactor, groundLayerMask, out Vector3 targetB);

        if (aNeedsStep && bNeedsStep)
        {
            // If both want to move, only the one that is farthest will move.

            float distA = Vector3.Distance(legSolverA.legIKTarget.position, targetA);
            float distB = Vector3.Distance(legSolverB.legIKTarget.position, targetB);

            if (distA > distB)
            {
                if (!legSolverA.isStepping) legSolverA.SetTargetPosition(targetA);
            }
            else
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
    }

    void UpdateBodyOrientation()
    {
        Vector3 averageLegPos = Vector3.zero;
        foreach (Leg leg in allLegs)
        {
            averageLegPos += leg.legIKSolver.legIKTarget.position;
        }
        averageLegPos /= allLegs.Count;

        // Apply Height (Smoothly)
        Vector3 targetHeighPos = averageLegPos + (transform.up * bodyRideHeight);

        transform.position = Vector3.Lerp(transform.position, targetHeighPos, Time.deltaTime * bodyRideSmoothness);

        Vector3 v1 = legPairs[0].legA.legIKSolver.legIKTarget.position - legPairs[1].legB.legIKSolver.legIKTarget.position;
        Vector3 v2 = legPairs[1].legA.legIKSolver.legIKTarget.position - legPairs[0].legB.legIKSolver.legIKTarget.position;

        Vector3 surfaceNormal = Vector3.Cross(v1, v2).normalized;

        if (surfaceNormal.y < 0) surfaceNormal *= -1;

        Vector3 targetForward = Vector3.ProjectOnPlane(transform.forward, surfaceNormal).normalized;

        // Apply Rotation (Smoothly)
        Quaternion targetRotation = Quaternion.LookRotation(targetForward, surfaceNormal);

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * bodyRideSmoothness);
    }
}
