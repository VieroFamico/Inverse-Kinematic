using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;


[Serializable]
public class TentacleJoint
{
    public Transform joint;
}

public class TentacleIK : MonoBehaviour
{
    [Header("Visual")]
    public SpriteShapeController spriteShapeController;
    public float splineTangentLength = 0.5f;
    private Spline _spline;


    [Header("Setup")]
    public GameObject segmentPrefab;
    public int segmentCount = 10;

    public float _length = 5f;

    private bool _initialized = false;

    
    public Transform IKTarget;
    public int iterations = 10;
    

    [Header("Move Leg")]
    public float stepHeight = 2f;
    public float timePerStep = 0.1f;
    public float minStepDistance = 0.5f;

    private List<TentacleJoint> segmentJoints = new();
    private List<float> _segmentLengths = new List<float>();
    private Vector3[] _positions;

    private Vector3 currentTargetPosition;
    public Coroutine moveLegCoroutine;
    Vector3 dirToPole = Vector3.up;
    float stepTimer = 0f;

    void Awake()
    {
        _initialized = true;
    }

    private void OnValidate()
    {
        // Safety check: ensure the object is fully initialized before running game logic
        if (_initialized)
        {
            InitializeSegments();
            InitializeLength();
            // InitializeSpline();
        }
    }

    void Start()
    {
        if (segmentPrefab == null)
        {
            Debug.LogError("segmentPrefab: No prefab assigned!");
            enabled = false;
            return;
        }


        InitializeSegments();
        InitializeLength();
        // InitializeSpline();
    }

    void InitializeSegments()
    {
        foreach(var segments in segmentJoints)
        {
            if (segments.joint != null)
            {
                DestroyImmediate(segments.joint.gameObject);

                if(segments.joint.gameObject != null)
                {
                    Destroy(segments.joint.gameObject);
                }
            }
        }

        segmentJoints.Clear();

        Transform parentTentacle = null;

        for (int i = 0; i < segmentCount; i++)
        {
            Transform segment = Instantiate(segmentPrefab, transform).GetComponent<Transform>();

            if (i == 0)
            {
                parentTentacle = segment;
            }
            else
            {
                segment.parent = parentTentacle;
                parentTentacle = segment;
            }

            segment.name = "Segment_" + i;
            float t = (float) i / (segmentCount - 1);
            segment.position = transform.position + _length * t * transform.forward;
            TentacleJoint tentacleJoint = new()
            {
                joint = segment.transform
            };

            segmentJoints.Add(tentacleJoint);
        }
    }

    void InitializeLength()
    {
        _segmentLengths.Clear();

        _positions = new Vector3[segmentJoints.Count];

        for (int i = 0; i < segmentJoints.Count - 1; i++)
        {
            _segmentLengths.Add(_length / (segmentJoints.Count));
            Debug.Log(_segmentLengths[i]);
            _positions[i] = transform.position + (Vector3.right* i * _segmentLengths[i]);
        }
    }

    #region Spline
    void InitializeSpline()
    {
        if(spriteShapeController == null)
        {
            Debug.LogError("spriteShapeController: No SpriteShapeController assigned!");
            return;
        }
        _spline = spriteShapeController.spline;

        _spline.Clear();

        /*_spline.InsertPointAt(0, _positions[0]);
        _spline.SetTangentMode(0, ShapeTangentMode.Continuous);
        _spline.InsertPointAt(segmentJoints.Count - 1, _positions[segmentJoints.Count - 1]);
        _spline.SetTangentMode(segmentJoints.Count - 1, ShapeTangentMode.Continuous);*/

        for (int i = 0; i < segmentJoints.Count; i++)
        {
            Debug.Log(i);
            _spline.InsertPointAt(i, _positions[segmentJoints.Count - i - 1]);
            _spline.SetTangentMode(i, ShapeTangentMode.Continuous);

        }
    }

    void UpdateSpline()
    {
        /*for (int i = 0; i < segmentJoints.Count - 1; i++)
        {
            Debug.Log(i);
            int x = segmentJoints.Count - i - 1;


            _spline.SetPosition(i, _positions[x]);
            if(i != 0)
            {
                _spline.SetRightTangent(i, (_positions[x - 1] - _positions[x]) * _segmentLengths[x - 1] * splineTangentLength);
                if (i != x)
                {
                    _spline.SetLeftTangent(i, (_positions[x + 1] - _positions[x]) * _segmentLengths[segmentJoints.Count - i - 1] * splineTangentLength);
                }
            }
            else
            {
                _spline.SetRightTangent(i, (IKTarget.position - _positions[x]) * _segmentLengths[x - 1] * splineTangentLength);
                _spline.SetLeftTangent(i, (_positions[x - 1] - _positions[x]) * _segmentLengths[x - 1] * splineTangentLength);

            }
        }*/
    }
    #endregion

    void LateUpdate()
    {
        for (int i = 0; i < segmentJoints.Count; i++) _positions[i] = segmentJoints[i].joint.position;

        SolvePosition();

        for (int i = 0; i < segmentJoints.Count; i++) segmentJoints[i].joint.position = _positions[i];

        // SolveRotation();

        UpdateSpline();

        Debug.DrawRay(segmentJoints[0].joint.position, dirToPole * 2f, Color.cyan);
    }

    private void SolvePosition()
    {
        for (int x = 0; x < iterations; x++)
        {
            // Backwards (from Target to Root)
            _positions[segmentJoints.Count - 1] = IKTarget.position;
            for (int i = segmentJoints.Count - 2; i >= 0; i--)
            {
                Vector3 direction = (_positions[i] - _positions[i + 1]).normalized;

                _positions[i] = _positions[i + 1] + (direction * _segmentLengths[i]);
            }

            // Forwards (from Root to Target)
            _positions[0] = segmentJoints[0].joint.position;
            float currentLength = 0f;
            for (int i = 0; i < segmentJoints.Count - 1; i++)
            {
                currentLength += _segmentLengths[i];


                Vector3 proposedDir = (_positions[i + 1] - _positions[i]).normalized;
                Vector3 CorrectedDirection = proposedDir;

                _positions[i + 1] = _positions[i] + (CorrectedDirection * _segmentLengths[i]);
            }
        }
    }
    private void SolveRotation()
    {
        if (IKTarget == null || segmentJoints.Count == 0) return;

        segmentJoints[0].joint.position = _positions[0];

        for (int i = 0; i < segmentJoints.Count; i++)
        {
            if (segmentJoints[i].joint == null) continue;

            if (i == segmentJoints.Count - 1)
            {
                segmentJoints[i].joint.rotation = Quaternion.LookRotation(Vector3.down, transform.right);
            }
            else
            {
                Vector3 direction = (_positions[i + 1] - _positions[i]).normalized;

                segmentJoints[i].joint.rotation = Quaternion.LookRotation(direction, dirToPole);

                segmentJoints[i + 1].joint.position = _positions[i + 1];
            }
        }
    }

    void SinWave()
    {
        stepTimer += Time.deltaTime;
        float wave = Mathf.Sin((stepTimer / timePerStep) * Mathf.PI) * stepHeight;
        currentTargetPosition.y += wave;
    }


    void OnDrawGizmos()
    {
        if (_positions == null) return;
        for (int i = 0; i < _positions.Length - 1; i++)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(_positions[i], _positions[i + 1]);
            Gizmos.DrawWireSphere(_positions[i], 0.1f);
        }
    }
}